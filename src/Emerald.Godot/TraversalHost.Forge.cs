using Emerald.Application;
using Emerald.Content;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private ForgeLaunch? _forgeLaunch;
    private Dictionary<string, IReadOnlyDictionary<string, MapPlacement>>? _forgeComponents;
    private readonly HashSet<Sprite2D> _forgeStillActors = [];

    private static NativeTraversalContent MergeForgeContent(ForgeLaunch forge, WorldMapCatalogue maps, EventContentCatalog events)
    {
        var font = new SourceBitmapFont066();
        string FormatDialogue(string text) => string.Join('\f', text.Split('\f').SelectMany(page =>
            FrontendCanvas001.Wrap(page, 220, font.Measure).Chunk(2).Select(lines => string.Join('\n', lines))));
        return NativeWorldAdapter.Adapt(forge.Package.Project, forge.Package.Fingerprint, maps.Maps, events, FormatDialogue);
    }

    private void AddForgePlacements(NativeProject project, Dictionary<string, MapPlacement> positions)
    {
        const int cell = NativeContentJson.CellSize;
        _forgeComponents = new(StringComparer.Ordinal);
        foreach (var component in NativeLayout.Place(project))
        {
            var group = component.ToDictionary(pair => pair.Key,
                pair => new MapPlacement(pair.Key, pair.Value.X * cell, pair.Value.Y * cell), StringComparer.Ordinal);
            foreach (var pair in group)
            {
                positions.Add(pair.Key, pair.Value);
                _forgeComponents.Add(pair.Key, group);
            }
        }
    }

    private void BuildForgeLayers(NativePackage package)
    {
        const int cell = NativeContentJson.CellSize;
        var textures = new Dictionary<string, Texture2D>(StringComparer.Ordinal);
        var atlases = new Dictionary<string, (Texture2D Texture, TileSet Set, Dictionary<string, NativeTile> Tiles)>(StringComparer.Ordinal);
        foreach (var tileset in package.Project.Tilesets)
        {
            if (!textures.TryGetValue(tileset.Image, out var texture))
            {
                using var image = new Image();
                if (image.LoadPngFromBuffer(package.ReadAsset(tileset.Image)) != Error.Ok)
                    throw new InvalidDataException($"Godot could not decode Forge image '{tileset.Image}'.");
                textures.Add(tileset.Image, texture = ImageTexture.CreateFromImage(image));
            }
            var source = new TileSetAtlasSource { Texture = texture, TextureRegionSize = new(cell, cell) };
            var set = new TileSet { TileSize = new(cell, cell) };
            set.AddSource(source, 0);
            foreach (var tile in tileset.Tiles.DistinctBy(tile => (tile.X, tile.Y)))
            {
                var coordinate = new Vector2I(tile.X / cell, tile.Y / cell);
                source.CreateTile(coordinate);
                if (tile.Animation is { } animation)
                {
                    source.SetTileAnimationColumns(coordinate, animation.Frames);
                    source.SetTileAnimationFramesCount(coordinate, animation.Frames);
                    source.SetTileAnimationSpeed(coordinate, 60f / animation.TicksPerFrame);
                }
            }
            atlases.Add(tileset.Id, (texture, set, tileset.Tiles.ToDictionary(tile => tile.Id, StringComparer.Ordinal)));
        }

        foreach (var map in package.Project.Maps)
        {
            var art = atlases[map.Tileset];
            var position = _placements[map.Id];
            var root = new Node2D { Name = map.Id, Position = new(position.X, position.Y), TextureFilter = TextureFilterEnum.Nearest };
            _viewport.AddChild(root);
            _nodes.Add(map.Id, root);
            for (int index = 0; index < map.Layers.Length; index++)
            {
                var layer = map.Layers[index];
                var view = new TileMapLayer
                {
                    Name = layer.Id, TileSet = art.Set, ZIndex = layer.Foreground ? 20 + index : index,
                    CollisionEnabled = false, NavigationEnabled = false, OcclusionEnabled = false
                };
                root.AddChild(view);
                for (int tileIndex = 0; tileIndex < layer.Tiles.Length; tileIndex++)
                {
                    if (layer.Tiles[tileIndex] is not { } id) continue;
                    var tile = art.Tiles[id];
                    view.SetCell(new(tileIndex % map.Width, tileIndex / map.Width), 0, new(tile.X / cell, tile.Y / cell));
                }
            }
            foreach (var actor in map.Actors)
            {
                var sprite = new Sprite2D
                {
                    Position = new(position.X + actor.At.X * cell + cell / 2, position.Y + actor.At.Y * cell + cell),
                    Offset = new(0, -cell / 2), TextureFilter = TextureFilterEnum.Nearest
                };
                if (actor.CampaignGraphics is null && actor.Tile is { } tileId)
                {
                    var tile = art.Tiles[tileId];
                    sprite.Texture = art.Texture;
                    sprite.RegionEnabled = true;
                    sprite.RegionRect = new(tile.X, tile.Y, cell, cell);
                    _forgeStillActors.Add(sprite);
                }
                _actorLayer.AddChild(sprite);
                _npcs.Add($"{map.Id}:{actor.Id}", sprite);
            }
        }
    }

    private void CheckForgeCampaignGraphics(NativeProject project)
    {
        foreach (var symbol in project.Maps.SelectMany(map => map.Actors)
            .Select(actor => actor.CampaignGraphics).OfType<string>().Distinct(StringComparer.Ordinal))
        {
            if (FindCampaignActor(symbol) is not { } definition || !ResourceLoader.Exists(definition.Texture))
                throw new InvalidDataException($"Campaign actor graphics '{symbol}' are unavailable for this Forge package.");
        }
    }
}
