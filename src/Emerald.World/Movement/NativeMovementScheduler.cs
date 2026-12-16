namespace Emerald.World;

public readonly record struct NativeMovementRequest(string ExecutionId, string ObjectId, Facing Direction, int Steps, int CompletedSteps, string Token, bool IsInPlace = false, bool IsDelay = false, bool AllowScriptedOverlap = false);
public enum NativeMovementOutcome : byte { Moved, Warped, AnimatedInPlace, Delayed, BlockedByObject, BlockedByPlayer, BlockedByTerrain, InvalidTarget, Cancelled }
public readonly record struct NativeMovementTickResult(NativeMovementOutcome Outcome, NativeMovementRequest? Request, MapPosition? AttemptedDestination, string? Reason);

public interface IMovementScheduler
{
    NativeMovementRequest ApplyProgram(string executionId,string objectId,TimedMovementProgram program);
    NativeMovementRequest ApplyScriptedProgram(string executionId,string objectId,TimedMovementProgram program)=>ApplyProgram(executionId,objectId,program);
    bool HasActive(string executionId);
    void CancelExecution(string executionId);
    NativeMovementRequest Apply(string executionId, string objectId, Facing direction, int steps);
    NativeMovementRequest ApplyScripted(string executionId, string objectId, Facing direction, int steps);
    NativeMovementRequest ApplyInPlace(string executionId, string objectId, Facing direction, int steps = 4);
    NativeMovementRequest ApplyDelay(string executionId, string objectId, int steps);
    void Face(string executionId, string objectId, Facing direction);
    NativeMovementRequest Tick(string executionId, string token);
    void TickAll(string executionId);
    bool IsComplete(string executionId, string token);
    bool AreAllComplete(string executionId, IEnumerable<string> tokens);
    void Cancel(string executionId, string token);
}

/// <summary>Small production-shaped movement boundary. It advances one legal
/// WorldState tile per tick and keeps request identity separate from event
/// identity; it does not synthesize sprites or bypass collision/warps.</summary>
public sealed partial class NativeMovementScheduler : IMovementScheduler, IObjectMovementInvalidation
{
    private readonly WorldState _world;
    private readonly NativeObjectRegistry? _registry;
    private readonly Dictionary<string, NativeMovementRequest> _active = new(StringComparer.Ordinal);
    private readonly HashSet<(string Execution, string Token)> _completed = [];
    private long _nextRequestId;

    public NativeMovementScheduler(WorldState world, NativeObjectRegistry? registry = null)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _registry = registry;
    }

    public NativeMovementRequest Apply(string executionId, string objectId, Facing direction, int steps)
        => RegisterRequest(executionId, objectId, direction, steps, allowScriptedOverlap: false);

    /// <summary>Source applymovement uses held movement actions in the C
    /// runtime. Those actions are installed without the player/object
    /// preflight used by normal movement; terrain remains authoritative but a
    /// scripted step may temporarily overlap another event object. Keep this
    /// behavior explicit so ordinary scheduler callers retain strict collision.
    /// </summary>
    public NativeMovementRequest ApplyScripted(string executionId, string objectId, Facing direction, int steps)
        => RegisterRequest(executionId, objectId, direction, steps, allowScriptedOverlap: true);

    private enum RequestKind { Walk, InPlace, Delay }

    public NativeMovementRequest ApplyInPlace(string executionId, string objectId, Facing direction, int steps = 4)
        => RegisterRequest(executionId, objectId, direction, steps, RequestKind.InPlace);

    public NativeMovementRequest ApplyDelay(string executionId, string objectId, int steps)
        => RegisterRequest(executionId, objectId, Facing.Down, steps, RequestKind.Delay);

    private NativeMovementRequest RegisterRequest(string executionId, string objectId, Facing direction, int steps,
        RequestKind kind = RequestKind.Walk, bool allowScriptedOverlap = false)
    {
        bool delay = kind == RequestKind.Delay;
        bool inPlace = kind == RequestKind.InPlace;
        int maximum = delay ? ushort.MaxValue : 1024;
        if (string.IsNullOrWhiteSpace(executionId) || string.IsNullOrWhiteSpace(objectId) || steps < 1 || steps > maximum)
            throw new ArgumentException("Movement request requires valid identity and a bounded step count.");
        if (objectId != "PLAYER" && (_registry?.CurrentMap != _world.CurrentMap || _registry.Find(objectId) is null))
            throw new InvalidOperationException($"Object '{objectId}' is not registered on map '{_world.CurrentMap}'.");
        if (_active.Values.Any(active => active.ObjectId == objectId))
            throw new InvalidOperationException("The same event object already has an active movement request.");

        // Identical consecutive steps still need distinct tokens. Ownership comes from the request.
        string action = delay ? $"delay|{steps}" : $"{direction}|{steps}|{(inPlace ? "in-place" : "walk")}";
        string token = $"{executionId}|{++_nextRequestId}|{objectId}|{action}";
        var request = new NativeMovementRequest(executionId, objectId, direction, steps, 0, token, inPlace, delay, allowScriptedOverlap);
        _active.Add(token, request);
        ResetAmbientCallbackForHeldMovement(objectId);
        return request;
    }

    public void Face(string executionId, string objectId, Facing direction)
    {
        if (string.IsNullOrWhiteSpace(executionId) || string.IsNullOrWhiteSpace(objectId))
            throw new ArgumentException("Facing requires valid execution and object identity.");
        if (string.Equals(objectId, "PLAYER", StringComparison.Ordinal))
        {
            _world.Face(direction);
            return;
        }
        if (_registry is null || _registry.CurrentMap != _world.CurrentMap || _registry.Find(objectId) is not { } npc)
            throw new InvalidOperationException($"Object '{objectId}' is not registered on map '{_world.CurrentMap}'.");
        npc.ResetFacingCallback();
        npc.SetFacing(direction);
    }

    private void ResetAmbientCallbackForHeldMovement(string objectId)
        => _registry?.Find(objectId)?.ResetFacingCallback();

    public NativeMovementRequest Tick(string executionId, string token)
    {
        if(_programs.ContainsKey(token))throw new InvalidOperationException("Timed movement advances only from the application clock.");
        var tick = TryTick(executionId, token);
        if (tick.Outcome is not (NativeMovementOutcome.Moved or NativeMovementOutcome.Warped or NativeMovementOutcome.AnimatedInPlace or NativeMovementOutcome.Delayed))
            throw new InvalidOperationException($"Movement was blocked ({tick.Outcome}): {tick.Reason ?? "unknown reason"}.");
        var request = tick.Request!.Value;
        return request;
    }

    /// <summary>Atomically arbitrates one step and returns a typed outcome.
    /// The occupancy check and logical commit occur in this single call, so
    /// two preflighted requests cannot both claim the same tile.</summary>
    public NativeMovementTickResult TryTick(string executionId, string token)
    {
        if(_programs.ContainsKey(token))return new(NativeMovementOutcome.InvalidTarget,null,null,"Timed movement requires application clock.");
        if (!TryGetActive(executionId, token, out var request))
            return new(NativeMovementOutcome.InvalidTarget, null, null, "Invalid or stale movement token.");
        if (request.IsDelay)
        {
            if (!string.Equals(request.ObjectId, "PLAYER", StringComparison.Ordinal) && _registry?.Find(request.ObjectId) is null)
            {
                _active.Remove(token);
                return new(NativeMovementOutcome.InvalidTarget, request, null, "Delayed target disappeared.");
            }
            return CommitStep(request, NativeMovementOutcome.Delayed,
                string.Equals(request.ObjectId, "PLAYER", StringComparison.Ordinal) ? _world.Position : _registry!.Find(request.ObjectId)!.Position);
        }
        if (request.IsInPlace)
        {
            if (string.Equals(request.ObjectId, "PLAYER", StringComparison.Ordinal)) _world.Face(request.Direction);
            else if (_registry?.Find(request.ObjectId) is { } inPlaceNpc) inPlaceNpc.SetFacing(request.Direction);
            else { _active.Remove(token); return new(NativeMovementOutcome.InvalidTarget, request, null, "In-place target disappeared."); }
            return CommitStep(request, NativeMovementOutcome.AnimatedInPlace,
                string.Equals(request.ObjectId, "PLAYER", StringComparison.Ordinal) ? _world.Position : _registry!.Find(request.ObjectId)!.Position);
        }
        if (string.Equals(request.ObjectId, "PLAYER", StringComparison.Ordinal))
        {
            var result = _world.Move(request.Direction);
            if (result == WorldMovementResult.BlockedByBoundary)
            {
                _active.Remove(token);
                return new(_world.LastMovementBlockReason == WorldMovementBlockReason.Object ? NativeMovementOutcome.BlockedByObject : NativeMovementOutcome.BlockedByTerrain,
                    request, _world.Position, $"Player movement blocked by {_world.LastMovementBlockReason}.");
            }
            return CommitStep(request, result == WorldMovementResult.Warped ? NativeMovementOutcome.Warped : NativeMovementOutcome.Moved, _world.Position);
        }
        var step = MoveRegisteredObject(request, request.Direction);
        if (step.Outcome == NativeMovementOutcome.Moved)
            return CommitStep(request, step.Outcome, step.AttemptedDestination!.Value);
        _active.Remove(token);
        return step;
    }

    /// <summary>Advances every active request owned by one event execution by
    /// one logical tick. Production movement updates all object actions each
    /// frame; this keeps LOCALID_NONE waitmovement semantics from starving a
    /// concurrently applied object while still leaving completion ownership to
    /// each request token.</summary>
    public void TickAll(string executionId)
    {
        var tokens = _active.Values.Where(r => r.ExecutionId == executionId).Select(r => r.Token).ToArray();
        foreach (var token in tokens)
            if (_active.ContainsKey(token)) TryTick(executionId, token);
    }

    private NativeMovementTickResult CommitStep(NativeMovementRequest request, NativeMovementOutcome outcome, MapPosition destination)
    {
        var next = request with { CompletedSteps = request.CompletedSteps + 1 };
        if (next.CompletedSteps >= next.Steps)
        {
            _active.Remove(request.Token);
            _completed.Add((request.ExecutionId, request.Token));
        }
        else _active[request.Token] = next;
        return new(outcome, next, destination, null);
    }

    public bool IsComplete(string executionId, string token)
        => _completed.Contains((executionId, token));

    public bool AreAllComplete(string executionId, IEnumerable<string> tokens)
        => tokens.All(token => IsComplete(executionId, token));

    public bool TryGetActive(string executionId, string token, out NativeMovementRequest request)
    {
        if (_active.TryGetValue(token, out request) && request.ExecutionId == executionId)
            return true;
        request = default;
        return false;
    }

    public void Cancel(string executionId,string token)
    {
        if(!TryGetActive(executionId,token,out var request))throw new InvalidOperationException("Invalid movement cancellation token.");
        _active.Remove(token);_programs.Remove(token);_poses.Remove(request.ObjectId);
        _facingLocks.Remove(request.ObjectId);
        _invalidated.TryAdd(executionId, "Movement request cancelled.");
    }

    public void InvalidateObject(string objectId)
    {
        foreach(var request in _active.Values.Where(r=>r.ObjectId==objectId).ToArray())
        {
            _active.Remove(request.Token);
            if (_programs.Remove(request.Token))
                _invalidated.TryAdd(request.ExecutionId, "Movement actor invalidated: " + objectId);
            _poses.Remove(objectId);_facingLocks.Remove(objectId);
        }
    }

    // Both clocks commit ordinary NPC movement here. The timed caller still owns
    // its instruction index, reservations and any special scene transitions.
    private NativeMovementTickResult MoveRegisteredObject(NativeMovementRequest request, Facing direction)
    {
        if (_registry?.Find(request.ObjectId) is not { } npc)
            return new(NativeMovementOutcome.InvalidTarget, request, null, $"Object '{request.ObjectId}' disappeared during movement.");

        var next = ((MapFramePoint)npc.Position).Offset(direction);
        if (!next.FitsPersistentCoordinates)
            return new(NativeMovementOutcome.BlockedByTerrain, request, null, "Destination is outside map coordinates.");

        var at = next.ToPersistentCoordinates();
        if (!request.AllowScriptedOverlap && _registry.IsOccupied(at.Map, at.X, at.Y, request.ObjectId))
            return new(NativeMovementOutcome.BlockedByObject, request, at, "Destination is occupied by another source object.");
        if (_world.Position == at)
            return new(NativeMovementOutcome.BlockedByPlayer, request, at, "Destination is occupied by the player.");
        if (!npc.TryMove(_world, direction))
            return new(NativeMovementOutcome.BlockedByTerrain, request, at, "Destination is outside the source walkable area.");
        return new(NativeMovementOutcome.Moved, request, at, null);
    }
}
