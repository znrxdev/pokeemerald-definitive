using System.Text.RegularExpressions;

namespace Emerald.MapImport;

public static partial class MapImporter
{
    private static AnimationTrack[] ReadAnimations(SourceBundle source, string text, string init, bool timed,
        IReadOnlySet<string>? timedTracks)
    {
        if (init == "NULL")
            return [];
        string Body(string name) => Match(text, @"\b" + Regex.Escape(name) + @"\([^;{}]*\)\s*\{(.*?)\}").Groups[1].Value;
        string body = Body(init);
        string callback = Match(body, @"s(?:Primary|Secondary)TilesetAnimCallback\s*=\s*(\w+)").Groups[1].Value;
        if (init == "InitTilesetAnim_Rustboro" && callback != "TilesetAnim_Rustboro")
            throw new InvalidDataException("Rustboro animation callback is required.");
        if (callback == "NULL")
            return [];
        if (callback == "TilesetAnim_Rustboro")
            return ReadRustboro(source, text);
        var tracks = new List<AnimationTrack>();
        string driver = Body(callback);
        var requests = Regex.Matches(driver, @"if\s*\(timer\s*%\s*(\d+)\s*==\s*(\d+)\)\s*(QueueAnimTiles_\w+)\(timer\s*/\s*(\d+)\);");
        if (requests.Count == 0)
            throw new InvalidDataException("Animation callback is outside verified import grammar: " + callback);
        foreach (Match request in requests)
        {
            string queue = request.Groups[3].Value;
            var (array, destination, count) = ParseUpload(queue, Body(queue));
            string arrayBody = Match(text, @"\b" + Regex.Escape(array) + @"\[\]\s*=\s*\{(.*?)\};").Groups[1].Value;
            string[] frames = Regex.Matches(arrayBody, @"\b\w+\b").Select(m => Match(text, @"\b" + Regex.Escape(m.Value) + """\[\]\s*=\s*INCGFX_U16\("([^"]+)"\s*,""").Groups[1].Value).ToArray();
            if (frames.Length == 0)
                throw new InvalidDataException("Empty animation.");
            int period = int.Parse(request.Groups[4].Value);
            int phase = int.Parse(request.Groups[2].Value);
            if (period == 0 || period != int.Parse(request.Groups[1].Value) || phase >= period ||
                count is < 1 or > 1024 || destination > 1024 - count)
                throw new InvalidDataException("Unsupported animation timing or transfer bounds.");

            var track = new AnimationTrack(callback, queue, destination, count, period, phase, frames,
                "First frame frozen; source sequence retained.");
            if (timed || timedTracks?.Contains(queue) == true)
            {
                var uploads = Enumerable.Range(0, AnimationPrograms.Cycle)
                    .Where(tick => tick % period == phase)
                    .Select(tick => new AnimationUpload(tick, tick / period % frames.Length, destination)).ToArray();
                track = track with
                {
                    Policy = "Increment before callback; source indexed uploads",
                    Program = BuildProgram(source, frames, count, uploads)
                };
            }
            else
            {
                // The frozen atlas still records the provenance of every declared frame.
                ReadFrames(source, frames);
            }
            tracks.Add(track);
        }
        return tracks.ToArray();
    }

    private static (string Array, int Destination, int Count) ParseUpload(string queue, string body)
    {
        // Only a single transfer indexed by the callback timer has this schedule.
        // Staggered tables and multiple transfers require different timing rules.
        const string pattern = """
            ^\s*
            (?:(?:u8|u16)\s+(?<index>\w+)\s*=\s*timer\s*%\s*ARRAY_COUNT\(\s*(?<table>\w+)\s*\)\s*;\s*)?
            AppendTilesetAnimToBuffer\s*\(\s*(?<array>\w+)\s*\[\s*
            (?(index)\k<index>|timer\s*%\s*ARRAY_COUNT\(\s*\k<array>\s*\))
            \s*\]\s*,\s*\(\s*u16\s*\*\s*\)\s*\(\s*BG_VRAM\s*\+\s*TILE_OFFSET_4BPP\(\s*
            (?<secondary>NUM_TILES_IN_PRIMARY\s*\+\s*)?(?<offset>\d+)\s*\)\s*\)\s*,\s*
            (?<count>\d+)\s*\*\s*TILE_SIZE_4BPP\s*\)\s*;\s*$
            """;
        var groups = Regex.Match(body, pattern, RegexOptions.IgnorePatternWhitespace).Groups;
        if (!groups[0].Success || groups["table"].Success && groups["table"].Value != groups["array"].Value ||
            !int.TryParse(groups["offset"].Value, out int offset) || offset > 1023 ||
            !int.TryParse(groups["count"].Value, out int count))
            throw new InvalidDataException($"Unsupported animation transfer in {queue}.");
        return (groups["array"].Value, offset + (groups["secondary"].Success ? PrimaryTiles : 0), count);
    }

    private static byte[][] ReadFrames(SourceBundle source, string[] frames)
    {
        var missing = new List<string>();
        var data = new byte[frames.Length][];
        for (int i = 0; i < frames.Length; i++)
        {
            try { data[i] = source.Bytes(frames[i]); }
            catch (IOException ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
            {
                missing.Add(frames[i]);
            }
        }
        if (missing.Count > 0)
            throw new InvalidDataException("Missing animation frames: " + string.Join(", ", missing.Distinct()));
        return data;
    }

    private static AnimationProgram BuildProgram(SourceBundle source, string[] frames, int count, AnimationUpload[] uploads)
    {
        var pixels = ReadFrames(source, frames).Select(frame =>
        {
            var image = PngCodec.ReadIndexed(frame);
            if (image.TileCount != count)
                throw new InvalidDataException("Animation frame does not match the source transfer length.");
            return Enumerable.Range(0, count * 64).Select(i => image.TilePixel(i / 64, i % 8, i % 64 / 8)).ToArray();
        }).ToArray();
        return new(AnimationPrograms.Cycle, uploads, pixels);
    }

    private static AnimationTrack[] ReadRustboro(SourceBundle source, string text)
    {
        // Adaptador acotado al callback verificado; un cambio fuente no se acepta por aproximación.
        string Compact(string s) => Regex.Replace(s, @"\s+", "");
        string compactSource = Compact(text);
        void Require(string fragment)
        {
            if (!compactSource.Contains(Compact(fragment), StringComparison.Ordinal))
                throw new InvalidDataException("Rustboro source contract changed: " + fragment);
        }
        Require("void InitTilesetAnim_General(void) { sPrimaryTilesetAnimCounter = 0; sPrimaryTilesetAnimCounterMax = 256; sPrimaryTilesetAnimCallback = TilesetAnim_General; }");
        Require("void InitTilesetAnim_Rustboro(void) { sSecondaryTilesetAnimCounter = 0; sSecondaryTilesetAnimCounterMax = sPrimaryTilesetAnimCounterMax; sSecondaryTilesetAnimCallback = TilesetAnim_Rustboro; }");
        Require("if (++sSecondaryTilesetAnimCounter >= sSecondaryTilesetAnimCounterMax) sSecondaryTilesetAnimCounter = 0;");
        string driver = "static void TilesetAnim_Rustboro(u16 timer) { if (timer % 8 == 0) { QueueAnimTiles_Rustboro_WindyWater(timer / 8, 0); QueueAnimTiles_Rustboro_Fountain(timer / 8); }";
        for (int phase = 1; phase < 8; phase++)
            driver += $"if (timer % 8 == {phase}) QueueAnimTiles_Rustboro_WindyWater(timer / 8, {phase});";
        Require(driver + "}");
        Require("static void QueueAnimTiles_Rustboro_WindyWater(u16 timer_div, u8 timer_mod) { timer_div -= timer_mod; timer_div %= ARRAY_COUNT(gTilesetAnims_Rustboro_WindyWater); if (gTilesetAnims_Rustboro_WindyWater[timer_div]) AppendTilesetAnimToBuffer(gTilesetAnims_Rustboro_WindyWater[timer_div], gTilesetAnims_Rustboro_WindyWater_VDests[timer_mod], 4 * TILE_SIZE_4BPP); }");
        Require("static void QueueAnimTiles_Rustboro_Fountain(u16 timer) { u16 i = timer % ARRAY_COUNT(gTilesetAnims_Rustboro_Fountain); AppendTilesetAnimToBuffer(gTilesetAnims_Rustboro_Fountain[i], (u16 *)(BG_VRAM + TILE_OFFSET_4BPP(NUM_TILES_IN_PRIMARY + 448)), 4 * TILE_SIZE_4BPP); }");
        string table = Match(text, @"gTilesetAnims_Rustboro_WindyWater_VDests\[\]\s*=\s*\{(.*?)\};").Groups[1].Value;
        var destinations = Regex.Matches(table, @"TILE_OFFSET_4BPP\(NUM_TILES_IN_PRIMARY\s*\+\s*(\d+)\)")
            .Select(match => PrimaryTiles + int.Parse(match.Groups[1].Value)).ToArray();
        if (!destinations.SequenceEqual(new[] { 640, 644, 648, 652, 656, 660, 664, 668 }))
            throw new InvalidDataException("Rustboro destination table mismatch.");

        string[] Frames(string name, int expected)
        {
            string body = Match(text, @"\b" + name + @"\[\]\s*=\s*\{(.*?)\};").Groups[1].Value;
            var symbols = Regex.Matches(body, @"\b\w+\b");
            if (symbols.Count != expected)
                throw new InvalidDataException("Incomplete Rustboro frame sequence.");
            return symbols.Select(symbol => Match(text, @"\b" + Regex.Escape(symbol.Value) +
                """\[\]\s*=\s*INCGFX_U16\("([^"]+)"\s*,\s*"\.4bpp"\)""").Groups[1].Value).ToArray();
        }

        var water = Frames("gTilesetAnims_Rustboro_WindyWater", 8);
        var fountain = Frames("gTilesetAnims_Rustboro_Fountain", 2);
        var ticks = Enumerable.Range(0, AnimationPrograms.Cycle);
        var waterUploads = ticks.Select(tick => new AnimationUpload(tick,
            unchecked((ushort)(tick / 8 - tick % 8)) % 8, destinations[tick % 8])).ToArray();
        var fountainUploads = ticks.Where(tick => tick % 8 == 0)
            .Select(tick => new AnimationUpload(tick, tick / 8 % 2, 960)).ToArray();
        return
        [
            new("TilesetAnim_Rustboro", "QueueAnimTiles_Rustboro_WindyWater", 640, 4, 1, 0, water,
                "Source u16 subtraction; staggered slots; no palette mutation", BuildProgram(source, water, 4, waterUploads)),
            new("TilesetAnim_Rustboro", "QueueAnimTiles_Rustboro_Fountain", 960, 4, 8, 0, fountain,
                "After water at phase zero; no palette mutation", BuildProgram(source, fountain, 4, fountainUploads))
        ];
    }
}
