namespace Emerald.World;

public sealed partial class NativeMovementScheduler
{
    private readonly record struct Departure(MapFramePoint From, MapFramePoint To, int TicksLeft, bool KeepsHomeTile);
    private readonly Dictionary<string, Departure> _departures = new(StringComparer.Ordinal);

    private static MapFramePoint Destination(MapFramePoint from, Facing direction, int distance) =>
        new(from.Map, from.X + (direction == Facing.Left ? -distance : direction == Facing.Right ? distance : 0),
            from.Y + (direction == Facing.Up ? -distance : direction == Facing.Down ? distance : 0));

    private static InvalidOperationException WalkFailure(NativeMovementRequest request, ProgramState state,
        string message, Exception? cause = null) =>
        new($"{state.Program.SourcePath}/{state.Program.StepLocation(state.Index)} ({request.ObjectId}): {message}", cause);

    // Reserva el paso en curso antes de mover al primer participante. Así el orden del JSON
    // no decide si el jugador puede ocupar la casilla que deja libre el guía en el mismo tick.
    private void PrepareDepartures(string executionId)
    {
        _departures.Clear();
        if (_active.Count < 2 || _authoredStarts.Count < 2) return;
        foreach (var request in _active.Values)
        {
            if (!_authoredStarts.ContainsKey((executionId, request.ObjectId)) ||
                !_programs.TryGetValue(request.Token, out var state)) continue;
            var step = state.Program.Instructions[state.Index];
            if (step.Kind != SourceMovementKind.Directional) continue;
            var from = PositionFor(request.ObjectId, state.Map);
            var to = Destination(from, step.Direction!.Value, 1);
            int remaining = step.DurationTicks - state.Elapsed;
            foreach (var (actor, other) in _departures)
            {
                if (to == other.To)
                    throw WalkFailure(request, state, $"Destination also reserved by {actor}.");
                if (to == other.From && from == other.To)
                    throw WalkFailure(request, state, $"Cannot swap tiles with {actor}.");
                if (to == other.From && remaining < other.TicksLeft ||
                    from == other.To && remaining > other.TicksLeft)
                    throw WalkFailure(request, state, $"Conflicting arrival time with {actor}.");
            }
            // Al cruzar el borde solo se mueve la pose. La casilla que mantiene
            // el registro del NPC no puede recibir a otro participante del grupo.
            bool keepsHomeTile = state.Program.ConnectedMap is not null &&
                _world.Maps.Find(from.Map) is { } home && home.Cell(from.X, from.Y) is not null &&
                home.Cell(to.X, to.Y) is null && OccupiesHomeTile(request.ObjectId);
            _departures.Add(request.ObjectId, new(from, to, remaining, keepsHomeTile));
        }
    }
}
