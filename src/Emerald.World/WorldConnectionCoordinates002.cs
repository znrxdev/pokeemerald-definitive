namespace Emerald.World;

/// <summary>A temporary coordinate frame, including the off-map start of a
/// connected step. Source actor identity is independent of this projection.</summary>
public readonly record struct MapFramePoint002(string Map, int X, int Y)
{
    public static implicit operator MapFramePoint002(MapPosition value) => new(value.Map, value.X, value.Y);
    [System.Text.Json.Serialization.JsonIgnore]
    public bool FitsPersistentCoordinates => X is >= 0 and <= ushort.MaxValue && Y is >= 0 and <= ushort.MaxValue;
    public MapPosition ToPersistentCoordinates() => FitsPersistentCoordinates ? new(Map, checked((ushort)X), checked((ushort)Y))
        : throw new NotSupportedException("A signed source movement frame cannot be persisted as a map position.");
}

public static class WorldConnectionCoordinates002
{
    public static MapFramePoint002? Resolve(IWorldMapData maps, string frame, int x, int y)
    {
        var source = maps.Find(frame);
        if (source is null)
            return null;
        if (x >= 0 && y >= 0 && x < source.Width && y < source.Height)
            return new(frame, x, y);
        // Exactly one connected edge; diagonally missing corners are not routes.
        bool horizontal = x < 0 || x >= source.Width, vertical = y < 0 || y >= source.Height;
        if (horizontal == vertical)
            return null;
        Facing direction = horizontal ? (x < 0 ? Facing.Left : Facing.Right) : (y < 0 ? Facing.Up : Facing.Down);
        var edge = source.Connections.SingleOrDefault(c => c.Direction == direction);
        if (edge is null || maps.Find(edge.DestinationMap) is not { } target)
            return null;
        int nx = horizontal ? (direction == Facing.Left ? target.Width + x : x - source.Width) : x - edge.Offset;
        int ny = vertical ? (direction == Facing.Up ? target.Height + y : y - source.Height) : y - edge.Offset;
        return nx >= 0 && ny >= 0 && nx < target.Width && ny < target.Height ? new(target.Id, nx, ny) : null;
    }

    public static MapFramePoint002 InFrame(IWorldMapData maps, MapPosition position, string frame)
    {
        if (position.Map == frame)
            return new(frame, position.X, position.Y);
        var source = maps.Find(frame) ?? throw new InvalidDataException("Unknown source coordinate frame.");
        var target = maps.Find(position.Map) ?? throw new InvalidDataException("Unknown visible map.");
        var edge = source.Connections.SingleOrDefault(c => c.DestinationMap == position.Map)
            ?? throw new NotSupportedException("Movement frames require one original map connection.");
        return edge.Direction switch
        {
            Facing.Right => new(frame, source.Width + position.X, edge.Offset + position.Y),
            Facing.Left => new(frame, position.X - target.Width, edge.Offset + position.Y),
            Facing.Down => new(frame, edge.Offset + position.X, source.Height + position.Y),
            Facing.Up => new(frame, edge.Offset + position.X, position.Y - target.Height),
            _ => throw new InvalidDataException("Invalid source connection direction.")
        };
    }
}

public sealed partial class WorldState
{
    /// <summary>Commits one validated held action without ordinary encounter
    /// stepping. Application preflights resources and retains the source actors.</summary>
    public void CommitConnectedSourceStep002(MapPosition destinationInSourceFrame)
    {
        var from = WorldConnectionCoordinates002.InFrame(Maps, Position, destinationInSourceFrame.Map);
        if (Math.Abs(from.X - destinationInSourceFrame.X) + Math.Abs(from.Y - destinationInSourceFrame.Y) != 1)
            throw new InvalidOperationException("Connected held action must commit exactly one adjacent cell.");
        var destination = WorldConnectionCoordinates002.Resolve(Maps, destinationInSourceFrame.Map,
            destinationInSourceFrame.X, destinationInSourceFrame.Y)
            ?? throw new NotSupportedException("Connected held destination unavailable.");
        var previous = Position;
        SetPosition(destination.Map, checked((ushort)destination.X), checked((ushort)destination.Y));
        if (previous.Map == destination.Map)
            return;
        LastWarp = new(previous.Map, previous.X, previous.Y, destination.Map, -1, Position.X, Position.Y);
        _warpCount++;
    }
}
