using Emerald.Content;
using Emerald.MapImport;

namespace Emerald.Forge.Core;

public static partial class LegacyWorkspace
{
    private const int ArtworkTileSize = 8;
    private const int CellSize = 16;
    private const int AtlasColumns = 32;

    public static ForgeImage Render(LegacyMapFile map, ForgeRenderOptions? options = null,
        IReadOnlySet<int>? hiddenBackgrounds = null)
    {
        options ??= new();
        var (atlas, _) = ReadAtlas(map);

        int width = checked(map.Width * CellSize);
        int height = checked(map.Height * CellSize);
        var image = new ForgeImage(width, height, new byte[checked(width * height * 4)]);
        foreach (int background in new[] { 3, 2, 1 })
            if (hiddenBackgrounds?.Contains(background) != true)
                foreach (var tile in map.Contract.DrawCells.Where(tile => tile.Background == background))
                    DrawTile(image, atlas, tile, tile.X, tile.Y);

        if (options.Grid || options.Collision || options.Elevation || options.Markers)
            DrawOverlay(image, map, options);
        return image;
    }

    private static (ForgeImage Image, byte[] Bytes) ReadAtlas(LegacyMapFile map)
    {
        string path = Path.Combine(map.HostDirectory, "Imported", map.AtlasName, "atlas.png");
        byte[] bytes = NativeContentFiles.Read(path, NativeContentValidation.MaxAssetBytes);
        var atlas = ForgePng.Read(bytes);
        if (atlas.Width != AtlasColumns * ArtworkTileSize || atlas.Height % ArtworkTileSize != 0)
            throw new InvalidDataException($"Integrated atlas '{map.AtlasName}' has incompatible tile dimensions.");
        return (atlas, bytes);
    }

    private static void DrawTile(ForgeImage image, ForgeImage atlas, DrawCell tile, int tileX, int tileY)
    {
        int rows = atlas.Height / ArtworkTileSize;
        if ((uint)tile.AtlasIndex >= rows * AtlasColumns || (uint)tileX >= image.Width / ArtworkTileSize ||
            (uint)tileY >= image.Height / ArtworkTileSize)
            throw new InvalidDataException("Integrated artwork references a tile outside its atlas or map.");

        int atlasX = tile.AtlasIndex % AtlasColumns * ArtworkTileSize;
        int atlasY = tile.AtlasIndex / AtlasColumns * ArtworkTileSize;
        int outputX = tileX * ArtworkTileSize;
        int outputY = tileY * ArtworkTileSize;

        for (int y = 0; y < ArtworkTileSize; y++)
        {
            int sourceY = atlasY + (tile.FlipV ? ArtworkTileSize - y - 1 : y);
            for (int x = 0; x < ArtworkTileSize; x++)
            {
                int sourceX = atlasX + (tile.FlipH ? ArtworkTileSize - x - 1 : x);
                int source = (sourceY * atlas.Width + sourceX) * 4;
                byte alpha = atlas.Rgba[source + 3];
                if (alpha > 0)
                    Blend(image, outputX + x, outputY + y, atlas.Rgba[source], atlas.Rgba[source + 1], atlas.Rgba[source + 2], alpha);
            }
        }
    }

    private static void DrawOverlay(ForgeImage image, LegacyMapFile map, ForgeRenderOptions options)
    {
        foreach (var cell in map.World.Cells)
        {
            int x = cell.X * CellSize;
            int y = cell.Y * CellSize;
            if (options.Collision && cell.Collision != 0)
                Fill(image, x, y, CellSize, CellSize, 224, 52, 66, 120);

            if (options.Elevation)
            {
                // A colored stripe keeps the map and collision tint legible at the same time.
                byte value = (byte)(85 + 10 * cell.Elevation);
                Fill(image, x + 1, y + CellSize - 3, CellSize - 1, 2, value, 210, (byte)(255 - value), 215);
            }

            if (options.Grid)
            {
                Fill(image, x, y, CellSize, 1, 21, 34, 42, 130);
                Fill(image, x, y + 1, 1, CellSize - 1, 21, 34, 42, 130);
            }
        }

        if (!options.Markers)
            return;

        foreach (var marker in map.Markers)
        {
            if (map.Cell(marker.X, marker.Y) is null)
                continue;

            int x = marker.X * CellSize + 4;
            int y = marker.Y * CellSize + 4;
            var (red, green, blue) = marker.Kind switch
            {
                "Actor" => (154, 240, 161),
                "Warp" => (122, 195, 250),
                "Trigger" => (252, 194, 124),
                _ => (225, 174, 248)
            };
            Fill(image, x, y, 8, 8, 18, 28, 40, 245);
            Fill(image, x + 2, y + 2, 4, 4, (byte)red, (byte)green, (byte)blue, 255);
        }
    }

    private static void Fill(ForgeImage image, int x, int y, int width, int height, byte red, byte green, byte blue, byte alpha)
    {
        for (int row = y; row < y + height; row++)
            for (int column = x; column < x + width; column++)
                Blend(image, column, row, red, green, blue, alpha);
    }

    private static void Blend(ForgeImage image, int x, int y, byte red, byte green, byte blue, byte alpha)
    {
        int index = (y * image.Width + x) * 4;
        var pixels = image.Rgba;
        int retainedAlpha = (pixels[index + 3] * (255 - alpha) + 127) / 255;
        int resultAlpha = alpha + retainedAlpha;
        pixels[index] = (byte)((red * alpha + pixels[index] * retainedAlpha) / resultAlpha);
        pixels[index + 1] = (byte)((green * alpha + pixels[index + 1] * retainedAlpha) / resultAlpha);
        pixels[index + 2] = (byte)((blue * alpha + pixels[index + 2] * retainedAlpha) / resultAlpha);
        pixels[index + 3] = (byte)resultAlpha;
    }
}
