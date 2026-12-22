using Emerald.Content;

namespace Emerald.World;

public sealed record NativeCampaignWorld(WorldMapCatalogue Maps, EventContentCatalog Events,
    IReadOnlyList<IReadOnlyDictionary<string, NativePoint>> ConnectedComponents)
{
    public static NativeCampaignWorld Mount(WorldMapCatalogue legacy, EventContentCatalog events,
        InstalledNativeCampaign installation, Func<string, string>? formatDialogue = null)
    {
        var catalogue = legacy;
        var ids = legacy.Maps.Select(map => map.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var inheritedLinks = legacy.Maps.SelectMany(map => map.Connections.Select(link => link.DestinationMap)
            .Concat(map.Warps.Select(warp => warp.DestinationMap))).ToHashSet(StringComparer.Ordinal);
        foreach (var package in installation.Packages)
        {
            var reference = installation.Manifest.Packages.Single(entry => entry.Id == package.Project.Id);
            if (reference.AdaptMaps is null ||
                !reference.AdaptMaps.Order(StringComparer.Ordinal).SequenceEqual(
                    package.Project.Maps.Where(map => map.CampaignBase is not null)
                        .Select(map => map.Id).Order(StringComparer.Ordinal)))
                throw new InvalidDataException($"Campaign adaptations for '{package.Project.Id}' must match the deployment.");
            foreach (var map in package.Project.Maps)
            {
                if (map.CampaignBase is not null)
                {
                    if (legacy.Find(map.Id) is null || catalogue.Find(map.Id)?.AdaptedByPackage is not null)
                        throw new InvalidDataException($"Invalid or repeated campaign adaptation '{map.Id}'.");
                    continue;
                }
                if (!ids.Add(map.Id))
                    throw new InvalidDataException($"A native campaign package would replace map '{map.Id}'.");
                if (inheritedLinks.Contains(map.Id) && !IsDeclaredAdaptedWarpTarget(legacy, package.Project, map))
                    throw new InvalidDataException($"Native map '{map.Id}' would activate an unresolved legacy connection or warp.");
            }
            var content = NativeWorldAdapter.Adapt(package.Project, package.Fingerprint, catalogue.Maps, events, formatDialogue,
                scopeProgressToPackage: true);
            catalogue = content.Maps;
            events = content.Events;
        }
        var maps = catalogue.Maps.ToDictionary(map => map.Id, StringComparer.Ordinal);
        foreach (var link in installation.Manifest.ReplacedConnections)
        {
            ValidateConnection(link);
            var (origin, to) = Resolve(link.From, link.To, requireNative: false);
            Facing direction = Direction(link.Direction), opposite = TerrainRules.Opposite(direction);
            var forward = new WorldConnection(to.Id, direction, link.Offset);
            var backward = new WorldConnection(origin.Id, opposite, -link.Offset);
            if (!HasExactEdge(origin, forward) || !HasExactEdge(to, backward))
                throw new InvalidDataException($"Campaign replacement from '{origin.Id}' to '{to.Id}' must match both existing edges.");
            maps[origin.Id] = origin with { Connections = origin.Connections.Where(edge => edge != forward).ToArray() };
            maps[to.Id] = to with { Connections = to.Connections.Where(edge => edge != backward).ToArray() };
        }
        foreach (var link in installation.Manifest.Connections)
        {
            ValidateConnection(link);
            var (origin, to) = Resolve(link.From, link.To);
            Facing direction = Direction(link.Direction), opposite = TerrainRules.Opposite(direction);
            if (origin.Connections.Any(edge => edge.Direction == direction || edge.DestinationMap == to.Id) ||
                to.Connections.Any(edge => edge.Direction == opposite || edge.DestinationMap == origin.Id))
                throw new InvalidDataException($"Campaign connection from '{origin.Id}' to '{to.Id}' would replace or duplicate an existing edge.");
            if (!CanCross(origin, to, direction, link.Offset))
                throw new InvalidDataException($"Campaign connection from '{origin.Id}' to '{to.Id}' has no mutually walkable edge.");
            maps[origin.Id] = origin with { Connections = [..origin.Connections, new(to.Id, direction, link.Offset) { SeparateView = link.SeparateView }] };
            maps[to.Id] = to with { Connections = [..to.Connections, new(origin.Id, opposite, -link.Offset) { SeparateView = link.SeparateView }] };
        }
        foreach (var link in installation.Manifest.Warps)
        {
            if (link?.From is null || link.To is null) throw new InvalidDataException("Invalid native campaign warp.");
            var (from, to) = Resolve(link.From.Map, link.To.Map);
            var entrance = PortalCell(from, link.From.At);
            var exit = PortalCell(to, link.To.At);
            WorldWarpCondition? condition = null;
            if (link.Condition is { } requirement)
            {
                if (!NativeContentValidation.IsId(requirement.Variable) ||
                    !installation.Packages.Any(package => package.Project.Id == requirement.Package))
                    throw new InvalidDataException("A campaign warp condition must name an installed package and a valid variable.");
                condition = new(NativeWorldAdapter.VariableKey($"{requirement.Package}:{requirement.Variable}"), requirement.Value);
            }
            maps[from.Id] = AddPortal(from, entrance, to.Id, to.Warps.Count, condition);
            maps[to.Id] = AddPortal(to, exit, from.Id, from.Warps.Count, condition);
        }
        foreach (var room in installation.Manifest.Interiors)
        {
            if (room is null) throw new InvalidDataException("Missing interior replacement.");
            var (original, replacement) = Resolve(room.From, room.To);
            RelocateInterior(maps, original, replacement, room);
        }
        var components = NativeLayout.Place(NativeConnectedLayouts(maps));
        return new(new(maps.Values), events, components);

        (WorldMap From, WorldMap To) Resolve(string source, string destination, bool requireNative = true)
        {
            if (source is null || destination is null || source == destination ||
                !maps.TryGetValue(source, out var from) || !maps.TryGetValue(destination, out var to))
                throw new InvalidDataException($"A campaign link must join two distinct registered maps: '{source}', '{destination}'.");
            if (requireNative && from.AuthoredPackageId is null && to.AuthoredPackageId is null)
                throw new InvalidDataException($"A new campaign link must join at least one native map: '{source}', '{destination}'.");
            return (from, to);
        }
    }

    private static bool IsDeclaredAdaptedWarpTarget(WorldMapCatalogue legacy, NativeProject project, NativeMap target)
    {
        var incoming = legacy.Maps.Where(map => map.Warps.Any(warp => warp.DestinationMap == target.Id)).ToArray();
        if (incoming.Length == 0 || legacy.Maps.Any(map => map.Connections.Any(edge => edge.DestinationMap == target.Id)))
            return false;

        // El índice de llegada histórico solo es válido si la adaptación conserva el portal
        // y el mapa nativo declara el enlace de retorno en el mismo índice.
        return incoming.All(source =>
            project.Maps.SingleOrDefault(map => map.Id == source.Id && map.CampaignBase == source.Name) is { } adapted &&
            source.Warps.Select((warp, index) => (warp, index))
                .Where(entry => entry.warp.DestinationMap == target.Id)
                .All(entry => adapted.Warps.Any(warp => warp.Id == $"warp-{entry.index}" &&
                    warp.Map == target.Id && entry.warp.DestinationWarpId >= 0 &&
                    entry.warp.DestinationWarpId < target.Warps.Length &&
                    target.Warps[entry.warp.DestinationWarpId].Id == warp.Destination &&
                    target.Warps[entry.warp.DestinationWarpId].Map == source.Id &&
                    (warp.OneWay || target.Warps[entry.warp.DestinationWarpId].Destination == warp.Id))));
    }

    private static void RelocateInterior(Dictionary<string, WorldMap> maps, WorldMap original,
        WorldMap replacement, NativeInteriorReplacement room)
    {
        // Retain warp indices in both rooms. Only the exterior door changes destination.
        if (original.AdaptedByPackage is null || replacement.AuthoredPackageId is null ||
            original.Connections.Count != 0 || replacement.Connections.Count != 0 ||
            original.Warps.Count == 0 || replacement.Warps.Count != 0 ||
            room.Exits?.Length != original.Warps.Count || room.Actors?.Count != original.Objects.Count ||
            maps.Values.Any(map => map.Warps.Any(w => w.DestinationMap == replacement.Id)))
            throw new InvalidDataException($"Invalid interior replacement for {original.Id}.");

        var occupied = new HashSet<NativePoint>();
        WorldCell Reserve(NativePoint at)
        {
            if (replacement.Cell(at.X, at.Y) is not { Collision: 0, Behavior: 0 } cell ||
                Occupies(replacement, cell) || !occupied.Add(at))
                throw new InvalidDataException($"Invalid interior placement in {replacement.Id} at {at}.");
            return cell;
        }

        var actors = replacement.Objects.ToList();
        foreach (var actor in original.Objects)
        {
            if (!room.Actors.TryGetValue(actor.LocalId, out var at) ||
                actors.Any(a => a.LocalId == actor.LocalId) || actor.AuthoredScript is null)
                throw new InvalidDataException($"Invalid relocated actor {actor.LocalId}.");
            var cell = Reserve(at);
            actors.Add(actor with { X = checked((ushort)at.X), Y = checked((ushort)at.Y), Elevation = cell.Elevation });
        }

        var cells = replacement.Cells.ToArray();
        var exits = new List<WorldWarp>();
        foreach (var warp in original.Warps)
        {
            var at = room.Exits[exits.Count];
            var cell = Reserve(at);
            var source = original.Cell(warp.X, warp.Y)!;
            if (source.Elevation != cell.Elevation || !maps.TryGetValue(warp.DestinationMap, out var outside) ||
                warp.DestinationWarpId < 0 || warp.DestinationWarpId >= outside.Warps.Count)
                throw new InvalidDataException($"Invalid exit in {replacement.Id}.");
            var doors = outside.Warps.ToArray();
            var door = doors[warp.DestinationWarpId];
            if (door.DestinationMap != original.Id && door.DestinationMap != replacement.Id)
                throw new InvalidDataException($"Expected a return door to {original.Id}.");
            doors[warp.DestinationWarpId] = door with { DestinationMap = replacement.Id };
            maps[outside.Id] = outside with { Warps = doors };
            cells[at.Y * replacement.Width + at.X] = source with { X = at.X, Y = at.Y };
            exits.Add(warp with { X = at.X, Y = at.Y, AuthoredElevation = cell.Elevation });
        }
        maps[replacement.Id] = replacement with { Cells = cells, Warps = exits, Objects = actors };
    }

    private static void ValidateConnection(NativeCampaignConnection link)
    {
        if (link is null || !Enum.IsDefined(link.Direction) ||
            link.Offset is < -NativeContentValidation.MaxMapExtent or > NativeContentValidation.MaxMapExtent)
            throw new InvalidDataException("Invalid native campaign connection.");
    }

    private static bool HasExactEdge(WorldMap map, WorldConnection edge) =>
        map.Connections.Count(connection => connection.Direction == edge.Direction) == 1 && map.Connections.Contains(edge);

    // Validate only newly assembled components. Historical routes can still reference maps not installed in this build.
    private static IEnumerable<NativeLayoutMap> NativeConnectedLayouts(IReadOnlyDictionary<string, WorldMap> maps)
    {
        var connected = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        foreach (string map in maps.Keys) connected.Add(map, new(StringComparer.Ordinal));
        foreach (var map in maps.Values)
        foreach (var link in map.Connections)
            if (connected.TryGetValue(link.DestinationMap, out var incoming))
            {
                incoming.Add(map.Id);
                connected[map.Id].Add(link.DestinationMap);
            }
        var members = new HashSet<string>(StringComparer.Ordinal);
        var queue = new Queue<string>();
        foreach (var map in maps.Values.Where(map => map.AuthoredPackageId is not null))
            if (members.Add(map.Id)) queue.Enqueue(map.Id);
        while (queue.TryDequeue(out string? id))
            foreach (string neighbour in connected[id])
                if (members.Add(neighbour)) queue.Enqueue(neighbour);

        foreach (var map in maps.Values.Where(map => members.Contains(map.Id)))
            yield return new(map.Id, map.Width, map.Height, map.Connections
                .Where(link => !link.SeparateView && members.Contains(link.DestinationMap))
                .Select(link => new NativeConnection(Direction(link.Direction), link.DestinationMap, link.Offset)).ToArray());
    }

    private static bool CanCross(WorldMap from, WorldMap to, Facing direction, int offset)
    {
        bool horizontal = direction is Facing.Left or Facing.Right;
        int length = horizontal ? from.Height : from.Width;
        for (int index = 0; index < length; index++)
        {
            int other = index - offset;
            var a = horizontal ? from.Cell(direction == Facing.Left ? 0 : from.Width - 1, index)
                : from.Cell(index, direction == Facing.Up ? 0 : from.Height - 1);
            var b = horizontal ? to.Cell(direction == Facing.Left ? to.Width - 1 : 0, other)
                : to.Cell(other, direction == Facing.Up ? to.Height - 1 : 0);
            if (a is not null && b is not null && a.Elevation != 15 && b.Elevation != 15 &&
                !Occupies(from, a) && !Occupies(to, b) &&
                TerrainRules.Check(a, b, direction, a.Elevation) == WorldMovementBlockReason.None &&
                TerrainRules.Check(b, a, TerrainRules.Opposite(direction), b.Elevation) == WorldMovementBlockReason.None)
                return true;
        }
        return false;
    }

    private static bool Occupies(WorldMap map, WorldCell at) =>
        map.Objects.Any(actor => actor.X == at.X && actor.Y == at.Y) ||
        map.Warps.Any(warp => warp.X == at.X && warp.Y == at.Y) ||
        map.CoordEvents.Any(trigger => trigger.X == at.X && trigger.Y == at.Y);

    private static WorldCell PortalCell(WorldMap map, NativePoint at)
    {
        if (map.Cell(at.X, at.Y) is not { Collision: 0, Behavior: 0, Elevation: < 15 } cell || Occupies(map, cell))
            throw new InvalidDataException($"Campaign warp cell '{map.Id}' ({at.X},{at.Y}) must be unused ordinary ground.");
        foreach (var direction in Enum.GetValues<Facing>())
        {
            int x = at.X + (direction == Facing.Left ? -1 : direction == Facing.Right ? 1 : 0);
            int y = at.Y + (direction == Facing.Up ? -1 : direction == Facing.Down ? 1 : 0);
            if (map.Cell(x, y) is { Elevation: < 15 } neighbour && !Occupies(map, neighbour) &&
                TerrainRules.Check(cell, neighbour, direction, cell.Elevation) == WorldMovementBlockReason.None &&
                TerrainRules.Check(neighbour, cell, TerrainRules.Opposite(direction), neighbour.Elevation) == WorldMovementBlockReason.None)
                return cell;
        }
        throw new InvalidDataException($"Campaign warp cell '{map.Id}' ({at.X},{at.Y}) has no usable approach.");
    }

    private static WorldMap AddPortal(WorldMap map, WorldCell cell, string destination, int targetIndex, WorldWarpCondition? condition)
    {
        var cells = map.Cells.ToArray();
        cells[cell.Y * map.Width + cell.X] = cell with { Behavior = 0x61 };
        return map with
        {
            Cells = Array.AsReadOnly(cells),
            Warps = [..map.Warps, new(cell.X, cell.Y, destination, targetIndex, "{}")
                { AuthoredElevation = cell.Elevation, Condition = condition }]
        };
    }

    private static Facing Direction(NativeFacing direction) => direction switch
    {
        NativeFacing.Up => Facing.Up, NativeFacing.Down => Facing.Down, NativeFacing.Left => Facing.Left, _ => Facing.Right
    };

    private static NativeFacing Direction(Facing direction) => direction switch
    {
        Facing.Up => NativeFacing.Up, Facing.Down => NativeFacing.Down, Facing.Left => NativeFacing.Left, _ => NativeFacing.Right
    };
}
