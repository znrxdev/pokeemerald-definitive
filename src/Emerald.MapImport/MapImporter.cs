using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Emerald.MapImport;

/// <summary>Lectura confinada a un bundle explícito; no busca repositorios por ancestros.</summary>
public sealed class SourceBundle(string root)
{
    private readonly string _root = Path.GetFullPath(root) + Path.DirectorySeparatorChar;
    private readonly SortedDictionary<string, SourceHash> _read = new(StringComparer.Ordinal);
    public SourceHash[] Sources => _read.Values.ToArray();
    public byte[] Bytes(string relative)
    {
        if (Path.IsPathRooted(relative))throw new InvalidDataException("Source path must be relative.");
        var path = Path.GetFullPath(Path.Combine(_root, relative));
        if (!path.StartsWith(_root, StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Source path escapes bundle.");
        byte[] bytes = File.ReadAllBytes(path);_read[relative.Replace('\\','/')] = new(relative.Replace('\\','/'), Convert.ToHexString(SHA256.HashData(bytes)), bytes.Length);return bytes;
    }
    public string Text(string relative) => System.Text.Encoding.UTF8.GetString(Bytes(relative));
}

public static class MapImporter
{
    public static MapCell DecodeCell(int x, int y, ushort raw) => new(x, y, raw, raw & 0x3ff, (raw >> 10) & 3, raw >> 12);
    public static TileReference DecodeTile(ushort raw) => new(raw, raw & 0x3ff, raw >> 12, (raw & 0x400) != 0, (raw & 0x800) != 0);
    public static int BackgroundFor(int layerType, int slot) => layerType switch
    {
        0 => slot < 4 ? 2 : 1,
        1 => slot < 4 ? 3 : 2,
        2 => slot < 4 ? 3 : 1,
        _ => throw new InvalidDataException("Unsupported metatile layer type.")
    };
    public static ushort[] Words(byte[] bytes)
    {
        if (bytes.Length % 2 != 0)throw new InvalidDataException("Truncated little-endian u16 stream.");
        var words = new ushort[bytes.Length / 2];for (int i = 0; i < words.Length; i++)words[i] = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(i * 2, 2));return words;
    }
    public static ushort[] ReadPalette(string text)
    {
        string[] lines = text.Split(['\r','\n'], StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length != 19 || lines[0] != "JASC-PAL" || lines[1] != "0100" || lines[2] != "16")throw new InvalidDataException("Expected a 16-color JASC palette.");
        return lines.Skip(3).Select(line =>
        {
            var rgb = line.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray();
            if (rgb.Length != 3 || rgb.Any(v => v is < 0 or > 255))throw new InvalidDataException("Invalid palette channel.");
            return (ushort)((rgb[0] >> 3) | ((rgb[1] >> 3) << 5) | ((rgb[2] >> 3) << 10));
        }).ToArray();
    }
    public static byte Expand5(int value) => (byte)((value << 3) | (value >> 2));

    public static ImportResult Import(SourceBundle source, string mapName, bool allowSourceGaps = false,
        IReadOnlyList<int>? extraMetatiles = null, bool timedSourceAnimations = false,
        IReadOnlySet<string>? timedAnimationTracks = null)
    {
        string headerText = source.Text($"data/maps/{mapName}/map.json");
        var header = JsonDocument.Parse(headerText).RootElement.Clone();
        if (header.GetProperty("name").GetString() != mapName)throw new InvalidDataException("Map directory/name mismatch.");
        var layouts = JsonDocument.Parse(source.Bytes("data/layouts/layouts.json"));
        var layout = layouts.RootElement.GetProperty("layouts").EnumerateArray().Single(x => x.GetProperty("id").GetString() == header.GetProperty("layout").GetString()).Clone();
        if (layout.GetProperty("layout_version").GetString() != "emerald")throw new InvalidDataException("Only source-verified Emerald layout format is supported.");
        int width = layout.GetProperty("width").GetInt32(), height = layout.GetProperty("height").GetInt32();
        if (width is < 1 or > 1024 || height is < 1 or > 1024)throw new InvalidDataException("Invalid map dimensions.");
        string constants = source.Text("include/fieldmap.h");
        int primaryTiles = Constant(constants, "NUM_TILES_IN_PRIMARY"), primaryMetatiles = Constant(constants, "NUM_METATILES_IN_PRIMARY"), primaryPalettes = Constant(constants, "NUM_PALS_IN_PRIMARY"), paletteTotal = Constant(constants, "NUM_PALS_TOTAL");
        if (primaryTiles != 512 || primaryMetatiles != 512 || primaryPalettes != 6 || paletteTotal != 13)throw new InvalidDataException("Unverified namespace configuration.");
        // Las máscaras se verifican contra la referencia, no se infieren del tamaño de un asset.
        string masks = source.Text("include/global.fieldmap.h");
        if (Constant(masks,"MAPGRID_METATILE_ID_MASK") != 0x3ff || Constant(masks,"MAPGRID_COLLISION_MASK") != 0xc00 || Constant(masks,"MAPGRID_ELEVATION_MASK") != 0xf000 || Constant(masks,"METATILE_ATTR_LAYER_MASK") != 0xf000)throw new InvalidDataException("Unverified bit layout.");
        source.Text("src/field_camera.c");source.Text("src/fieldmap.c");source.Text("include/constants/metatile_behaviors.h");
        string headers = source.Text("src/data/tilesets/headers.h"), graphics = source.Text("src/graphics.c") + "\n" + source.Text("src/data/tilesets/graphics.h"), metaHeaders = source.Text("src/data/tilesets/metatiles.h"), animationSource = source.Text("src/tileset_anims.c");
        var primary = ReadTileset(source, layout.GetProperty("primary_tileset").GetString()!, headers, graphics, metaHeaders);
        var secondary = ReadTileset(source, layout.GetProperty("secondary_tileset").GetString()!, headers, graphics, metaHeaders);
        if (primary.Info.IsSecondary || !secondary.Info.IsSecondary)throw new InvalidDataException("Primary/secondary identity mismatch.");
        bool timed = timedSourceAnimations || secondary.Info.Callback == "InitTilesetAnim_Rustboro";
        var tracks = ReadAnimations(source, animationSource, primary.Info.Callback, timed, timedAnimationTracks)
            .Concat(ReadAnimations(source, animationSource, secondary.Info.Callback, timed, timedAnimationTracks)).ToArray();
        if (timedAnimationTracks?.Except(tracks.Select(track => track.Name)).ToArray() is { Length: > 0 } missingTracks)
            throw new InvalidDataException("Unknown animation tracks: " + string.Join(", ", missingTracks));
        MapAnimationState.Validate(tracks);
        ushort[][] palettes = Enumerable.Range(0, paletteTotal).Select(bank => ReadPalette(source.Text(bank < primaryPalettes ? primary.Palettes[bank] : secondary.Palettes[bank]))).ToArray();
        var mapWords = Words(source.Bytes(layout.GetProperty("blockdata_filepath").GetString()!));
        if (mapWords.Length != checked(width * height))throw new InvalidDataException("Layout length does not match dimensions.");
        var cells = mapWords.Select((raw,i) => DecodeCell(i % width, i / width, raw)).ToArray();
        var metatiles = cells.Select(c => c.MetatileId).Concat(extraMetatiles??[]).Distinct().Order().Select(id =>
        {
            var data = id < primaryMetatiles ? primary : secondary;int local = id < primaryMetatiles ? id : id - primaryMetatiles;
            if ((uint)local >= data.Attributes.Length || local * 8 + 7 >= data.Words.Length)throw new InvalidDataException($"Metatile {id} outside source table.");
            ushort attr = data.Attributes[local];int layer = attr >> 12;if (layer > 2)throw new InvalidDataException($"Unknown layer {layer} at metatile {id}.");
            return new Metatile(id, data.Info.Id, attr, attr & 255, layer, data.Words.AsSpan(local * 8, 8).ToArray().Select(DecodeTile).ToArray());
        }).ToArray();
        var byId = metatiles.ToDictionary(x => x.Id);
        var pending = new List<(int X,int Y,int Bg,TileReference Tile)>();
        foreach (var cell in cells)
        {
            var metatile = byId[cell.MetatileId];
            // Se conservan los tres BG, incluidos 0x3014 y tile 0 que DrawMetatile escribe como relleno.
            int unused = metatile.LayerType switch { 0 => 3, 1 => 1, 2 => 2, _ => throw new InvalidDataException() };
            ushort filler = metatile.LayerType == 0 ? (ushort)0x3014 : (ushort)0;
            for (int q = 0; q < 4; q++)pending.Add((cell.X * 2 + q % 2,cell.Y * 2 + q / 2,unused,DecodeTile(filler)));
            for (int slot = 0; slot < 8; slot++)pending.Add((cell.X * 2 + slot % 2,cell.Y * 2 + (slot % 4) / 2,BackgroundFor(metatile.LayerType,slot),metatile.Tiles[slot]));
        }
        var animationImages = tracks.Where(t => t.Program is null).Select(t => (Track:t,Image:PngCodec.ReadIndexed(source.Bytes(t.Frames[0])))).ToArray();
        foreach (var (track,image)in animationImages)if (image.TileCount < track.TileCount)throw new InvalidDataException("Animation frame is shorter than source DMA length.");
        var keys = pending.Select(p => (p.Tile.TileId,p.Tile.Palette)).Concat(metatiles.Where(m=>(extraMetatiles??[]).Contains(m.Id)).SelectMany(m=>m.Tiles).Select(t=>(t.TileId,t.Palette))).Distinct().OrderBy(x => x.TileId).ThenBy(x => x.Palette).ToArray();
        var atlas = keys.Select((key,index) => new AtlasEntry(index,key.TileId,key.Palette,key.TileId < primaryTiles ? primary.Info.TilesPath : secondary.Info.TilesPath,key.TileId < primaryTiles ? key.TileId : key.TileId - primaryTiles)).ToArray();
        const int columns = 32;int atlasWidth = columns * 8, atlasHeight = Math.Max(1,(atlas.Length + columns - 1) / columns) * 8;
        var rgba = new byte[atlasWidth * atlasHeight * 4];var gaps = new List<SourceGap>();
        foreach (var entry in atlas)
        {
            var data = entry.TileId < primaryTiles ? primary : secondary;
            var animation = animationImages.Where(x => entry.TileId >= x.Track.DestinationTile && entry.TileId < x.Track.DestinationTile + x.Track.TileCount).ToArray();
            if (animation.Length > 1)throw new InvalidDataException("Overlapping animation ranges need an explicit scheduling adapter.");
            bool missingPalette = (uint)entry.Palette >= paletteTotal;
            bool missingTile = (uint)entry.LocalTile >= data.Info.TileCount && animation.Length == 0;
            if (missingPalette || missingTile)
            {
                string reason = $"SOURCE_REFERENCE_UNSUPPORTED: tile={entry.TileId}, palette={entry.Palette}; missingTile={missingTile}, missingPalette={missingPalette}.";
                if (!allowSourceGaps)throw new InvalidDataException(reason);
                // No se inventa color ni tile: el hueco permanece transparente y se marca en el visor.
                gaps.Add(new(entry.Index,entry.TileId,entry.Palette,reason));continue;
            }
            for (int y = 0; y < 8; y++)for (int x = 0; x < 8; x++)
            {
                byte colorIndex = animation.Length == 1 ? animation[0].Image.TilePixel(entry.TileId - animation[0].Track.DestinationTile,x,y) : data.Image.TilePixel(entry.LocalTile,x,y);
                int pixel = (((entry.Index / columns) * 8 + y) * atlasWidth + (entry.Index % columns) * 8 + x) * 4;ushort color = palettes[entry.Palette][colorIndex];
                rgba[pixel] = Expand5(color & 31);rgba[pixel+1] = Expand5((color >> 5)&31);rgba[pixel+2] = Expand5((color >> 10)&31);rgba[pixel+3] = colorIndex == 0 ? (byte)0 : (byte)255;
            }
        }
        var indices = atlas.ToDictionary(a => (a.TileId,a.Palette),a => a.Index);
        var draw = pending.OrderBy(p => p.Bg).ThenBy(p => p.Y).ThenBy(p => p.X).Select(p => new DrawCell(p.X,p.Y,p.Bg,p.Tile.Raw,indices[(p.Tile.TileId,p.Tile.Palette)],p.Tile.FlipH,p.Tile.FlipV)).ToArray();
        var border = Words(source.Bytes(layout.GetProperty("border_filepath").GetString()!));
        string animationPolicy = timed ? "Source base tiles at load; counter starts at zero; increment then queued indexed uploads at fixed 60 Hz; reset on map load."
            : timedAnimationTracks is { Count: > 0 } ? "Selected tracks play source indexed uploads at fixed 60 Hz; remaining tracks retain the first declared frame."
            : "Static first declared frame per imported animation track; frame order and timing retained, not played.";
        return new(new(1,mapName,width,height,"emerald",primaryTiles,primaryMetatiles,primaryPalettes,header,layout,border,[primary.Info,secondary.Info],cells,metatiles,draw,atlas,palettes,tracks,source.Sources,gaps.ToArray(),animationPolicy,"JASC → BGR555 → replicated RGB5; palette index 0 transparent on all BG; backdrop black."),atlasWidth,atlasHeight,rgba);
    }

    private sealed record TilesetData(TilesetInfo Info, IndexedImage Image, ushort[] Words, ushort[] Attributes, string[] Palettes);
    private static TilesetData ReadTileset(SourceBundle source,string id,string headers,string graphics,string metas)
    {
        string body = Match(headers,@"\b"+Regex.Escape(id)+@"\s*=\s*\{(.*?)\};").Groups[1].Value;
        string Field(string name) => Match(body,@"\."+name+@"\s*=\s*(\w+)").Groups[1].Value;
        if(id=="gTileset_Rustboro"&&Field("callback")!="InitTilesetAnim_Rustboro")throw new InvalidDataException("Rustboro source callback was omitted or replaced.");
        string tileSymbol = Field("tiles"),palSymbol = Field("palettes"),metaSymbol = Field("metatiles"),attrSymbol = Field("metatileAttributes");
        var tileMatch = Match(graphics,@"\b"+Regex.Escape(tileSymbol)+"""\[\]\s*=\s*INCGFX_U\d+\("([^"]+)"([^;]*);""");
        string tilePath = tileMatch.Groups[1].Value;var image = PngCodec.ReadIndexed(source.Bytes(tilePath));
        var countMatch = Regex.Match(tileMatch.Groups[2].Value,@"-num_tiles\s+(\d+)");int tileCount = countMatch.Success ? int.Parse(countMatch.Groups[1].Value) : image.TileCount;
        if (tileCount > image.TileCount || image.Width % 8 != 0 || image.Height % 8 != 0)throw new InvalidDataException("Invalid source tile count.");
        string Bin(string symbol) => Match(metas,@"\b"+Regex.Escape(symbol)+"""\[\]\s*=\s*INCBIN_U16\("([^"]+)"\)""").Groups[1].Value;
        string meta = Bin(metaSymbol),attrs = Bin(attrSymbol);
        string palBody = Match(graphics,@"\b"+Regex.Escape(palSymbol)+@"\[\]\[16\]\s*=\s*\{(.*?)\};").Groups[1].Value;
        string[] palettes = Regex.Matches(palBody,"""INCGFX_U16\("([^"]+)"\s*,""").Select(m => m.Groups[1].Value).ToArray();
        if (palettes.Length < 13)throw new InvalidDataException("Incomplete palette table.");
        var words = Words(source.Bytes(meta));var attributes = Words(source.Bytes(attrs));
        if (words.Length % 8 != 0 || attributes.Length != words.Length / 8)throw new InvalidDataException("Metatile/attribute count mismatch.");
        return new(new(id,Field("isSecondary") == "TRUE",tilePath,tileCount,meta,attrs,Field("callback")),image,words,attributes,palettes);
    }
    private static AnimationTrack[] ReadAnimations(SourceBundle source,string text,string init,bool timed,
        IReadOnlySet<string>? timedTracks)
    {
        if (init == "NULL")return [];
        string Body(string name) => Match(text,@"\b"+Regex.Escape(name)+@"\([^;{}]*\)\s*\{(.*?)\}").Groups[1].Value;
        string body = Body(init);string callback = Match(body,@"s(?:Primary|Secondary)TilesetAnimCallback\s*=\s*(\w+)").Groups[1].Value;
        if (init == "InitTilesetAnim_Rustboro" && callback != "TilesetAnim_Rustboro")throw new InvalidDataException("Rustboro animation callback is required.");
        if (callback == "NULL")return [];
        if (callback == "TilesetAnim_Rustboro")return ReadRustboro(source,text);
        var tracks = new List<AnimationTrack>();string driver = Body(callback);
        var requests = Regex.Matches(driver,@"if\s*\(timer\s*%\s*(\d+)\s*==\s*(\d+)\)\s*(QueueAnimTiles_\w+)\(timer\s*/\s*(\d+)\);");
        if (requests.Count == 0)throw new InvalidDataException("Animation callback is outside verified import grammar: "+callback);
        foreach (Match request in requests)
        {
            string queue = request.Groups[3].Value;var upload = Match(Body(queue),@"AppendTilesetAnimToBuffer\((\w+)\[[^\]]+\],\s*\(u16\s*\*\)\(BG_VRAM\s*\+\s*TILE_OFFSET_4BPP\((\d+)\)\),\s*(\d+)\s*\*\s*TILE_SIZE_4BPP\)");
            string array = upload.Groups[1].Value;string arrayBody = Match(text,@"\b"+Regex.Escape(array)+@"\[\]\s*=\s*\{(.*?)\};").Groups[1].Value;
            string[] frames = Regex.Matches(arrayBody,@"\b\w+\b").Select(m => Match(text,@"\b"+Regex.Escape(m.Value)+"""\[\]\s*=\s*INCGFX_U16\("([^"]+)"\s*,""").Groups[1].Value).ToArray();
            if (frames.Length == 0)throw new InvalidDataException("Empty animation.");foreach (string frame in frames)source.Bytes(frame);
            int destination = int.Parse(upload.Groups[2].Value), count = int.Parse(upload.Groups[3].Value), period = int.Parse(request.Groups[4].Value), phase = int.Parse(request.Groups[2].Value);
            var track = new AnimationTrack(callback,queue,destination,count,period,phase,frames,"First frame frozen; source sequence retained.");
            if (timed || timedTracks?.Contains(queue) == true)track = track with { Policy="Increment before callback; source indexed uploads", Program=Program(source,frames,count,Enumerable.Range(0,256).Where(t=>t%period==phase).Select(t=>new AnimationUpload(t,t/period%frames.Length,destination)).ToArray()) };
            tracks.Add(track);
        }
        return tracks.ToArray();
    }
    private static AnimationProgram Program(SourceBundle source,string[] frames,int count,AnimationUpload[] uploads)
    {
        var pixels = frames.Select(path =>
        {
            var image = PngCodec.ReadIndexed(source.Bytes(path));
            if (image.TileCount != count)throw new InvalidDataException("Animation frame does not match the source transfer length.");
            return Enumerable.Range(0,count*64).Select(i=>image.TilePixel(i/64,i%8,i%64/8)).ToArray();
        }).ToArray();
        return new(256,uploads,pixels);
    }
    private static AnimationTrack[] ReadRustboro(SourceBundle source,string text)
    {
        // Adaptador acotado al callback verificado; un cambio fuente no se acepta por aproximación.
        string Compact(string s)=>Regex.Replace(s,@"\s+","");
        void Require(string fragment)
        {
            if (!Compact(text).Contains(Compact(fragment),StringComparison.Ordinal))throw new InvalidDataException("Rustboro source contract changed: "+fragment);
        }
        Require("void InitTilesetAnim_General(void) { sPrimaryTilesetAnimCounter = 0; sPrimaryTilesetAnimCounterMax = 256; sPrimaryTilesetAnimCallback = TilesetAnim_General; }");
        Require("void InitTilesetAnim_Rustboro(void) { sSecondaryTilesetAnimCounter = 0; sSecondaryTilesetAnimCounterMax = sPrimaryTilesetAnimCounterMax; sSecondaryTilesetAnimCallback = TilesetAnim_Rustboro; }");
        Require("if (++sSecondaryTilesetAnimCounter >= sSecondaryTilesetAnimCounterMax) sSecondaryTilesetAnimCounter = 0;");
        string driver="static void TilesetAnim_Rustboro(u16 timer) { if (timer % 8 == 0) { QueueAnimTiles_Rustboro_WindyWater(timer / 8, 0); QueueAnimTiles_Rustboro_Fountain(timer / 8); }";
        for(int phase=1;phase<8;phase++)driver+=$"if (timer % 8 == {phase}) QueueAnimTiles_Rustboro_WindyWater(timer / 8, {phase});";
        Require(driver+"}");
        Require("static void QueueAnimTiles_Rustboro_WindyWater(u16 timer_div, u8 timer_mod) { timer_div -= timer_mod; timer_div %= ARRAY_COUNT(gTilesetAnims_Rustboro_WindyWater); if (gTilesetAnims_Rustboro_WindyWater[timer_div]) AppendTilesetAnimToBuffer(gTilesetAnims_Rustboro_WindyWater[timer_div], gTilesetAnims_Rustboro_WindyWater_VDests[timer_mod], 4 * TILE_SIZE_4BPP); }");
        Require("static void QueueAnimTiles_Rustboro_Fountain(u16 timer) { u16 i = timer % ARRAY_COUNT(gTilesetAnims_Rustboro_Fountain); AppendTilesetAnimToBuffer(gTilesetAnims_Rustboro_Fountain[i], (u16 *)(BG_VRAM + TILE_OFFSET_4BPP(NUM_TILES_IN_PRIMARY + 448)), 4 * TILE_SIZE_4BPP); }");
        var destinations=Regex.Matches(Match(text,@"gTilesetAnims_Rustboro_WindyWater_VDests\[\]\s*=\s*\{(.*?)\};").Groups[1].Value,@"TILE_OFFSET_4BPP\(NUM_TILES_IN_PRIMARY\s*\+\s*(\d+)\)").Select(m=>512+int.Parse(m.Groups[1].Value)).ToArray();
        if(!destinations.SequenceEqual(new[]{640,644,648,652,656,660,664,668}))throw new InvalidDataException("Rustboro destination table mismatch.");
        string[] Frames(string name,int expected)
        {
            string body=Match(text,@"\b"+name+@"\[\]\s*=\s*\{(.*?)\};").Groups[1].Value;
            string[] symbols=Regex.Matches(body,@"\b\w+\b").Select(m=>m.Value).ToArray();
            if(symbols.Length!=expected)throw new InvalidDataException("Incomplete Rustboro frame sequence.");
            return symbols.Select(symbol=>Match(text,@"\b"+symbol+"""\[\]\s*=\s*INCGFX_U16\("([^"]+)"\s*,\s*"\.4bpp"\)""").Groups[1].Value).ToArray();
        }
        string[] water=Frames("gTilesetAnims_Rustboro_WindyWater",8),fountain=Frames("gTilesetAnims_Rustboro_Fountain",2);
        var waterUploads=Enumerable.Range(0,256).Select(t=>new AnimationUpload(t,unchecked((ushort)(t/8-t%8))%8,destinations[t%8])).ToArray();
        var fountainUploads=Enumerable.Range(0,256).Where(t=>t%8==0).Select(t=>new AnimationUpload(t,t/8%2,960)).ToArray();
        return [new("TilesetAnim_Rustboro","QueueAnimTiles_Rustboro_WindyWater",640,4,1,0,water,"Source u16 subtraction; staggered slots; no palette mutation",Program(source,water,4,waterUploads)),
            new("TilesetAnim_Rustboro","QueueAnimTiles_Rustboro_Fountain",960,4,8,0,fountain,"After water at phase zero; no palette mutation",Program(source,fountain,4,fountainUploads))];
    }
    private static Match Match(string text,string pattern)
    {
        var match = Regex.Match(text,pattern,RegexOptions.Singleline | RegexOptions.CultureInvariant);return match.Success ? match : throw new InvalidDataException("Source declaration does not match supported grammar: "+pattern);
    }
    private static int Constant(string text,string name)
    {
        string value = Match(text,@"#define\s+"+Regex.Escape(name)+@"\s+(0x[0-9A-Fa-f]+|\d+)\b").Groups[1].Value;
        return value.StartsWith("0x",StringComparison.Ordinal) ? Convert.ToInt32(value[2..],16) : int.Parse(value);
    }
    public static void Write(ImportResult result,string output)
    {
        Directory.CreateDirectory(output);File.WriteAllText(Path.Combine(output,"map.json"),JsonSerializer.Serialize(result.Map,MapJson.Options));
        File.WriteAllBytes(Path.Combine(output,"atlas.png"),PngCodec.WriteRgba(result.AtlasWidth,result.AtlasHeight,result.AtlasRgba));
        var files = new[] { "map.json","atlas.png" }.Select(name => new { path=name,sha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(output,name)))) });
        File.WriteAllText(Path.Combine(output,"manifest.json"),JsonSerializer.Serialize(new { schema=1,map=result.Map.Name,files },MapJson.Options));
    }
}
