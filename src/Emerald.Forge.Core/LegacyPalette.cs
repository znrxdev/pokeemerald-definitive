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

    /// <summary>Adapts integrated terrain art and the supported flower track into 16-pixel Forge tiles.</summary>
    public static LegacyTilesetPalette TilePalette(LegacyMapFile map)
    {
        var (atlas, sourceBytes) = ReadAtlas(map);
        var representativeCells = new Dictionary<int, (int X, int Y)>();
        foreach (var cell in map.World.Cells)
            representativeCells.TryAdd(cell.MetatileId, (cell.X, cell.Y));

        var partsByCell = new Dictionary<(int X, int Y), List<DrawCell>>();
        foreach (var cell in representativeCells.Values)
            partsByCell.Add(cell, []);
        foreach (var part in map.Contract.DrawCells)
            if (partsByCell.TryGetValue((part.X / 2, part.Y / 2), out var parts))
                parts.Add(part);

        var indices = map.Contract.Atlas.ToDictionary(part => (part.TileId, part.Palette), part => part.Index);
        var metatiles = map.Contract.Metatiles.OrderBy(tile => tile.Id).ToArray();
        int count = metatiles.Length;
        if (count is < 1 or > 4096)
            throw new InvalidDataException("The integrated map must contain 1 to 4096 metatiles.");

        int columns = Math.Min(16, count);
        var tiles = new NativeTile[count];
        var artwork = new DrawCell[count][];
        var flower = map.Contract.Animations.FirstOrDefault(track =>
            track.Name == "QueueAnimTiles_General_Flower" && track.PeriodTicks == 16 && track.Program is not null);
        var frames = flower is null || columns < 4 ? new[] { atlas } : FlowerFrames(map, atlas, flower.PeriodTicks);
        var animatedIndices = flower is null ? [] : map.Contract.Atlas
            .Where(part => part.TileId >= flower.DestinationTile && part.TileId < flower.DestinationTile + flower.TileCount)
            .Select(part => part.Index).ToHashSet();
        int position = 0;
        for (int index = 0; index < count; index++)
        {
            var metatile = metatiles[index];
            var parts = representativeCells.TryGetValue(metatile.Id, out var example)
                ? partsByCell[example].ToArray() : AdditionalMetatileParts(metatile, indices);
            artwork[index] = parts.OrderByDescending(part => part.Background).ToArray();
            int frameCount = frames.Length > 1 && parts.Any(part => animatedIndices.Contains(part.AtlasIndex)) ? frames.Length : 1;
            if (position % columns + frameCount > columns) position += columns - position % columns;
            tiles[index] = new(MetatileId(metatile.Id), position % columns * CellSize, position / columns * CellSize)
            {
                Animation = frameCount > 1 ? new(frameCount, flower!.PeriodTicks) : null
            };
            position += frameCount;
        }
        int width = columns * CellSize, height = ((position + columns - 1) / columns) * CellSize;
        var image = new ForgeImage(width, height, new byte[width * height * 4]);
        for (int index = 0; index < tiles.Length; index++)
        {
            var tile = tiles[index];
            int frameCount = tile.Animation?.Frames ?? 1;
            for (int frame = 0; frame < frameCount; frame++)
            foreach (var part in artwork[index])
                DrawTile(image, frames[frame], part, (tile.X + frame * CellSize) / ArtworkTileSize + part.X % 2,
                    tile.Y / ArtworkTileSize + part.Y % 2);
        }

        string id = $"legacy-{map.Name.ToLowerInvariant()}";
        string provenance = $"Integrated map {map.Id}, atlas Imported/{map.AtlasName}/atlas.png. " +
            $"SHA-256 {NativeContentFiles.Fingerprint(sourceBytes)}. Local development copy. See game asset provenance.";
        return new(new(id, $"{id}.png", provenance, tiles), image);
    }

    private static ForgeImage[] FlowerFrames(LegacyMapFile map, ForgeImage atlas, int period)
    {
        var timeline = new MapAnimationState(map.Contract, atlas.Width, atlas.Rgba);
        var frames = new ForgeImage[4];
        frames[0] = atlas;
        for (int frame = 1; frame < frames.Length; frame++)
        {
            for (int tick = 0; tick < period; tick++) timeline.Advance();
            frames[frame] = new(atlas.Width, atlas.Height, (byte[])timeline.AtlasRgba.Clone());
        }
        return frames;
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
