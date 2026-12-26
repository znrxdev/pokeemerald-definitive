namespace Emerald.World;

public sealed partial class WorldState
{
    // Devuelve la posición en el marco visible, incluso si pertenece al borde de un vecino.
    public MapFramePoint? FindNearbyHiddenItem()
    {
        var origin = Position;
        var source = Maps.Find(origin.Map)!;
        var sameView = source.Connections.Where(edge => !edge.SeparateView)
            .Select(edge => edge.DestinationMap).ToHashSet(StringComparer.Ordinal);
        MapFramePoint? nearest = null;
        var best = (Distance: int.MaxValue, VerticalDistance: int.MaxValue, SouthFirst: 0);
        for (int dy = -5; dy <= 5; dy++)
        {
            for (int dx = -7; dx <= 7; dx++)
            {
                var rank = (Math.Abs(dx) + Math.Abs(dy), Math.Abs(dy), -dy);
                if (rank.CompareTo(best) >= 0)
                    continue;
                int x = origin.X + dx;
                int y = origin.Y + dy;
                if (WorldConnectionCoordinates.Resolve(Maps, origin.Map, x, y) is not { } target ||
                    target.Map != origin.Map && !sameView.Contains(target.Map))
                    continue;
                if (Maps.Find(target.Map)!.InteractPoints.Any(point => point.DetectableHiddenItem &&
                    point.X == target.X && point.Y == target.Y &&
                    point.HideWhenFlag is { } collected && !HasFlag(collected)))
                {
                    nearest = new(origin.Map, x, y);
                    best = rank;
                }
            }
        }
        return nearest;
    }
}
