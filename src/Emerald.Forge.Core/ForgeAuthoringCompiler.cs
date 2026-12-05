using Emerald.Content;

namespace Emerald.Forge.Core;

public static partial class ForgeWorkspace
{
    public static NativeMap MaterializeMap(NativeProject project, string mapId) => ResolveMap(project, Map(project, mapId));

    public static NativeProject Compile(NativeProject source)
    {
        ValidateResources(source);
        if (source.Maps is null) throw AuthoringError("missing-maps", "project", "The project needs a map list.");
        return source with { Authoring = null, Maps = source.Maps.Select(map => ResolveMap(source, map)).ToArray() };
    }

    private static void ValidateResources(NativeProject project)
    {
        if (project.Authoring is not { } catalog) return;
        if (catalog.SchemaVersion != 1 || catalog.Prefabs is null || catalog.TerrainBrushes is null)
            throw AuthoringError("authoring-schema", "project", "Use authoring catalog version 1 with prefab and brush arrays.");
        var resourceIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var prefab in catalog.Prefabs)
        {
            if (prefab is null) throw AuthoringError("invalid-prefab", "project", "The prefab list contains a missing definition.");
            CheckResource(prefab.Id, prefab.Name, prefab.Category, prefab.Tileset, prefab.Provenance);
            if (prefab.Width is < 1 or > 64 || prefab.Height is < 1 or > 64 ||
                !new NativeRegion(0, 0, prefab.Width, prefab.Height).Contains(prefab.Anchor))
                throw AuthoringError("prefab-size", prefab.Id, "Choose an in-bounds anchor and a footprint up to 64 × 64.");
            int cells = prefab.Width * prefab.Height;
            if (prefab.Navigation?.Length != cells || prefab.Elevations is { } elevations && elevations.Length != cells ||
                prefab.Layers is not { Length: >= 1 and <= 12 } || prefab.Attachments is null)
                throw AuthoringError("prefab-shape", prefab.Id, "Every prefab array must describe its full footprint.");
            var tileIds = TileIds(prefab.Tileset);
            var layerIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var layer in prefab.Layers)
                if (layer is null || !NativeContentValidation.IsId(layer.Id) || !layerIds.Add(layer.Id) ||
                    layer.Tiles?.Length != cells || layer.Tiles.Any(tile => tile is not null && !tileIds.Contains(tile)))
                    throw AuthoringError("prefab-layer", prefab.Id, "Prefab layers need unique IDs, matching sizes and known tiles.");
            if (prefab.Navigation.Any(terrain => terrain == NativeTerrain.Portal || terrain is { } value && !Enum.IsDefined(value)) ||
                prefab.Elevations?.Any(height => height > 15) == true)
                throw AuthoringError("prefab-navigation", prefab.Id, "Use valid terrain and height. Attach portals by name.");
            var attachmentIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var point in prefab.Attachments)
                if (point is null || !NativeContentValidation.IsId(point.Id) || !attachmentIds.Add(point.Id) ||
                    !new NativeRegion(0, 0, prefab.Width, prefab.Height).Contains(point.At) ||
                    !Enum.IsDefined(point.Kind) || !Enum.IsDefined(point.Facing))
                    throw AuthoringError("prefab-attachment", prefab.Id, "Choose a unique attachment in the prefab footprint.");
        }
        foreach (var brush in catalog.TerrainBrushes)
        {
            if (brush is null) throw AuthoringError("invalid-brush", "project", "The brush list contains a missing definition.");
            CheckResource(brush.Id, brush.Name, brush.Category, brush.Tileset, brush.Provenance);
            var tileIds = TileIds(brush.Tileset);
            var masks = new HashSet<int>();
            if (!Enum.IsDefined(brush.Kind) || brush.Navigation == NativeTerrain.Portal ||
                brush.Navigation is { } nav && !Enum.IsDefined(nav) ||
                brush.Tiles is not { Length: >= 1 and <= 256 } ||
                brush.Tiles.Any(rule => rule is null || rule.Mask is < 0 or > 255 || !masks.Add(rule.Mask) ||
                    rule.Tile is null || !tileIds.Contains(rule.Tile)) ||
                !masks.Contains(0) || brush.Kind == NativeBrushKind.Uniform && masks.Count != 1)
                throw AuthoringError("brush-pattern", brush.Id, "A brush needs a valid default tile and unique rules for its tileset.");
            if (brush.ConnectionGroup is { } group && (brush.Kind != NativeBrushKind.Edges || !NativeContentValidation.IsId(group)))
                throw AuthoringError("brush-connection-group", brush.Id, "Use a stable connection group ID on an edge brush.");
        }

        void CheckResource(string id, string name, string category, string tileset, string provenance)
        {
            if (!NativeContentValidation.IsId(id) || !resourceIds.Add(id) ||
                string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(category) || string.IsNullOrWhiteSpace(provenance))
                throw AuthoringError("resource-identity", "project", "Give each authoring resource a unique ID, name, category and provenance.");
            if (project.Tilesets?.Any(candidate => candidate?.Id == tileset) != true)
                throw AuthoringError("resource-tileset", id, $"Resource '{id}' requires tileset '{tileset}'.");
        }

        HashSet<string> TileIds(string id) => (Tileset(project, id).Tiles ?? []).OfType<NativeTile>()
            .Select(tile => tile.Id).ToHashSet(StringComparer.Ordinal);
    }

    private static NativeMap ResolveMap(NativeProject project, NativeMap map)
    {
        if (map?.Authoring is not { } authoring) return map!;
        CheckDimensions(map.Width, map.Height);
        int length = map.Width * map.Height;
        if (map.Layers is null || map.Layers.Any(layer => layer?.Tiles?.Length != length) || map.Terrain?.Length != length ||
            map.Elevations is { } saved && saved.Length != length ||
            authoring.Terrain is null || authoring.Prefabs is null || authoring.Overrides is null)
            throw AuthoringError("map-authoring-shape", map.Id, "Map authoring arrays do not match the map dimensions.");
        var layers = map.Layers.Select(layer => layer with { Tiles = (string?[])layer.Tiles.Clone() }).ToList();
        var terrain = (NativeTerrain[])map.Terrain.Clone();
        var elevations = map.Elevations is null ? null : (byte[])map.Elevations.Clone();
        var portals = (map.Warps ?? []).OfType<NativeWarp>().Select(warp => warp.At).ToHashSet();
        var ownedTerrain = new HashSet<NativePoint>();
        var water = new HashSet<NativePoint>();
        foreach (var area in authoring.Terrain)
        {
            var brush = area?.Brush is { } id ? project.TerrainBrushes.FirstOrDefault(item => item?.Id == id) : null;
            if (brush is null || brush.Tileset != map.Tileset || area?.Cells is null)
                throw AuthoringError("incompatible-brush", map.Id, $"Terrain brush '{area?.Brush}' does not match '{map.Tileset}'.");
            var members = area.Cells.ToHashSet();
            if (members.Count != area.Cells.Length)
                throw AuthoringError("duplicate-terrain-cell", map.Id, $"Brush '{brush.Id}' contains a repeated cell.");
            IncludeConnectedBrushCells(project, map, brush, members);
            var tiles = brush.Tiles.ToDictionary(rule => rule.Mask, rule => rule.Tile);
            var layer = Layer("ground", false);
            foreach (var cell in area.Cells)
            {
                if (!map.Contains(cell) || !ownedTerrain.Add(cell))
                    throw AuthoringError("terrain-overlap", map.Id, $"Brush '{brush.Id}' overlaps terrain or exceeds the map at ({cell.X}, {cell.Y}).");
                int mask = brush.Kind == NativeBrushKind.Uniform ? 0 : MissingNeighbors(members, cell);
                if (!tiles.TryGetValue(mask, out var tile))
                    throw AuthoringError("unsupported-terrain-shape", $"{map.Id}/{cell.X},{cell.Y}",
                        $"'{brush.Name}' has no transition for neighbor mask {mask}. Adjust the shape or add a reviewed tile rule.");
                layer.Tiles[map.Index(cell)] = tile;
                if (brush.Navigation is { } navigation && !portals.Contains(cell)) terrain[map.Index(cell)] = navigation;
                if (brush.Navigation == NativeTerrain.Water) water.Add(cell);
            }
        }
        var instanceIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var occupied = new List<(NativeRegion Area, string Id)>();
        foreach (var instance in authoring.Prefabs)
        {
            if (instance is null || !NativeContentValidation.IsId(instance.Id) || !instanceIds.Add(instance.Id))
                throw AuthoringError("prefab-instance", map.Id, "Prefab instances need unique IDs.");
            var prefab = project.Prefabs.FirstOrDefault(item => item?.Id == instance.Prefab);
            if (prefab is null || prefab.Tileset != map.Tileset)
                throw AuthoringError("incompatible-prefab", map.Id, $"Prefab '{instance.Prefab}' does not match '{map.Tileset}'.");
            if (!map.Contains(instance.At))
                throw AuthoringError("prefab-bounds", map.Id, $"Prefab '{instance.Id}' extends outside the map.");
            var footprint = Footprint(prefab, instance.At);
            if (footprint.X < 0 || footprint.Y < 0 || footprint.X + footprint.Width > map.Width ||
                footprint.Y + footprint.Height > map.Height)
                throw AuthoringError("prefab-bounds", map.Id, $"Prefab '{instance.Id}' extends outside the map.");
            if (occupied.Any(item => item.Area.Intersects(footprint)))
                throw AuthoringError("prefab-overlap", map.Id, $"Prefab '{instance.Id}' overlaps an existing prefab.");
            if (water.Any(footprint.Contains))
                throw AuthoringError("prefab-over-water", map.Id, $"Prefab '{instance.Id}' overlaps a water brush.");
            occupied.Add((footprint, instance.Id));
            var destinationLayers = prefab.Layers.Select(layer => Layer(layer.Id, layer.Foreground)).ToArray();
            var doors = prefab.Attachments.Where(point => point.Kind == NativeAttachmentKind.Door)
                .Select(point => point.At).ToHashSet();
            for (int y = 0; y < prefab.Height; y++)
            for (int x = 0; x < prefab.Width; x++)
            {
                int index = y * prefab.Width + x;
                NativePoint point = new(footprint.X + x, footprint.Y + y);
                int destination = map.Index(point);
                if (portals.Contains(point) && !doors.Contains(new(x, y)))
                    throw AuthoringError("prefab-over-portal", map.Id, $"Prefab '{instance.Id}' covers a warp away from a door attachment.");
                for (int layer = 0; layer < destinationLayers.Length; layer++)
                    if (prefab.Layers[layer].Tiles[index] is { } tile) destinationLayers[layer].Tiles[destination] = tile;
                if (prefab.Navigation[index] is { } nav && !portals.Contains(point)) terrain[destination] = nav;
                if (prefab.Elevations?[index] is { } height) SetElevation(destination, height);
            }
        }
        var overrides = new HashSet<(NativePoint, string?)>();
        foreach (var cell in authoring.Overrides)
        {
            if (cell is null || !map.Contains(cell.At) || !overrides.Add((cell.At, cell.Layer)) ||
                cell is { Layer: null, Terrain: null, Elevation: null } ||
                cell.Layer is null && cell.Tile is not null || cell.Elevation > 15)
                throw AuthoringError("cell-override", map.Id, "A manual override needs a unique cell and an editable property.");
            int index = map.Index(cell.At);
            if (cell.Layer is { } layer)
            {
                var target = layers.FirstOrDefault(item => item.Id == layer) ??
                    throw AuthoringError("override-layer", map.Id, $"Layer '{layer}' does not exist on the composed map.");
                target.Tiles[index] = cell.Tile;
            }
            if (cell.Terrain is { } nav) terrain[index] = nav;
            if (cell.Elevation is { } height) SetElevation(index, height);
        }
        return map with { Authoring = null, Layers = layers.ToArray(), Terrain = terrain, Elevations = elevations };

        NativeLayer Layer(string id, bool foreground)
        {
            var existing = layers.FirstOrDefault(layer => layer.Id == id);
            if (existing is not null)
            {
                if (existing.Foreground != foreground)
                    throw AuthoringError("layer-depth", map.Id, $"Layer '{id}' has a conflicting depth role.");
                return existing;
            }
            var created = new NativeLayer(id, foreground, new string?[length]);
            layers.Add(created);
            return created;
        }

        void SetElevation(int index, byte value)
        {
            elevations ??= Enumerable.Repeat((byte)3, length).ToArray();
            elevations[index] = value;
        }
    }

    private static void IncludeConnectedBrushCells(NativeProject project, NativeMap map, NativeTerrainBrush brush,
        HashSet<NativePoint> members)
    {
        if (brush.ConnectionGroup is not { } group || map.Connections is not { Length: > 0 }) return;
        foreach (var connection in map.Connections)
        {
            if (connection is null) continue;
            var peer = project.Maps.FirstOrDefault(candidate => candidate?.Id == connection.Map);
            if (peer?.Authoring?.Terrain is not { Length: > 0 } areas) continue;
            foreach (var area in areas)
            {
                if (area?.Cells is not { } cells ||
                    !project.TerrainBrushes.Any(item => item.Id == area.Brush && item.ConnectionGroup == group)) continue;
                foreach (var point in cells)
                {
                    if (!peer.Contains(point)) continue;
                    bool horizontal = connection.Direction is NativeFacing.Left or NativeFacing.Right;
                    long along = (horizontal ? point.Y : point.X) + (long)connection.Offset;
                    if (along < 0 || along >= (horizontal ? map.Height : map.Width)) continue;
                    int local = (int)along;
                    switch (connection.Direction)
                    {
                        case NativeFacing.Right when point.X == 0: members.Add(new(map.Width, local)); break;
                        case NativeFacing.Left when point.X == peer.Width - 1: members.Add(new(-1, local)); break;
                        case NativeFacing.Down when point.Y == 0: members.Add(new(local, map.Height)); break;
                        case NativeFacing.Up when point.Y == peer.Height - 1: members.Add(new(local, -1)); break;
                    }
                }
            }
        }
    }

    private static int MissingNeighbors(HashSet<NativePoint> points, NativePoint cell)
    {
        bool Has(int x, int y) => points.Contains(new(cell.X + x, cell.Y + y));
        bool north = Has(0, -1), east = Has(1, 0), south = Has(0, 1), west = Has(-1, 0);
        return (north ? 0 : 1) | (east ? 0 : 2) | (south ? 0 : 4) | (west ? 0 : 8) |
            (north && west && !Has(-1, -1) ? 16 : 0) | (north && east && !Has(1, -1) ? 32 : 0) |
            (south && east && !Has(1, 1) ? 64 : 0) | (south && west && !Has(-1, 1) ? 128 : 0);
    }

    private static NativeContentException AuthoringError(string code, string location, string message) =>
        new([new(code, location, message)]);
}
