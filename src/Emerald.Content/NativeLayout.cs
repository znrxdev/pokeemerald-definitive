namespace Emerald.Content;

public sealed record NativeLayoutMap(string Id, int Width, int Height, IReadOnlyList<NativeConnection> Connections);

/// <summary>Places connected rooms on one grid, using incoming links for geometry only.</summary>
public static class NativeLayout
{
    public static IReadOnlyList<IReadOnlyDictionary<string, NativePoint>> Place(NativeProject project) =>
        Place(project.Maps.Select(map => new NativeLayoutMap(map.Id, map.Width, map.Height, map.Connections)));

    public static IReadOnlyList<IReadOnlyDictionary<string, NativePoint>> Place(IEnumerable<NativeLayoutMap> layout)
    {
        var maps = layout.ToDictionary(map => map.Id, StringComparer.Ordinal);
        var edges = maps.Keys.ToDictionary(id => id, _ => new List<NativeConnection>(), StringComparer.Ordinal);
        foreach (var map in maps.Values)
        foreach (var link in map.Connections)
        {
            edges[map.Id].Add(link);
            edges[link.Map].Add(new(Opposite(link.Direction), map.Id, -link.Offset));
        }
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var components = new List<IReadOnlyDictionary<string, NativePoint>>();
        foreach (var root in maps.Values)
        {
            if (!visited.Add(root.Id)) continue;
            var positions = new Dictionary<string, NativePoint>(StringComparer.Ordinal) { [root.Id] = new(0, 0) };
            var pending = new Queue<string>();
            pending.Enqueue(root.Id);
            while (pending.TryDequeue(out string? id))
            {
                var map = maps[id];
                var current = positions[id];
                foreach (var link in edges[id])
                {
                    var target = maps[link.Map];
                    var next = link.Direction switch
                    {
                        NativeFacing.Up => new NativePoint(current.X + link.Offset, current.Y - target.Height),
                        NativeFacing.Down => new NativePoint(current.X + link.Offset, current.Y + map.Height),
                        NativeFacing.Left => new NativePoint(current.X - target.Width, current.Y + link.Offset),
                        _ => new NativePoint(current.X + map.Width, current.Y + link.Offset)
                    };
                    if (positions.TryGetValue(target.Id, out var position))
                    {
                        if (position != next) throw new InvalidDataException($"Connections place '{target.Id}' at conflicting positions.");
                        continue;
                    }
                    foreach (var existing in positions)
                    {
                        var placed = maps[existing.Key];
                        var origin = existing.Value;
                        if (next.X < origin.X + placed.Width && origin.X < next.X + target.Width &&
                            next.Y < origin.Y + placed.Height && origin.Y < next.Y + target.Height)
                            throw new InvalidDataException($"Connected maps '{target.Id}' and '{placed.Id}' overlap.");
                    }
                    positions.Add(target.Id, next);
                    visited.Add(target.Id);
                    pending.Enqueue(target.Id);
                }
            }
            components.Add(positions);
        }
        return components;
    }

    public static NativeFacing Opposite(NativeFacing direction) => direction switch
    {
        NativeFacing.Left => NativeFacing.Right, NativeFacing.Right => NativeFacing.Left,
        NativeFacing.Up => NativeFacing.Down, _ => NativeFacing.Up
    };
}
