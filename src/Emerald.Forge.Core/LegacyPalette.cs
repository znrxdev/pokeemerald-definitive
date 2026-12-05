using System.Globalization;
using Emerald.Content;
using Emerald.MapImport;
using Emerald.World;

namespace Emerald.Forge.Core;

public sealed record LegacyTilesetPalette(NativeTileset Tileset, ForgeImage Image);

public static partial class LegacyWorkspace
{
    public static string? NativeTileIdAt(LegacyMapFile map, int x, int y) =>
        map.Cell(x, y) is { } cell ? MetatileId(cell.MetatileId) : null;

    /// <summary>Adapts integrated terrain and repeating source animations into 16-pixel Forge tiles.</summary>
    public static LegacyTilesetPalette TilePalette(LegacyMapFile map)
    {
        var (atlas, sourceBytes) = ReadAtlas(map);
        var (contract, artworkSource) = CompletePalette(map, atlas);
        atlas = artworkSource;
        var representativeCells = new Dictionary<int, (int X, int Y)>();
        foreach (var cell in map.World.Cells)
            representativeCells.TryAdd(cell.MetatileId, (cell.X, cell.Y));

        var partsByCell = new Dictionary<(int X, int Y), List<DrawCell>>();
        foreach (var cell in representativeCells.Values)
            partsByCell.Add(cell, []);
        foreach (var part in contract.DrawCells)
            if (partsByCell.TryGetValue((part.X / 2, part.Y / 2), out var parts))
                parts.Add(part);

        var indices = contract.Atlas.ToDictionary(part => (part.TileId, part.Palette), part => part.Index);
        var metatiles = contract.Metatiles.OrderBy(tile => tile.Id).ToArray();
        int count = metatiles.Length;
        if (count is < 1 or > 4096)
            throw new InvalidDataException("The integrated map must contain 1 to 4096 metatiles.");

        int columns = 16;
        var tiles = new List<NativeTile>();
        var artwork = new List<(DrawCell[] Parts, int[] Ticks)>();
        var animations = new LegacyPaletteAnimations(contract, atlas);
        int position = 0;
        foreach (var metatile in metatiles)
        {
            var parts = representativeCells.TryGetValue(metatile.Id, out var example)
                ? partsByCell[example].ToArray() : AdditionalMetatileParts(metatile, indices);
            string tileId = MetatileId(metatile.Id);
            AddTile(tileId, parts);
            var front = parts.Where(part => part.Background == 1).ToArray();
            if (front.Any(part => animations.Samples.Any(frame => HasVisiblePixels(frame, part))))
            {
                AddTile(tileId + "-base", parts.Where(part => part.Background != 1).ToArray());
                AddTile(tileId + "-front", front);
            }
        }
        if (tiles.Count > 4096) throw new InvalidDataException("The layered palette exceeds 4096 declared tiles.");
        void AddTile(string tileId, DrawCell[] parts)
        {
            var (ticks, period) = animations.For(parts);
            int frameCount = ticks.Length;
            if (position % columns + frameCount > columns) position += columns - position % columns;
            tiles.Add(new(tileId, position % columns * CellSize, position / columns * CellSize)
            {
                Animation = frameCount > 1 ? new(frameCount, period) : null
            });
            artwork.Add((parts.OrderByDescending(part => part.Background).ToArray(), ticks));
            position += frameCount;
        }
        int width = columns * CellSize, height = ((position + columns - 1) / columns) * CellSize;
        var image = new ForgeImage(width, height, new byte[width * height * 4]);
        for (int index = 0; index < tiles.Count; index++)
        {
            var tile = tiles[index];
            int frameCount = tile.Animation?.Frames ?? 1;
            for (int frame = 0; frame < frameCount; frame++)
            foreach (var part in artwork[index].Parts)
                DrawTile(image, animations[artwork[index].Ticks[frame]], part, (tile.X + frame * CellSize) / ArtworkTileSize + part.X % 2,
                    tile.Y / ArtworkTileSize + part.Y % 2);
        }

        string id = $"legacy-{map.Name.ToLowerInvariant()}";
        string identity = contract == map.Contract ? $"Imported/{map.AtlasName}/atlas.png" : "Integrated map and local source tilesets";
        string fingerprint = NativeContentFiles.Fingerprint(contract == map.Contract ? sourceBytes : atlas.Rgba);
        string provenance = $"{map.Id} · {identity} · SHA-256 {fingerprint}. Local development copy. See game asset provenance.";
        return new(new(id, $"{id}.png", provenance, tiles.ToArray()), image);
    }

    private static bool HasVisiblePixels(ForgeImage atlas, DrawCell part)
    {
        int x = part.AtlasIndex % AtlasColumns * ArtworkTileSize;
        int y = part.AtlasIndex / AtlasColumns * ArtworkTileSize;
        for (int row = 0; row < ArtworkTileSize; row++)
        for (int column = 0; column < ArtworkTileSize; column++)
            if (atlas.Rgba[((y + row) * atlas.Width + x + column) * 4 + 3] != 0) return true;
        return false;
    }

    /// <summary>Creates a detached map project with terrain art from the selected map.</summary>
    public static ForgeProjectFile InitializeProject(LegacyMapFile selected, string outputDirectory)
    {
        string directory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(outputDirectory));
        string relativeToGame = Path.GetRelativePath(selected.HostDirectory, directory);
        if (!Path.IsPathRooted(relativeToGame) && relativeToGame != ".." &&
            !relativeToGame.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            throw new InvalidDataException("Choose a project folder outside the integrated game content.");

        for (DirectoryInfo? ancestor = new(directory); ancestor is not null; ancestor = ancestor.Parent)
            NativeContentFiles.CheckRegularPath(ancestor.FullName);

        var palette = TilePalette(selected);
        var assetBytes = ForgePng.Write(palette.Image);
        var ordinaryGround = selected.World.Cells.Where(cell => cell.Collision == 0 && cell.Behavior == 0)
            .GroupBy(cell => cell.MetatileId).OrderByDescending(group => group.Count()).ThenBy(group => group.Key).FirstOrDefault();
        string tile = ordinaryGround is null ? palette.Tileset.Tiles[0].Id : MetatileId(ordinaryGround.Key);
        const int width = 16, height = 12;
        var ground = new NativeLayer("ground", false, Enumerable.Repeat<string?>(tile, width * height).ToArray());
        var map = new NativeMap("MAP_FORGE_WORKBENCH", "Workbench", width, height, palette.Tileset.Id, new(2, 2),
            new NativeTerrain[width * height], [ground]);
        var project = new NativeProject(NativeContentJson.SchemaVersion, palette.Tileset.Id, $"{selected.DisplayName} Workbench",
            [palette.Tileset], [map]);
        var prefabs = Prefabs(selected, palette);
        var brushes = TerrainBrushes(selected, palette);
        if (prefabs.Count > 0 || brushes.Count > 0) project = ForgeWorkspace.WithResources(project, prefabs, brushes);

        string path = Path.Combine(directory, "project.json");
        string image = Path.Combine(directory, palette.Tileset.Image);
        return NativeContentFiles.InExclusiveWrite(path, () =>
        {
            if (Directory.Exists(directory))
            {
                var entries = Directory.EnumerateFileSystemEntries(directory).Take(2).ToArray();
                bool interruptedCreation = entries is [var entry] && entry == image && File.Exists(image) &&
                    NativeContentFiles.Read(image, NativeContentValidation.MaxAssetBytes).AsSpan().SequenceEqual(assetBytes);
                if (entries.Length != 0 && !interruptedCreation)
                    throw new IOException("Choose a new or empty folder for this local development project.");
            }
            else
                Directory.CreateDirectory(directory);

            bool addedImage = !File.Exists(image);
            if (addedImage) NativeContentFiles.ReplaceFile(image, assetBytes, overwrite: false);
            try
            {
                return ForgeWorkspace.Save(path, project, expectedFingerprint: "");
            }
            catch
            {
                if (addedImage) File.Delete(image);
                throw;
            }
        });
    }

    private static DrawCell[] AdditionalMetatileParts(Metatile metatile, Dictionary<(int TileId, int Palette), int> indices)
    {
        // Extra imported metatiles have no map cell. Use the same BG assignment as the original import.
        int emptyBackground = metatile.LayerType switch { 0 => 3, 1 => 1, 2 => 2, _ => 0 };
        var filler = MapImporter.DecodeTile(metatile.LayerType == 0 ? (ushort)0x3014 : (ushort)0);
        var parts = new DrawCell[12];
        DrawCell Part(int slot, int background, TileReference tile)
        {
            if (!indices.TryGetValue((tile.TileId, tile.Palette), out int index))
                throw new InvalidDataException($"Atlas artwork is missing a part of metatile {metatile.Id}.");
            return new(slot % 2, slot % 4 / 2, background, tile.Raw, index, tile.FlipH, tile.FlipV);
        }

        for (int slot = 0; slot < 4; slot++) parts[slot] = Part(slot, emptyBackground, filler);
        for (int slot = 0; slot < 8; slot++)
            parts[slot + 4] = Part(slot, MapImporter.BackgroundFor(metatile.LayerType, slot), metatile.Tiles[slot]);
        return parts;
    }

    private static string MetatileId(int id) => "metatile-" + id.ToString("D4", CultureInfo.InvariantCulture);
}
