namespace Emerald.World;

public sealed record PersistentActor(string Key, ushort X, ushort Y, Facing Facing, string MovementType, int Cycle, int AcceptedMoves);
public sealed record PermanentActorPosition(string Key, ushort X, ushort Y);
public sealed record PersistentActorMovement(string Key, string MovementType);
public sealed record NativeObjectPersistentState(PersistentActor[] Active, PermanentActorPosition[] Positions,
    PersistentActorMovement[] MovementTypes, string[] Removed);

public sealed partial class NativeObjectRegistry
{
    public NativeObjectPersistentState CapturePersistentState()
    {
        if (_active.Values.Any(a => a.MovementLocked)) throw new InvalidOperationException("An actor still owns scripted movement.");
        return new(_active.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Value.CapturePersistentState(p.Key)).ToArray(),
            _permanentPositions.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => new PermanentActorPosition(p.Key, p.Value.X, p.Value.Y)).ToArray(),
            _movementTypes.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => new PersistentActorMovement(p.Key, p.Value)).ToArray(),
            _persistedRemoved.Order(StringComparer.Ordinal).ToArray());
    }

    public void RestorePersistentState(NativeObjectPersistentState state)
    {
        _active.Clear(); _permanentPositions.Clear(); _movementTypes.Clear(); _persistedRemoved.Clear();
        foreach (var p in state.Positions) _permanentPositions.Add(p.Key, (p.X, p.Y));
        foreach (var p in state.MovementTypes) _movementTypes.Add(p.Key, p.MovementType);
        foreach (string key in state.Removed) _persistedRemoved.Add(key);
        foreach (var actor in state.Active)
        {
            if (!_definitions.TryGetValue(actor.Key, out var definition)) throw new InvalidDataException("Unknown saved source actor: " + actor.Key);
            var instance = new NativeNpcState(definition);
            // A published native actor can gain an ambient pattern after its pose was saved.
            // Explicit script overrides remain authoritative.
            var restored = definition.IsAuthored &&
                !_movementTypes.ContainsKey(actor.Key) && actor.MovementType != definition.MovementType
                ? actor with { MovementType = definition.MovementType, Cycle = 0 }
                : actor;
            instance.RestorePersistentState(restored);
            _active.Add(actor.Key, instance);
        }
    }
}

public sealed partial class NativeNpcState
{
    internal PersistentActor CapturePersistentState(string key) => new(key, X, Y, Facing, MovementType, _cycleIndex, AcceptedMoves);
    internal void RestorePersistentState(PersistentActor actor)
    {
        if (!Enum.IsDefined(actor.Facing) || actor.Cycle < 0 || actor.AcceptedMoves < 0 ||
            (actor.MovementType != Definition.MovementType && !IsSupportedMovementType(actor.MovementType)))
            throw new InvalidDataException("Invalid saved actor pose or movement type.");
        X = actor.X; Y = actor.Y; Facing = actor.Facing; MovementType = actor.MovementType;
        _cycleIndex = actor.Cycle; AcceptedMoves = actor.AcceptedMoves; MovementLocked = false;
    }
}
