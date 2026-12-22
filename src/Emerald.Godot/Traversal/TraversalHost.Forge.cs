using Emerald.Application;
using Emerald.Content;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private ForgeLaunch? _forgeLaunch;
    private InstalledNativeCampaign? _installedNativeCampaign;
    private IReadOnlyList<NativePackage> _nativePackages = [];
    private Dictionary<string, IReadOnlyDictionary<string, MapPlacement>>? _forgeComponents;
    private readonly HashSet<Sprite2D> _forgeStillActors = [];
    private readonly List<ForgeVariantView> _forgeVariantViews = [];
    private sealed class ForgeVariantView(string map, NativePoint at, TileMapLayer layer,
        Vector2I baseTile, Vector2I[] alternateTiles)
    {
        public string Map { get; } = map;
        public NativePoint At { get; } = at;
        public TileMapLayer Layer { get; } = layer;
        public Vector2I BaseTile { get; } = baseTile;
        public Vector2I[] AlternateTiles { get; } = alternateTiles;
        public int? Active { get; set; }
    }

    private void RefreshForgeVariants()
    {
        foreach (var view in _forgeVariantViews)
        {
            var at = view.At;
            int active = _session.AuthoredCellVariantIndex(view.Map, at.X, at.Y);
            if (view.Active == active) continue;
            view.Active = active;
            var tile = active < 0 ? view.BaseTile : view.AlternateTiles[active];
            if (tile == new Vector2I(-1, -1))
                view.Layer.EraseCell(new(at.X, at.Y));
            else
                view.Layer.SetCell(new(at.X, at.Y), 0, tile);
        }
    }

    private static Func<string, string> NativeDialogueFormatter()
    {
        var font = new SourceBitmapFont();
        return text => string.Join('\f', text.Split('\f').SelectMany(page =>
            SourceBitmapFont.Wrap(page, 220, font.Measure).Chunk(2).Select(lines => string.Join('\n', lines))));
    }

    private void AddNativePlacements(IEnumerable<IReadOnlyDictionary<string, NativePoint>> components, Dictionary<string, MapPlacement> positions)
    {
        const int cell = NativeContentJson.CellSize;
        _forgeComponents = new(StringComparer.Ordinal);
        foreach (var component in components)
        {
            var group = component.ToDictionary(pair => pair.Key,
                pair => new MapPlacement(pair.Key, pair.Value.X * cell, pair.Value.Y * cell), StringComparer.Ordinal);
            foreach (var pair in group)
            {
                positions[pair.Key] = pair.Value;
                _forgeComponents.Add(pair.Key, group);
            }
        }
    }

    private void BuildForgeLayers(NativePackage package)
    {
        const int cell = NativeContentJson.CellSize;
        var changes = package.Project.Maps.Where(map => map.CampaignBase is not null)
            .ToDictionary(map => map.Id, ChangedCampaignArt, StringComparer.Ordinal);
        var visibleMaps = package.Project.Maps.Where(map =>
            !changes.TryGetValue(map.Id, out var edited) || edited.Count > 0).ToArray();
        if (_contentReview is not null)
            GD.Print($"FIELD_ART package={package.Project.Id} extraLayers={visibleMaps.Length}");
        if (visibleMaps.Length == 0)
            return;
        var used = visibleMaps.Select(map => map.Tileset).ToHashSet(StringComparer.Ordinal);
        var textures = new Dictionary<string, Texture2D>(StringComparer.Ordinal);
        var atlases = new Dictionary<string, (Texture2D Texture, TileSet Set, Dictionary<string, NativeTile> Tiles)>(StringComparer.Ordinal);
        foreach (var tileset in package.Project.Tilesets)
        {
            if (!used.Contains(tileset.Id))
                continue;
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

        foreach (var map in visibleMaps)
        {
            var art = atlases[map.Tileset];
            var position = _placements[map.Id];
            changes.TryGetValue(map.Id, out var changed);
            Node2D root;
            if (changed is null)
            {
                root = new Node2D { Name = map.Id, Position = new(position.X, position.Y), TextureFilter = TextureFilterEnum.Nearest };
                _viewport.AddChild(root);
                _nodes.Add(map.Id, root);
            }
            else
            {
                root = _nodes[map.Id];
                ClearImportedArtwork(root, changed, map.Width);
            }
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
                    if (changed is not null && !changed.Contains(tileIndex))
                        continue;
                    if (layer.Tiles[tileIndex] is not { } id) continue;
                    var tile = art.Tiles[id];
                    view.SetCell(new(tileIndex % map.Width, tileIndex / map.Width), 0, new(tile.X / cell, tile.Y / cell));
                }
                foreach (var variants in (map.CellVariants ?? []).GroupBy(variant => variant.At))
                {
                    Vector2I Coordinate(string? id) => id is null ? new(-1, -1) :
                        new(art.Tiles[id].X / cell, art.Tiles[id].Y / cell);
                    _forgeVariantViews.Add(new(map.Id, variants.Key, view, Coordinate(layer.Tiles[map.Index(variants.Key)]),
                        variants.Select(variant => Coordinate(variant.Tiles[index])).ToArray()));
                }
            }
            if (changed is not null)
                continue;
            foreach (var actor in _session.Catalogue.Find(map.Id)!.Objects)
            {
                var sprite = new Sprite2D
                {
                    Position = new(position.X + actor.X * cell + cell / 2, position.Y + actor.Y * cell + cell),
                    Offset = new(0, -cell / 2), TextureFilter = TextureFilterEnum.Nearest
                };
                if (actor.AuthoredStillTile is { } tileId)
                {
                    var tile = art.Tiles[tileId];
                    sprite.Texture = art.Texture;
                    sprite.RegionEnabled = true;
                    sprite.RegionRect = new(tile.X, tile.Y, cell, cell);
                    _forgeStillActors.Add(sprite);
                }
                _actorLayer.AddChild(sprite);
                _npcs.Add($"{map.Id}:{actor.LocalId}", sprite);
            }
        }
    }

    // La escena de origen mantiene la animación de puertas, agua y bordes. Solo se reemplazan
    // las casillas que cambiaron en Forge. El catálogo de actores ya se dibuja en BuildWorld.
    private HashSet<int> ChangedCampaignArt(NativeMap map)
    {
        var changed = new HashSet<int>();
        foreach (var cell in _maps[map.Id].Cells)
        {
            int index = cell.Y * map.Width + cell.X;
            string tile = $"metatile-{cell.MetatileId:D4}";
            bool split = map.Layers[0].Tiles[index] == tile + "-base";
            if (map.Layers[0].Foreground || !split && map.Layers[0].Tiles[index] != tile ||
                split && (map.Layers.Length < 2 || !map.Layers[1].Foreground || map.Layers[1].Tiles[index] != tile + "-front") ||
                map.Layers.Skip(split ? 2 : 1).Any(layer => layer.Tiles[index] is not null))
                changed.Add(index);
        }
        foreach (var variant in map.CellVariants ?? [])
            changed.Add(map.Index(variant.At));
        return changed;
    }

    private static void ClearImportedArtwork(Node2D root, HashSet<int> changed, int width)
    {
        foreach (var name in new[] { "BG1", "BG2", "BG3" })
        {
            var layer = root.GetNode<TileMapLayer>(name);
            foreach (int index in changed)
            {
                int x = 2 * (index % width);
                int y = 2 * (index / width);
                for (int quadrant = 0; quadrant < 4; quadrant++)
                    layer.EraseCell(new(x + quadrant % 2, y + quadrant / 2));
            }
        }
    }

    private void CheckForgeCampaignGraphics(NativeProject project)
    {
        // El rival heredado usa una variable que se enlaza al entrar en su escena. Una
        // partida de Forge puede empezar antes de que exista el valor de esa variable.
        var symbols = project.Maps.SelectMany(map => map.Actors
            .Select(actor => actor.CampaignGraphics).OfType<string>()
            .Where(symbol => map.CampaignBase is null || !symbol.StartsWith("OBJ_EVENT_GFX_VAR_", StringComparison.Ordinal)));
        foreach (var symbol in symbols.Distinct(StringComparer.Ordinal))
        {
            if (FindCampaignActor(symbol) is not { } definition || CampaignActorTexture(definition) is null)
                throw new InvalidDataException($"Campaign actor graphics '{symbol}' are unavailable for this Forge package.");
        }
    }
}
