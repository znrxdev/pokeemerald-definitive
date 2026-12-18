using Emerald.World;
using System.Text.Json;

namespace Emerald.Application;

public sealed record ProjectMap(string Name, string Id, string? ReplacesInterior = null);
public sealed record ProjectMapLink(string Source, string SourceName, string Direction,
    string Destination, int Offset, string? Replaces);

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

            var previous = origin.Connections.SingleOrDefault(connection => connection.Direction == facing);
            if (previous?.DestinationMap != link.Replaces)
                throw new InvalidDataException("Unexpected previous world connection: " + source + " " + facing);
            maps[source] = origin with { Connections = origin.Connections
                .Where(connection => connection.Direction != facing)
                .Append(new(link.Destination, facing, link.Offset)).ToArray() };
        }
        return new WorldMapCatalogue(maps.Values);
    }
}
