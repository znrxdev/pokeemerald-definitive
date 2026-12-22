using Emerald.Content;

namespace Emerald.Forge.Core;

public sealed record ForgeProjectFile(string Path, NativeProject Project, string Fingerprint);
public sealed record ForgePaint(NativePoint From, NativePoint To, string? Layer = null, string? Tile = null,
    NativeTerrain? Terrain = null, byte? Elevation = null);
public sealed record ForgeChanges(
    ForgePaint[]? Paint = null, NativePoint? Spawn = null, NativeActor[]? Actors = null, NativeEvent[]? Events = null,
    NativeConnection[]? Connections = null, NativeWarp[]? Warps = null, int? Width = null, int? Height = null,
    NativeLayer[]? Layers = null, string? Name = null, NativeStepTrigger[]? StepTriggers = null, NativeInteractPoint[]? InteractPoints = null);

public sealed class ForgeConflictException() : IOException("The project changed on disk. Reopen it before saving.");

public static partial class ForgeWorkspace
{
    public static ForgeProjectFile Open(string path)
    {
        path = Path.GetFullPath(path);
        byte[] bytes = NativeContentFiles.Read(path, NativeContentValidation.MaxDocumentBytes);
        var project = NativeContentFiles.Parse<NativeProject>(bytes);
        if (project.SchemaVersion != NativeContentJson.SchemaVersion)
            throw new InvalidDataException($"Expected Forge project schema {NativeContentJson.SchemaVersion}.");
        return new(path, project, NativeContentFiles.Fingerprint(bytes));
    }

    public static ForgeProjectFile Save(string path, NativeProject project, string expectedFingerprint)
    {
        path = Path.GetFullPath(path);
        var diagnostics = Validate(new(path, project, expectedFingerprint));
        if (diagnostics.Count > 0) throw new NativeContentException(diagnostics);
        byte[] bytes = NativeContentFiles.Encode(project);
        if (bytes.Length > NativeContentValidation.MaxDocumentBytes)
            throw new InvalidDataException("The project document exceeds the 16 MiB limit.");
        return NativeContentFiles.InExclusiveWrite(path, () =>
        {
            bool creating = expectedFingerprint.Length == 0;
            if (creating ? File.Exists(path) : !File.Exists(path) ||
                NativeContentFiles.Fingerprint(NativeContentFiles.Read(path, NativeContentValidation.MaxDocumentBytes)) != expectedFingerprint)
                throw new ForgeConflictException();
            NativeContentFiles.ReplaceFile(path, bytes, overwrite: !creating);
            return new ForgeProjectFile(path, project, NativeContentFiles.Fingerprint(bytes));
        });
    }

    public static IReadOnlyList<ContentDiagnostic> Validate(ForgeProjectFile source)
    {
        try
        {
            return NativeContentValidation.Validate(Compile(source.Project),
                asset => NativeContentFiles.ReadImage(DirectoryOf(source), asset));
        }
        catch (NativeContentException error) { return error.Diagnostics; }
    }

    public static string Build(ForgeProjectFile source, string output) =>
        NativePackage.Build(Compile(source.Project), DirectoryOf(source), output);

    public static NativeMap Map(NativeProject project, string id) =>
        project.Maps?.FirstOrDefault(x => x?.Id == id) ?? throw new KeyNotFoundException($"Unknown map '{id}'.");

    public static NativeTileset Tileset(NativeProject project, string id) =>
        project.Tilesets?.FirstOrDefault(x => x?.Id == id) ?? throw new KeyNotFoundException($"Unknown tileset '{id}'.");

    public static NativeProject CreateMap(NativeProject project, string id, string name, int width, int height, string tilesetId)
    {
        if (!NativeContentValidation.IsId(id) || project.Maps.Any(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException($"Map ID '{id}' is invalid or already exists.", nameof(id));
        CheckDimensions(width, height);
        var tileset = Tileset(project, tilesetId);
        var ground = Enumerable.Repeat<string?>(tileset.Tiles.FirstOrDefault()?.Id, width * height).ToArray();
        var map = new NativeMap(id, name, width, height, tileset.Id, new NativePoint(1, 1),
            new NativeTerrain[width * height], [new("ground", false, ground)]);
        return project with { Maps = [.. project.Maps, map] };
    }

    public static NativeProject Paint(NativeProject project, string mapId, ForgePaint edit) =>
        ReplaceMap(project, PaintMap(project, Map(project, mapId), edit));

    public static NativeProject SetCycling(NativeProject project, string mapId, bool? allowCycling) =>
        ReplaceMap(project, Map(project, mapId) with { AllowCycling = allowCycling });

    public static NativeProject SetCellVariants(NativeProject project, string mapId, NativeCellVariant[]? variants) =>
        ReplaceMap(project, Map(project, mapId) with { CellVariants = variants });

    public static NativeProject SetShop(NativeProject project, string mapId, NativeShop shop)
    {
        var map = Map(project, mapId);
        if (map.CampaignBase is null || NativeShop.FromCampaign(mapId) is null)
            throw new ArgumentException($"maps/{mapId}/shop: select a registered campaign shop.");
        if (shop.Validate(mapId) is { } error)
            throw new ArgumentException($"maps/{mapId}/shop/stock: {error}");
        return ReplaceMap(project, map with { Shop = shop });
    }

    public static NativeProject SetLighting(NativeProject project, string mapId, NativeLighting? lighting)
    {
        if (lighting is { IsValid: false }) throw new ArgumentException("Invalid light radius or victory increment.");
        return ReplaceMap(project, Map(project, mapId) with { Lighting = lighting });
    }

    public static NativeProject SetCampaignMusic(NativeProject project, string mapId, string? campaignMusic)
    {
        if (campaignMusic is not null &&
            (!campaignMusic.StartsWith("MUS_", StringComparison.Ordinal) || !NativeContentValidation.IsId(campaignMusic)))
            throw new ArgumentException("Use a campaign music catalog ID or clear the assignment.", nameof(campaignMusic));
        return ReplaceMap(project, Map(project, mapId) with { CampaignMusic = campaignMusic });
    }

    public static NativeProject SetEncounterTable(NativeProject project, string mapId, NativeEncounterMethod method,
        NativeWildEncounterTable? table)
    {
        if (!Enum.IsDefined(method) || table is not null && table.Method != method)
            throw new ArgumentException("The encounter table must match a supported method.", nameof(table));
        NativeMap map = Map(project, mapId);
        var tables = map.Encounters?.ToList() ?? [];
        int index = tables.FindIndex(existing => existing.Method == method);
        if (table is null)
        {
            if (index >= 0) tables.RemoveAt(index);
        }
        else if (index >= 0) tables[index] = table;
        else tables.Add(table);
        return ReplaceMap(project, map with { Encounters = tables.Count == 0 ? null : tables.ToArray() });
    }

    public static NativeProject Apply(NativeProject project, string mapId, ForgeChanges changes)
    {
        ArgumentNullException.ThrowIfNull(changes);
        var map = Map(project, mapId);
        map = Resize(map, changes.Width ?? map.Width, changes.Height ?? map.Height);
        map = map with
        {
            Spawn = changes.Spawn ?? map.Spawn,
            Actors = changes.Actors ?? map.Actors,
            Events = changes.Events ?? map.Events,
            StepTriggers = changes.StepTriggers is { } triggers ? (triggers.Length == 0 ? null : triggers) : map.StepTriggers,
            InteractPoints = changes.InteractPoints is { } points ? (points.Length == 0 ? null : points) : map.InteractPoints,
            Connections = changes.Connections ?? map.Connections,
            Warps = changes.Warps ?? map.Warps,
            Layers = changes.Layers ?? map.Layers,
            Name = changes.Name ?? map.Name
        };
        foreach (var edit in changes.Paint ?? []) map = PaintMap(project, map, edit);
        return ReplaceMap(project, map);
    }

    private static NativeProject ReplaceMap(NativeProject project, NativeMap map) =>
        project with { Maps = project.Maps.Select(existing => existing.Id == map.Id ? map : existing).ToArray() };

    private static NativeMap PaintMap(NativeProject project, NativeMap map, ForgePaint edit)
    {
        ArgumentNullException.ThrowIfNull(edit);
        if (!map.Contains(edit.From) || !map.Contains(edit.To))
            throw new ArgumentOutOfRangeException(nameof(edit), $"Paint region is outside '{map.Id}'.");
        if (edit.Layer is null && (edit.Tile is not null || edit is { Terrain: null, Elevation: null }))
            throw new ArgumentException("Specify a tile layer, terrain or elevation.", nameof(edit));
        if (edit.Elevation > 15 || (edit.Terrain is { } value && !Enum.IsDefined(value)))
            throw new ArgumentException("Use a recognized terrain and elevation 0 to 15.", nameof(edit));

        string?[]? tiles = null;
        var layers = map.Layers;
        if (edit.Layer is not null)
        {
            int layerIndex = Array.FindIndex(layers, layer => layer?.Id == edit.Layer);
            if (layerIndex < 0) throw new KeyNotFoundException($"Unknown layer '{edit.Layer}' on '{map.Id}'.");
            if (edit.Tile is { } tile && !Tileset(project, map.Tileset).Tiles.Any(candidate => candidate.Id == tile))
                throw new KeyNotFoundException($"Unknown tile '{tile}' in '{map.Tileset}'.");
            layers = (NativeLayer[])layers.Clone();
            tiles = (string?[])layers[layerIndex].Tiles.Clone();
            layers[layerIndex] = layers[layerIndex] with { Tiles = tiles };
        }
        var terrain = edit.Terrain.HasValue ? (NativeTerrain[])map.Terrain.Clone() : map.Terrain;
        var elevations = map.Elevations;
        if (edit.Elevation.HasValue)
            elevations = elevations is null ? Enumerable.Repeat((byte)3, map.Terrain.Length).ToArray() : (byte[])elevations.Clone();
        int left = Math.Min(edit.From.X, edit.To.X), right = Math.Max(edit.From.X, edit.To.X);
        int top = Math.Min(edit.From.Y, edit.To.Y), bottom = Math.Max(edit.From.Y, edit.To.Y);
        for (int y = top; y <= bottom; y++)
        for (int x = left; x <= right; x++)
        {
            int index = y * map.Width + x;
            if (tiles is not null) tiles[index] = edit.Tile;
            if (edit.Terrain is { } surface) terrain[index] = surface;
            if (edit.Elevation is { } height) elevations![index] = height;
        }
        return map with { Terrain = terrain, Elevations = elevations, Layers = layers };
    }

    private static NativeMap Resize(NativeMap map, int width, int height)
    {
        CheckDimensions(width, height);
        if (map.Width == width && map.Height == height) return map;
        T[] Transfer<T>(T[] cells, T initial)
        {
            if (cells.Length != map.Width * map.Height) throw new InvalidDataException($"Cell data for '{map.Id}' has the wrong length.");
            var result = Enumerable.Repeat(initial, width * height).ToArray();
            for (int row = 0; row < Math.Min(height, map.Height); row++)
                Array.Copy(cells, row * map.Width, result, row * width, Math.Min(width, map.Width));
            return result;
        }
        return map with
        {
            Width = width,
            Height = height,
            Terrain = Transfer(map.Terrain, NativeTerrain.Blocked),
            Elevations = map.Elevations is { } elevations ? Transfer(elevations, (byte)3) : null,
            Layers = map.Layers.Select(layer => layer with { Tiles = Transfer(layer.Tiles, (string?)null) }).ToArray()
        };
    }

    private static void CheckDimensions(int width, int height)
    {
        int max = NativeContentValidation.MaxMapExtent;
        if (width < 3 || height < 3 || width > max || height > max)
            throw new ArgumentOutOfRangeException(nameof(width), $"Map dimensions must be between 3 and {max}.");
    }

    private static string DirectoryOf(ForgeProjectFile source) => Path.GetDirectoryName(Path.GetFullPath(source.Path))!;
}
