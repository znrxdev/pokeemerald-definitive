using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Emerald.MapImport;

public static partial class MapImporter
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
        if (bytes.Length % 2 != 0)
            throw new InvalidDataException("Truncated little-endian u16 stream.");

        var words = new ushort[bytes.Length / 2];
        for (int i = 0; i < words.Length; i++)
            words[i] = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(i * 2, 2));
        return words;
    }

    public static ushort[] ReadPalette(string text) => IndexedPalette.Read(text);
    public static byte Expand5(int value) => IndexedPalette.Expand5(value);

    public static byte[] ImportFirstFrame(string imagePath, string palettePath, int width, int height)
    {
        var image = PngCodec.ReadIndexed(File.ReadAllBytes(imagePath));
        var palette = ReadPalette(File.ReadAllText(palettePath));
        var pixels = PngCodec.FrameRgba(image, palette, 0, 0, width, height);
        return PngCodec.WriteRgba(width, height, pixels);
    }

    public static ImportResult Import(SourceBundle source, string mapName, bool allowSourceGaps = false,
        IReadOnlyList<int>? extraMetatiles = null, bool timedSourceAnimations = false,
        IReadOnlySet<string>? timedAnimationTracks = null, bool baseTilesOnly = false)
    {
        if (string.IsNullOrWhiteSpace(mapName) || mapName is "." or ".." || mapName.IndexOfAny(['/', '\\', ':']) >= 0)
            throw new ArgumentException("Expected a map directory name.", nameof(mapName));

        using var document = JsonDocument.Parse(source.Text($"data/maps/{mapName}/map.json"));
        var header = document.RootElement.Clone();
        if (header.GetProperty("name").GetString() != mapName)
            throw new InvalidDataException("Map directory/name mismatch.");

        string layoutId = header.GetProperty("layout").GetString()!;
        using var layouts = JsonDocument.Parse(source.Bytes("data/layouts/layouts.json"));
        var layout = layouts.RootElement.GetProperty("layouts").EnumerateArray()
            .Single(candidate => candidate.GetProperty("id").GetString() == layoutId).Clone();
        if (layout.GetProperty("layout_version").GetString() != "emerald")
            throw new InvalidDataException("Only source-verified Emerald layout format is supported.");
        int width = layout.GetProperty("width").GetInt32();
        int height = layout.GetProperty("height").GetInt32();
        if (width is < 1 or > 1024 || height is < 1 or > 1024)
            throw new InvalidDataException("Invalid map dimensions.");

        VerifyFieldLayout(source);
        var (primary, secondary) = ReadTilesets(source, layout);
        if (baseTilesOnly && (allowSourceGaps || timedSourceAnimations || timedAnimationTracks is { Count: > 0 }))
            throw new ArgumentException("Base tiles only requires complete artwork and no timed animation options.");
        bool timed = timedSourceAnimations || secondary.Info.Callback == "InitTilesetAnim_Rustboro";
        string animationSource = baseTilesOnly ? "" : source.Text("src/tileset_anims.c");
        AnimationTrack[] tracks = baseTilesOnly ? [] : ReadAnimations(source, animationSource, primary.Info.Callback, timed, timedAnimationTracks)
            .Concat(ReadAnimations(source, animationSource, secondary.Info.Callback, timed, timedAnimationTracks)).ToArray();
        if (timedAnimationTracks?.Except(tracks.Select(track => track.Name)).ToArray() is { Length: > 0 } missingTracks)
            throw new InvalidDataException("Unknown animation tracks: " + string.Join(", ", missingTracks));
        AnimationPrograms.Validate(tracks);

        var palettes = Enumerable.Range(0, PaletteCount)
            .Select(bank => bank < PrimaryPalettes ? primary.Palettes[bank] : secondary.Palettes[bank])
            .Select(path => ReadPalette(source.Text(path))).ToArray();
        var mapWords = Words(source.Bytes(layout.GetProperty("blockdata_filepath").GetString()!));
        if (mapWords.Length != checked(width * height))
            throw new InvalidDataException("Layout length does not match dimensions.");

        var cells = mapWords.Select((word, index) => DecodeCell(index % width, index / width, word)).ToArray();
        var extras = (extraMetatiles ?? []).ToHashSet();
        var metatiles = cells.Select(cell => cell.MetatileId).Concat(extras).Distinct().Order()
            .Select(id => ReadMetatile(id, primary, secondary)).ToArray();
        var artwork = BuildAtlas(source, primary, secondary, cells, metatiles, extras, tracks, palettes, allowSourceGaps);
        var border = Words(source.Bytes(layout.GetProperty("border_filepath").GetString()!));
        string animationPolicy = baseTilesOnly
            ? $"Base tiles only. Animation callbacks omitted: {primary.Info.Callback}, {secondary.Info.Callback}."
            : timed ? "Source base tiles at load; counter starts at zero; increment then queued indexed uploads at fixed 60 Hz; reset on map load."
            : timedAnimationTracks is { Count: > 0 } ? "Selected tracks play source indexed uploads at fixed 60 Hz; remaining tracks retain the first declared frame."
            : "Static first declared frame per imported animation track; frame order and timing retained, not played.";
        var map = new ImportedMap(1, mapName, width, height, "emerald", PrimaryTiles, PrimaryMetatiles,
            PrimaryPalettes, header, layout, border, [primary.Info, secondary.Info], cells, metatiles,
            artwork.Draw, artwork.Entries, palettes, tracks, source.Sources, artwork.Gaps, animationPolicy,
            "JASC → BGR555 → replicated RGB5; palette index 0 transparent on all BG; backdrop black.");
        return new(map, AtlasPixels.Width, AtlasPixels.Height(artwork.Entries.Length), artwork.Pixels);
    }

    private const int PrimaryTiles = 512;
    private const int PrimaryMetatiles = 512;
    private const int PrimaryPalettes = 6;
    private const int PaletteCount = 13;

    private static void VerifyFieldLayout(SourceBundle source)
    {
        string constants = source.Text("include/fieldmap.h");
        if (Constant(constants, "NUM_TILES_IN_PRIMARY") != PrimaryTiles ||
            Constant(constants, "NUM_METATILES_IN_PRIMARY") != PrimaryMetatiles ||
            Constant(constants, "NUM_PALS_IN_PRIMARY") != PrimaryPalettes ||
            Constant(constants, "NUM_PALS_TOTAL") != PaletteCount)
            throw new InvalidDataException("Unverified namespace configuration.");

        string masks = source.Text("include/global.fieldmap.h");
        if (Constant(masks, "MAPGRID_METATILE_ID_MASK") != 0x3ff ||
            Constant(masks, "MAPGRID_COLLISION_MASK") != 0xc00 ||
            Constant(masks, "MAPGRID_ELEVATION_MASK") != 0xf000 ||
            Constant(masks, "METATILE_ATTR_LAYER_MASK") != 0xf000)
            throw new InvalidDataException("Unverified bit layout.");

        // Record the reference implementations and behavior definitions in provenance.
        source.Bytes("src/field_camera.c");
        source.Bytes("src/fieldmap.c");
        source.Bytes("include/constants/metatile_behaviors.h");
    }

    private static Match Match(string text, string pattern)
    {
        var match = Regex.Match(text, pattern, RegexOptions.Singleline | RegexOptions.CultureInvariant);
        return match.Success ? match : throw new InvalidDataException("Source declaration does not match supported grammar: " + pattern);
    }
    private static int Constant(string text, string name)
    {
        string value = Match(text, @"#define\s+" + Regex.Escape(name) + @"\s+(0x[0-9A-Fa-f]+|\d+)\b").Groups[1].Value;
        return value.StartsWith("0x", StringComparison.Ordinal) ? Convert.ToInt32(value[2..], 16) : int.Parse(value);
    }
    public static void Write(ImportResult result, string output)
    {
        Directory.CreateDirectory(output);
        var map = JsonSerializer.SerializeToUtf8Bytes(result.Map, MapJson.Options);
        var atlas = PngCodec.WriteRgba(result.AtlasWidth, result.AtlasHeight, result.AtlasRgba);
        var files = new[] { (Name: "map.json", Bytes: map), (Name: "atlas.png", Bytes: atlas) };
        foreach (var file in files)
            File.WriteAllBytes(Path.Combine(output, file.Name), file.Bytes);

        var manifest = new
        {
            schema = 1,
            map = result.Map.Name,
            files = files.Select(file => new { path = file.Name, sha256 = Convert.ToHexString(SHA256.HashData(file.Bytes)) })
        };
        File.WriteAllBytes(Path.Combine(output, "manifest.json"), JsonSerializer.SerializeToUtf8Bytes(manifest, MapJson.Options));
    }
}
