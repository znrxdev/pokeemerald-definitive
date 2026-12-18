namespace Emerald.MapImport;

/// <summary>Checks compiled transfers without opening source files or modifying pixels.</summary>
internal static class AnimationPrograms
{
    public const int Cycle = 256;
    private const int QueueCapacity = 20;

    public static void Validate(IEnumerable<AnimationTrack> tracks)
    {
        int[] queued = new int[Cycle];
        foreach (var track in tracks)
        {
            if (track.Program is not { } program)
                continue;
            if (program.CounterMax != Cycle || track.TileCount is < 1 or > 1024 ||
                track.Frames is not { Length: > 0 } || program.IndexedFrames?.Length != track.Frames.Length ||
                program.IndexedFrames.Any(frame => frame is null || frame.Length != track.TileCount * 64 ||
                    frame.Any(index => index > 15)) || program.Uploads is not { Length: > 0 })
                throw new InvalidDataException("Invalid source animation frames or schedule.");

            var ticks = new HashSet<int>();
            foreach (var upload in program.Uploads)
            {
                if (upload is null || upload.Tick is < 0 or >= Cycle || !ticks.Add(upload.Tick) ||
                    (uint)upload.Frame >= track.Frames.Length || upload.DestinationTile < 0 ||
                    upload.DestinationTile > 1024 - track.TileCount)
                    throw new InvalidDataException("Invalid source animation schedule or destination.");
                if (++queued[upload.Tick] > QueueCapacity)
                    throw new InvalidDataException("Source animation queue capacity exceeded.");
            }
            ValidateCallback(track, program);
        }
    }

    private static void ValidateCallback(AnimationTrack track, AnimationProgram program)
    {
        if (track.Callback == "TilesetAnim_Rustboro" && (track.TileCount != 4 || program.Uploads.Any(u => u.DestinationTile < 512 || u.DestinationTile % 4 != 0)))
            throw new InvalidDataException("Rustboro transfers must stay in aligned secondary tile slots.");
        if (track.Callback == "TilesetAnim_Rustboro")
        {
            bool water = track.Name == "QueueAnimTiles_Rustboro_WindyWater";
            if ((!water && track.Name != "QueueAnimTiles_Rustboro_Fountain") || track.Frames.Length != (water ? 8 : 2) ||
                program.Uploads.Length != (water ? 256 : 32) || program.Uploads.Any(u => water
                    ? u.DestinationTile != 640 + u.Tick % 8 * 4 || u.Frame != ((u.Tick / 8 - u.Tick % 8) & 7)
                    : u.Tick % 8 != 0 || u.DestinationTile != 960 || u.Frame != u.Tick / 8 % 2))
                throw new InvalidDataException("Incomplete or inconsistent Rustboro source schedule.");
        }
        if (track.Callback == "TilesetAnim_Building" &&
            (track.Name != "QueueAnimTiles_Building_TVTurnedOn" || track.TileCount != 4 ||
             program.Uploads.Length != 32 || program.Uploads.Any(upload => upload.DestinationTile != 496 ||
                 upload.Tick % 8 != 0 || upload.Frame != upload.Tick / 8 % track.Frames.Length)))
            throw new InvalidDataException("Building TV does not match the source upload program.");
        if (track.Callback is "TilesetAnim_General" or "TilesetAnim_Rustboro" or "TilesetAnim_Building")
            return;

        // A simple periodic transfer must reproduce every tick, not merely stay within bounds.
        if (!track.Callback.StartsWith("TilesetAnim_", StringComparison.Ordinal) ||
            !track.Name.StartsWith("QueueAnimTiles_", StringComparison.Ordinal) ||
            track.PeriodTicks is <= 0 or > Cycle || track.PhaseTick < 0 || track.PhaseTick >= track.PeriodTicks ||
            !program.Uploads.SequenceEqual(Enumerable.Range(0, Cycle)
                .Where(tick => tick % track.PeriodTicks == track.PhaseTick)
                .Select(tick => new AnimationUpload(tick, tick / track.PeriodTicks % track.Frames.Length,
                    track.DestinationTile))))
            throw new InvalidDataException("Unsupported executable animation callback or schedule.");
    }
}
