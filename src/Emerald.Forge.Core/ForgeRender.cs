using Emerald.Content;

namespace Emerald.Forge.Core;

public sealed record ForgeRenderOptions(bool Grid = false, bool Collision = false, bool Elevation = false, bool Markers = false,
    IReadOnlySet<string>? HiddenLayers = null, Func<NativeActor, ForgeImage?>? ActorArtwork = null);

public static partial class ForgeWorkspace
{
    public static ForgeImage Palette(ForgeProjectFile source, string tilesetId)
    {
        var tileset = Tileset(source.Project, tilesetId);
        return ForgePng.Read(NativeContentFiles.ReadImage(DirectoryOf(source), tileset.Image));
    }

    public static ForgeImage CharacterFrame(ForgeProjectFile source, string id, NativeFacing facing)
    {
        var sprite = (source.Project.CharacterSprites ?? []).Single(candidate => candidate.Id == id);
        var sheet = ForgePng.Read(NativeContentFiles.ReadImage(DirectoryOf(source), sprite.Image));
        return Crop(sheet, 0, (int)facing * NativeCharacterSprite.FrameHeight,
            NativeCharacterSprite.FrameWidth, NativeCharacterSprite.FrameHeight);
    }

    public static ForgeImage Render(ForgeProjectFile source, string mapId, ForgeRenderOptions? options = null)
    {
        var map = MaterializeMap(source.Project, mapId);
        CheckDimensions(map.Width, map.Height);
        return Render(source, map, options);
    }

    public static ForgeImage RenderPrefab(ForgeProjectFile source, NativePrefab prefab)
    {
        var preview = new NativeMap("prefab-preview", prefab.Name, prefab.Width, prefab.Height, prefab.Tileset, prefab.Anchor,
            prefab.Navigation.Select(cell => cell ?? NativeTerrain.Walk).ToArray(), prefab.Layers);
        return Render(source, preview, options: null);
    }

    private static ForgeImage Render(ForgeProjectFile source, NativeMap map, ForgeRenderOptions? options)
    {
        var tileset = Tileset(source.Project, map.Tileset);
        var atlas = Palette(source, tileset.Id);
        var tiles = tileset.Tiles.ToDictionary(tile => tile.Id, StringComparer.Ordinal);
        int size = NativeContentJson.CellSize;
        int width = map.Width * size, height = map.Height * size;
        var canvas = new ForgeImage(width, height, new byte[width * height * 4]);
        int length = map.Width * map.Height;
        if (map.Layers is null || map.Layers.Any(x => x?.Tiles?.Length != length) ||
            map.Terrain?.Length != length || map.Elevations is { } elevations && elevations.Length != length)
            throw new InvalidDataException("This map's layer or navigation data has the wrong length.");

        void Place(string id, int x, int y)
        {
            if (!tiles.TryGetValue(id, out var tile))
                throw new InvalidDataException($"Tile '{id}' is missing from '{tileset.Id}'.");
            if (tile.X < 0 || tile.Y < 0 || tile.X > atlas.Width - size || tile.Y > atlas.Height - size)
                throw new InvalidDataException($"Tile '{id}' is outside its atlas.");
            for (int row = 0; row < size; row++)
            for (int column = 0; column < size; column++)
            {
                int i = ((tile.Y + row) * atlas.Width + tile.X + column) * 4;
                Blend(canvas, x + column, y + row, atlas.Rgba.AsSpan(i, 4));
            }
        }

        void DrawLayers(bool foreground)
        {
            foreach (var layer in map.Layers.Where(layer => layer.Foreground == foreground && options?.HiddenLayers?.Contains(layer.Id) != true))
                for (int index = 0; index < length; index++)
                    if (layer.Tiles[index] is { } id) Place(id, index % map.Width * size, index / map.Width * size);
        }

        DrawLayers(foreground: false);
        foreach (var actor in (map.Actors ?? []).Where(actor => actor is not null).OrderBy(actor => actor.At.Y))
        {
            if (actor is null || !map.Contains(actor.At)) continue;
            var artwork = actor.Sprite is { } character ? CharacterFrame(source, character, actor.Facing) :
                options?.ActorArtwork?.Invoke(actor);
            if (artwork is { } sprite)
            {
                int left = actor.At.X * size + (size - sprite.Width) / 2;
                int top = (actor.At.Y + 1) * size - sprite.Height;
                for (int y = Math.Max(0, -top); y < Math.Min(sprite.Height, height - top); y++)
                for (int x = Math.Max(0, -left); x < Math.Min(sprite.Width, width - left); x++)
                    Blend(canvas, left + x, top + y, sprite.Rgba.AsSpan((y * sprite.Width + x) * 4, 4));
            }
            else if (actor.Tile is { } tile) Place(tile, actor.At.X * size, actor.At.Y * size);
        }
        DrawLayers(foreground: true);
        if (options is null) return canvas;
        for (int row = 0; row < map.Height; row++)
        for (int column = 0; column < map.Width; column++)
        {
            int x = column * size, y = row * size, cell = row * map.Width + column;
            if (options.Elevation)
            {
                byte level = map.ElevationAt(cell);
                Fill(canvas, x, y, size, size, [(byte)(level * 17), 174, (byte)(255 - level * 17), 88]);
            }
            if (options.Collision && map.Terrain[cell] is NativeTerrain.Blocked or NativeTerrain.Water)
            {
                if (map.Terrain[cell] == NativeTerrain.Blocked)
                    Fill(canvas, x, y, size, size, [227, 55, 56, 106]);
                else Fill(canvas, x, y, size, size, [30, 104, 220, 106]);
            }
            if (options.Collision && map.Terrain[cell] == NativeTerrain.BridgeDeck)
                Fill(canvas, x, y, size, size, [47, 195, 153, 106]);
            if (options.Grid)
            {
                Fill(canvas, x, y, size, 1, [17, 25, 33, 128]);
                Fill(canvas, x, y, 1, size, [17, 25, 33, 128]);
            }
        }
        if (options.Markers)
        {
            foreach (var trigger in map.StepTriggers ?? [])
                if (trigger is not null) Frame(canvas, trigger.At, [114, 184, 255, 255]);
            Frame(canvas, map.Spawn, [147, 255, 157, 255]);
            foreach (var actor in map.Actors ?? [])
                if (actor is not null) Frame(canvas, actor.At, [255, 202, 106, 255]);
            foreach (var warp in map.Warps ?? [])
                if (warp is not null) Frame(canvas, warp.At, [218, 152, 255, 255]);
            foreach (var link in map.Connections ?? [])
            {
                if (link is null) continue;
                switch (link.Direction)
                {
                    case NativeFacing.Left: Fill(canvas, 0, 0, 2, height, [93, 225, 237, 192]); break;
                    case NativeFacing.Right: Fill(canvas, width - 2, 0, 2, height, [93, 225, 237, 192]); break;
                    case NativeFacing.Up: Fill(canvas, 0, 0, width, 2, [93, 225, 237, 192]); break;
                    case NativeFacing.Down: Fill(canvas, 0, height - 2, width, 2, [93, 225, 237, 192]); break;
                }
            }
        }
        return canvas;
    }

    public static ForgeImage Crop(ForgeImage image, int x, int y, int width, int height)
    {
        if (x < 0 || y < 0 || width < 1 || height < 1 || (long)x + width > image.Width || (long)y + height > image.Height)
            throw new ArgumentOutOfRangeException(nameof(width), "The crop must fit inside the rendered image.");
        var cropped = new byte[width * height * 4];
        for (int row = 0; row < height; row++)
            image.Rgba.AsSpan(((y + row) * image.Width + x) * 4, width * 4).CopyTo(cropped.AsSpan(row * width * 4));
        return new(width, height, cropped);
    }

    private static void Frame(ForgeImage canvas, NativePoint point, ReadOnlySpan<byte> color)
    {
        const int inset = 2;
        int size = NativeContentJson.CellSize;
        int x = point.X * size + inset, y = point.Y * size + inset, span = size - inset * 2;
        Fill(canvas, x, y, span, 1, color);
        Fill(canvas, x, y + span - 1, span, 1, color);
        Fill(canvas, x, y, 1, span, color);
        Fill(canvas, x + span - 1, y, 1, span, color);
    }

    private static void Fill(ForgeImage canvas, int x, int y, int width, int height, ReadOnlySpan<byte> color)
    {
        for (int row = Math.Max(0, y); row < Math.Min(canvas.Height, y + height); row++)
        for (int column = Math.Max(0, x); column < Math.Min(canvas.Width, x + width); column++)
            Blend(canvas, column, row, color);
    }

    private static void Blend(ForgeImage canvas, int x, int y, ReadOnlySpan<byte> source)
    {
        if (source[3] == 0) return;
        Span<byte> target = canvas.Rgba.AsSpan((y * canvas.Width + x) * 4, 4);
        if (source[3] == 255 || target[3] == 0)
        {
            source.CopyTo(target);
            return;
        }
        int over = source[3] * 255, under = target[3] * (255 - source[3]), sum = over + under;
        for (int channel = 0; channel < 3; channel++)
            target[channel] = (byte)((source[channel] * over + target[channel] * under + sum / 2) / sum);
        target[3] = (byte)((sum + 127) / 255);
    }
}
