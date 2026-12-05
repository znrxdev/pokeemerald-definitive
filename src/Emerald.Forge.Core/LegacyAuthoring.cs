using Emerald.Content;
using Emerald.MapImport;
using Emerald.World;

namespace Emerald.Forge.Core;

public static partial class LegacyWorkspace
{
    private sealed record RecipeLibrary(int SchemaVersion, MapRecipe[] Maps);
    private sealed record MapRecipe(string Map, PrefabRecipe[] Prefabs, BrushRecipe[] Brushes);
    private sealed record PrefabRecipe(string Id, string Name, string Category, NativeRegion Region, NativePoint Anchor,
        string? SourceMap = null);
    private sealed record BrushRecipe(string Id, string Name, string Category, NativeBrushKind Kind,
        NativeTerrain? Navigation, BrushPiece[] Tiles, string? ConnectionGroup = null);
    private sealed record BrushPiece(int Mask, int Metatile);

    private static readonly Lazy<RecipeLibrary> Recipes = new(() =>
    {
        using var stream = typeof(LegacyWorkspace).Assembly.GetManifestResourceStream(
            "Emerald.Forge.Core.Resources.hoenn-authoring-v1.json");
        if (stream is null) throw new InvalidDataException("The integrated authoring catalog is missing.");
        using var bytes = new MemoryStream();
        stream.CopyTo(bytes);
        var library = NativeContentFiles.Parse<RecipeLibrary>(bytes.ToArray());
        if (library.SchemaVersion != 1 || library.Maps.Select(map => map.Map).Distinct(StringComparer.Ordinal).Count() != library.Maps.Length)
            throw new InvalidDataException("The integrated authoring catalog is invalid.");
        return library;
    });

    public static IReadOnlyList<NativePrefab> Prefabs(LegacyMapFile map, LegacyTilesetPalette? palette = null)
    {
        var recipes = Recipes.Value.Maps.SingleOrDefault(item => item.Map == map.Id)?.Prefabs;
        if (recipes is not { Length: > 0 }) return [];
        palette ??= TilePalette(map);
        var sources = new Dictionary<string, LegacyMapFile>(StringComparer.Ordinal) { [map.Id] = map };
        return recipes.Select(recipe =>
        {
            string sourceId = recipe.SourceMap ?? map.Id;
            if (!sources.TryGetValue(sourceId, out var source))
                sources.Add(sourceId, source = Open(map.HostDirectory, sourceId));
            if (source != map) CheckSharedPrimaryArtwork(source, map, recipe.Region);
            return ExtractPrefab(source, recipe.Id, recipe.Name, recipe.Category, recipe.Region, recipe.Anchor, palette);
        }).ToArray();
    }

    private static void CheckSharedPrimaryArtwork(LegacyMapFile source, LegacyMapFile target, NativeRegion region)
    {
        var primary = source.Contract.Tilesets.Single(tileset => !tileset.IsSecondary);
        var destination = target.Contract.Tilesets.Single(tileset => !tileset.IsSecondary);
        var targetTiles = target.Contract.Metatiles.ToDictionary(tile => tile.Id);
        var used = source.World.Cells.Where(cell => region.Contains(new(cell.X, cell.Y)))
            .Select(cell => cell.MetatileId).ToHashSet();
        bool SharedFile(string path) =>
            source.Contract.Sources.SingleOrDefault(file => file.Path == path) is { } file &&
            target.Contract.Sources.Contains(file);
        bool SharedTile(Metatile tile) => tile.Tiles.All(part => part.TileId < source.Contract.PrimaryTileOffset &&
            part.Palette < source.Contract.PrimaryPaletteCount) &&
            targetTiles.TryGetValue(tile.Id, out var peer) && peer.RawAttributes == tile.RawAttributes &&
            peer.Tiles.SequenceEqual(tile.Tiles);
        if (primary != destination ||
            !SharedFile(primary.TilesPath) || !SharedFile(primary.MetatilesPath) || !SharedFile(primary.AttributesPath) ||
            !source.Contract.PaletteBgr555.Take(source.Contract.PrimaryPaletteCount)
                .Select((bank, index) => bank.SequenceEqual(target.Contract.PaletteBgr555[index])).All(same => same) ||
            source.Contract.Metatiles.Where(tile => used.Contains(tile.Id)).Any(tile => !SharedTile(tile)))
            throw new InvalidDataException($"The prefab region from '{source.Id}' is incompatible with the '{target.Id}' primary artwork.");
    }

    public static IReadOnlyList<NativeTerrainBrush> TerrainBrushes(LegacyMapFile map, LegacyTilesetPalette? palette = null)
    {
        var recipes = Recipes.Value.Maps.SingleOrDefault(item => item.Map == map.Id)?.Brushes;
        if (recipes is not { Length: > 0 }) return [];
        palette ??= TilePalette(map);
        var tiles = palette.Tileset.Tiles.Select(tile => tile.Id).ToHashSet(StringComparer.Ordinal);
        return recipes.Where(recipe => recipe.Tiles.All(piece => tiles.Contains(MetatileId(piece.Metatile))))
            .Select(recipe =>
        {
            var rules = recipe.Tiles.Select(piece => new NativeTerrainTileRule(piece.Mask, MetatileId(piece.Metatile))).ToArray();
            return new NativeTerrainBrush(recipe.Id, recipe.Name, recipe.Category, palette.Tileset.Id, recipe.Kind,
                recipe.Navigation, rules, palette.Tileset.Provenance) { ConnectionGroup = recipe.ConnectionGroup };
        }).ToArray();
    }

    private static (ImportedMap Contract, ForgeImage Atlas) CompletePalette(LegacyMapFile map, ForgeImage integrated)
    {
        var recipe = Recipes.Value.Maps.SingleOrDefault(item => item.Map == map.Id);
        if (recipe is null) return (map.Contract, integrated);
        var original = map.Contract.Metatiles.ToDictionary(tile => tile.Id);
        var requested = recipe.Brushes.SelectMany(brush => brush.Tiles).Select(tile => tile.Metatile).Distinct().ToArray();
        if (requested.All(original.ContainsKey)) return (map.Contract, integrated);

        // The game atlas contains only used metatiles. Build additional palette entries from the local source bundle.
        string root = Path.GetFullPath(Path.Combine(map.HostDirectory, "..", "..", "content", "original"));
        if (!File.Exists(Path.Combine(root, "data", "maps", map.Name, "map.json")) ||
            map.Contract.Sources.Any(source => !File.Exists(Path.Combine(root, source.Path)))) return (map.Contract, integrated);
        var result = MapImporter.Import(new SourceBundle(root), map.Name, extraMetatiles: [.. original.Keys, .. requested],
            timedSourceAnimations: true);
        if (!result.Map.Cells.SequenceEqual(map.Contract.Cells) || result.Map.Metatiles.Where(tile => original.ContainsKey(tile.Id))
            .Any(tile => !tile.Tiles.SequenceEqual(original[tile.Id].Tiles) || tile.RawAttributes != original[tile.Id].RawAttributes))
            throw new InvalidDataException($"The local art bundle no longer matches the integrated map '{map.Id}'.");
        return (result.Map, new(result.AtlasWidth, result.AtlasHeight, result.AtlasRgba));
    }

    public static NativePrefab ExtractPrefab(LegacyMapFile map, string id, string name, string category,
        NativeRegion region, NativePoint anchor, LegacyTilesetPalette? palette = null)
    {
        if (!NativeContentValidation.IsId(id) || string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(category))
            throw new ArgumentException("Give the prefab a stable ID, name and category.");
        if (region.Width is < 1 or > 64 || region.Height is < 1 or > 64 ||
            region.X < 0 || region.Y < 0 || (long)region.X + region.Width > map.Width ||
            (long)region.Y + region.Height > map.Height ||
            !new NativeRegion(0, 0, region.Width, region.Height).Contains(anchor))
            throw new ArgumentOutOfRangeException(nameof(region), "Select an in-bounds footprint and local anchor.");
        palette ??= TilePalette(map);
        var tiles = palette.Tileset.Tiles.Select(tile => tile.Id).ToHashSet(StringComparer.Ordinal);
        var sourceGaps = map.Contract.SourceGaps.Select(gap => gap.AtlasIndex).ToHashSet();
        int size = region.Width * region.Height;
        var ground = new string?[size];
        var foreground = new string?[size];
        var navigation = new NativeTerrain?[size];
        var elevations = new byte?[size];
        var attachments = new List<NativePrefabAttachment>();
        var warps = map.World.Warps.Select(warp => new NativePoint(warp.X, warp.Y)).ToHashSet();
        for (int y = 0; y < region.Height; y++)
        for (int x = 0; x < region.Width; x++)
        {
            NativePoint source = new(region.X + x, region.Y + y);
            var cell = map.Cell(source.X, source.Y)!;
            if (map.ArtworkAt(source.X, source.Y).Any(part => sourceGaps.Contains(part.AtlasIndex)))
                throw new InvalidDataException($"The selected footprint contains a missing source graphic at ({source.X}, {source.Y}).");
            int index = y * region.Width + x;
            string tile = MetatileId(cell.MetatileId);
            if (!tiles.Contains(tile))
                throw new InvalidDataException($"Metatile '{tile}' is missing from the receiving palette.");
            if (tiles.Contains(tile + "-front"))
            {
                ground[index] = tile + "-base";
                foreground[index] = tile + "-front";
            }
            else ground[index] = tile;
            if (warps.Contains(source))
            {
                attachments.Add(new($"door-{attachments.Count + 1}", NativeAttachmentKind.Door, new(x, y), NativeFacing.Down));
                navigation[index] = NativeTerrain.Walk;
            }
            else navigation[index] = cell.Collision != 0 ? NativeTerrain.Blocked :
                SourceSurfRules002.IsSurfable(cell.Behavior) ? NativeTerrain.Water :
                cell.Behavior == 2 ? NativeTerrain.Grass :
                TerrainRules.SupportedWalkBehavior(cell.Behavior) ? NativeTerrain.Walk : NativeTerrain.Blocked;
            elevations[index] = cell.Elevation;
        }
        var layers = new List<NativeLayer> { new("ground", false, ground) };
        if (foreground.Any(tile => tile is not null)) layers.Add(new("canopy", true, foreground));
        return new(id, name, category, palette.Tileset.Id, region.Width, region.Height, anchor,
            layers.ToArray(), navigation, elevations, attachments.ToArray(),
            $"{palette.Tileset.Provenance} Source {map.Id} at ({region.X},{region.Y}) {region.Width}x{region.Height}.");
    }
}
