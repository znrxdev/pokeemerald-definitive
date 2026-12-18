using Emerald.World;
using System.Text.Json;

namespace Emerald.Application;

public sealed record ProjectMap(string Name, string Id, string? ReplacesInterior = null);
public sealed record ProjectMapLink(string Source, string SourceName, string Direction,
    string Destination, int Offset, string? Replaces, int? SecondaryAt = null);

/// <summary>Edition connections applied after reading the unchanged imported maps.</summary>
public sealed record ProjectWorldExtensions(int Schema, ProjectMap[] Maps, ProjectMapLink[] Links)
{
    public static ProjectWorldExtensions Read(string json)
    {
        var manifest = JsonSerializer.Deserialize<ProjectWorldExtensions>(json);
        if (manifest is not { Schema: 1, Maps.Length: > 0, Links.Length: > 0 } ||
            manifest.Maps.Select(map => map.Name).Distinct(StringComparer.Ordinal).Count() != manifest.Maps.Length ||
            manifest.Maps.Select(map => map.Id).Distinct(StringComparer.Ordinal).Count() != manifest.Maps.Length)
            throw new InvalidDataException("Invalid authored world registration.");
        return manifest;
    }

    public WorldMapCatalogue Apply(IEnumerable<WorldMap> imported)
    {
        var maps = imported.ToDictionary(map => map.Id, StringComparer.Ordinal);
        foreach (var map in Maps)
            if (!maps.TryGetValue(map.Id, out var loaded) || loaded.Name != map.Name)
                throw new InvalidDataException("Missing authored map: " + map.Name);

        // The return warp identifies the exterior and exact door, including double entrances.
        // Keep the imported headers untouched so a later campaign can use the original destination.
        foreach (var registration in Maps)
        {
            if (registration.ReplacesInterior is not { } original) continue;
            var interior = maps[registration.Id];
            if (original == interior.Id || interior.Warps.Count == 0)
                throw new InvalidDataException("Invalid extension interior: " + interior.Id);
            foreach (var exit in interior.Warps.DistinctBy(w => (w.DestinationMap, w.DestinationWarpId)))
            {
                int index = exit.DestinationWarpId;
                if (!maps.TryGetValue(exit.DestinationMap, out var exterior) || (uint)index >= exterior.Warps.Count ||
                    exterior.Warps[index].DestinationMap != original)
                    throw new InvalidDataException("Unexpected exterior door for " + interior.Id);
                var doors = exterior.Warps.ToArray();
                int arrival = doors[index].DestinationWarpId;
                if ((uint)arrival >= interior.Warps.Count || interior.Warps[arrival].DestinationMap != exterior.Id ||
                    interior.Warps[arrival].DestinationWarpId != index)
                    throw new InvalidDataException("Mismatched return door for " + interior.Id);
                if (maps.ContainsKey(original))
                {
                    // Walking through the door still leads to its original interior.
                    var landing = interior.Warps[arrival];
                    AddAccess(maps, exterior.Id, doors[index].X, doors[index].Y + 1, Facing.Up,
                        interior.Id, landing.X, landing.Y);
                    continue;
                }
                doors[index] = doors[index] with { DestinationMap = interior.Id };
                maps[exterior.Id] = exterior with { Warps = doors };
            }
        }

        var links = Links.ToDictionary(link => (link.Source, TerrainRules.ParseDirection(link.Direction)));
        foreach (var ((source, facing), link) in links)
        {
            if (!maps.TryGetValue(source, out var origin) || origin.Name != link.SourceName ||
                !maps.ContainsKey(link.Destination) || source == link.Destination ||
                !links.TryGetValue((link.Destination, TerrainRules.Opposite(facing)), out var reverse) ||
                reverse.Destination != source || (long)reverse.Offset != -(long)link.Offset)
                throw new InvalidDataException("Invalid reciprocal world connection: " + source + " " + facing);

            var branch = link.SecondaryAt.HasValue ? link : reverse;
            if (branch.SecondaryAt is int axis && branch.Replaces is { } original && maps.ContainsKey(original))
            {
                if (link != branch) continue;
                if (!origin.Connections.Any(c => c.Direction == facing && c.DestinationMap == original))
                    throw new InvalidDataException("Missing original exit: " + source);
                var extension = maps[link.Destination];
                var (x, y) = Edge(origin, facing, axis);
                var opposite = TerrainRules.Opposite(facing);
                var (tx, ty) = Edge(extension, opposite, checked(axis - link.Offset));
                AddAccess(maps, source, x, y, facing, extension.Id, tx, ty);
                AddAccess(maps, extension.Id, tx, ty, opposite, source, x, y);
                continue;
            }
            var previous = origin.Connections.SingleOrDefault(connection => connection.Direction == facing);
            if (previous?.DestinationMap != link.Replaces)
                throw new InvalidDataException("Unexpected previous world connection: " + source + " " + facing);
            maps[source] = origin with { Connections = origin.Connections
                .Where(connection => connection.Direction != facing)
                .Append(new(link.Destination, facing, link.Offset)).ToArray() };
        }
        return new WorldMapCatalogue(maps.Values);
    }

    private static (int, int) Edge(WorldMap map, Facing facing, int axis) => facing switch
    {
        Facing.Up => (axis, 0),
        Facing.Down => (axis, map.Height - 1),
        Facing.Left => (0, axis),
        Facing.Right => (map.Width - 1, axis),
        _ => throw new InvalidDataException("Invalid extension direction.")
    };

    private static void AddAccess(Dictionary<string, WorldMap> maps, string source, int x, int y, Facing facing,
        string destination, int tx, int ty)
    {
        var origin = maps[source];
        var target = maps[destination];
        if (origin.Cell(x, y) is not { Collision: 0 } ||
            target.Cell(tx, ty) is not { Collision: 0 } cell ||
            !(TerrainRules.SupportsWalking(cell) || WorldWarpResolver.IsSupported(cell.Behavior)) ||
            origin.SecondaryAccesses.Any(a => a.X == x && a.Y == y && a.Facing == facing))
            throw new InvalidDataException($"Invalid or ambiguous secondary access at {source} ({x},{y}).");
        var access = new SecondaryAccess(x, y, facing, new(destination, checked((ushort)tx), checked((ushort)ty)));
        maps[source] = origin with { SecondaryAccesses = [.. origin.SecondaryAccesses, access] };
    }
}
