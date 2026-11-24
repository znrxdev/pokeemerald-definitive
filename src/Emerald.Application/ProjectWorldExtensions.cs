using Emerald.World;
using System.Text.Json;

namespace Emerald.Application;

public sealed record ProjectMap(string Name, string Id);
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

        var links = Links.ToDictionary(link => (link.Source, ImportedWorldAdapter.Direction(link.Direction)));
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
