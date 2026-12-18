namespace Emerald.MapImport;

public static partial class MapImporter
{
    private sealed record Artwork(AtlasEntry[] Entries, DrawCell[] Draw, SourceGap[] Gaps, byte[] Pixels);
    private readonly record struct LayerTile(int X, int Y, int Background, TileReference Tile);

    private static IEnumerable<LayerTile> Layers(MapCell cell, Metatile metatile)
    {
        // All three backgrounds are written, even the one filled with tile 0 or 0x3014.
        int unused = metatile.LayerType switch { 0 => 3, 1 => 1, 2 => 2, _ => throw new InvalidDataException() };
        var filler = DecodeTile(metatile.LayerType == 0 ? (ushort)0x3014 : (ushort)0);
        for (int quadrant = 0; quadrant < 4; quadrant++)
        {
            int x = cell.X * 2 + quadrant % 2;
            int y = cell.Y * 2 + quadrant / 2;
            yield return new(x, y, unused, filler);
            yield return new(x, y, BackgroundFor(metatile.LayerType, quadrant), metatile.Tiles[quadrant]);
            yield return new(x, y, BackgroundFor(metatile.LayerType, quadrant + 4), metatile.Tiles[quadrant + 4]);
        }
    }

    // -num_tiles can trim the transparent end of the final PNG row. Keep the declared
    // upload count and only read that padding if every omitted pixel is actually zero.
    private static bool IsTransparentPadding(TilesetData data, int local)
    {
        var image = data.Image;
        int first = data.Info.TileCount;
        int columns = image.Width / 8;
        if (data.Info.Callback != "NULL" || local >= image.TileCount ||
            (first - 1) / columns != (image.TileCount - 1) / columns)
            return false;

        for (int tile = first; tile < image.TileCount; tile++)
        for (int y = 0; y < 8; y++)
        for (int x = 0; x < 8; x++)
            if (image.TilePixel(tile, x, y) != 0) return false;
        return true;
    }

    private static Artwork BuildAtlas(SourceBundle source, TilesetData primary, TilesetData secondary,
        MapCell[] cells, Metatile[] metatiles, HashSet<int> extras, AnimationTrack[] tracks,
        ushort[][] palettes, bool allowSourceGaps)
    {
        var byId = metatiles.ToDictionary(tile => tile.Id);
        var layers = cells.SelectMany(cell => Layers(cell, byId[cell.MetatileId])).ToArray();
        var staticFrames = tracks.Where(track => track.Program is null)
            .Select(track => (Track: track, Image: PngCodec.ReadIndexed(source.Bytes(track.Frames[0])))).ToArray();
        foreach (var (track, image) in staticFrames)
            if (image.TileCount < track.TileCount)
                throw new InvalidDataException("Animation frame is shorter than source DMA length.");

        var extraTiles = metatiles.Where(tile => extras.Contains(tile.Id)).SelectMany(tile => tile.Tiles);
        var atlas = layers.Select(layer => layer.Tile).Concat(extraTiles)
            .Select(tile => (tile.TileId, tile.Palette)).Distinct()
            .OrderBy(key => key.TileId).ThenBy(key => key.Palette)
            .Select((key, index) => key.TileId < PrimaryTiles
                ? new AtlasEntry(index, key.TileId, key.Palette, primary.Info.TilesPath, key.TileId)
                : new AtlasEntry(index, key.TileId, key.Palette, secondary.Info.TilesPath, key.TileId - PrimaryTiles))
            .ToArray();

        var pixels = new byte[AtlasPixels.ByteCount(atlas.Length)];
        var gaps = new List<SourceGap>();
        Span<byte> indices = stackalloc byte[64];
        foreach (var entry in atlas)
        {
            var data = entry.TileId < PrimaryTiles ? primary : secondary;
            var image = data.Image;
            int local = entry.LocalTile;
            bool animated = false;
            foreach (var (track, frame) in staticFrames)
            {
                int offset = entry.TileId - track.DestinationTile;
                if ((uint)offset >= track.TileCount)
                    continue;
                if (animated)
                    throw new InvalidDataException("Overlapping animation ranges need an explicit scheduling adapter.");
                animated = true;
                image = frame;
                local = offset;
            }

            bool missingPalette = (uint)entry.Palette >= palettes.Length;
            bool missingTile = !animated && (uint)local >= data.Info.TileCount && !IsTransparentPadding(data, local);
            if (missingPalette || missingTile)
            {
                string reason = $"SOURCE_REFERENCE_UNSUPPORTED: tile={entry.TileId}, palette={entry.Palette}; missingTile={missingTile}, missingPalette={missingPalette}.";
                if (!allowSourceGaps)
                    throw new InvalidDataException(reason);
                gaps.Add(new(entry.Index, entry.TileId, entry.Palette, reason));
                continue;
            }
            for (int i = 0; i < indices.Length; i++)
                indices[i] = image.TilePixel(local, i % 8, i / 8);
            AtlasPixels.WriteTile(pixels, entry.Index, palettes[entry.Palette], indices);
        }

        var lookup = atlas.ToDictionary(entry => (entry.TileId, entry.Palette), entry => entry.Index);
        var draw = layers.OrderBy(layer => layer.Background).ThenBy(layer => layer.Y).ThenBy(layer => layer.X)
            .Select(layer => new DrawCell(layer.X, layer.Y, layer.Background, layer.Tile.Raw,
                lookup[(layer.Tile.TileId, layer.Tile.Palette)], layer.Tile.FlipH, layer.Tile.FlipV)).ToArray();
        return new(atlas, draw, gaps.ToArray(), pixels);
    }
}
