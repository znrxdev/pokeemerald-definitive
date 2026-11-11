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
    private readonly HashSet<string> _completed = new(StringComparer.Ordinal);
    private long _nextRequestId;

    public NativeMovementScheduler(WorldState world, NativeObjectRegistry? registry = null)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _registry = registry;
    }

    public NativeMovementRequest Apply(string executionId, string objectId, Facing direction, int steps)
        => ApplyCore(executionId, objectId, direction, steps, allowScriptedOverlap: false);

    /// <summary>Source applymovement uses held movement actions in the C
    /// runtime. Those actions are installed without the player/object
    /// preflight used by normal movement; terrain remains authoritative but a
    /// scripted step may temporarily overlap another event object. Keep this
    /// behavior explicit so ordinary scheduler callers retain strict collision.
    /// </summary>
    public NativeMovementRequest ApplyScripted(string executionId, string objectId, Facing direction, int steps)
        => ApplyCore(executionId, objectId, direction, steps, allowScriptedOverlap: true);

    private NativeMovementRequest ApplyCore(string executionId, string objectId, Facing direction, int steps, bool allowScriptedOverlap)
    {
        if (string.IsNullOrWhiteSpace(executionId) || string.IsNullOrWhiteSpace(objectId) || steps is < 1 or > 1024)
            throw new ArgumentException("Movement request requires valid identity and a bounded step count.");
        if (!string.Equals(objectId, "PLAYER", StringComparison.Ordinal) &&
            (_registry is null || _registry.CurrentMap != _world.CurrentMap || _registry.Find(objectId) is null))
            throw new InvalidOperationException($"Object '{objectId}' is not registered on map '{_world.CurrentMap}'.");
        if (_active.Values.Any(active => active.ObjectId == objectId))
            throw new InvalidOperationException("The same event object already has an active movement request.");
        // A source movement program may legitimately issue identical adjacent
        // steps (for example walk_up followed by walk_up). Include a
        // monotonic request identity so those production requests remain
        // distinct while stale-token validation still uses the execution id.
        var token = $"{executionId}|{++_nextRequestId}|{objectId}|{direction}|{steps}|walk";
        if (_active.ContainsKey(token) || _completed.Contains(token)) throw new InvalidOperationException("Duplicate movement request.");
        var request = new NativeMovementRequest(executionId, objectId, direction, steps, 0, token, false, false, allowScriptedOverlap);
        _active[token] = request;
        ResetAmbientCallbackForHeldMovement002(objectId);
        return request;
    }

    public NativeMovementRequest ApplyInPlace(string executionId, string objectId, Facing direction, int steps = 4)
    {
        if (string.IsNullOrWhiteSpace(executionId) || string.IsNullOrWhiteSpace(objectId) || steps is < 1 or > 1024)
            throw new ArgumentException("In-place movement requires valid identity.");
        if (!string.Equals(objectId, "PLAYER", StringComparison.Ordinal) &&
            (_registry is null || _registry.CurrentMap != _world.CurrentMap || _registry.Find(objectId) is null))
            throw new InvalidOperationException($"Object '{objectId}' is not registered on map '{_world.CurrentMap}'.");
        if (_active.Values.Any(active => active.ObjectId == objectId))
            throw new InvalidOperationException("The same event object already has an active movement request.");
        // Expansion initializes in-place actions with source-defined durations
        // (slow=31, normal=16, fast=8, faster=4). Keep the request active for
        // that exact bounded duration so waitmovement remains scheduler-owned.
        var token = $"{executionId}|{++_nextRequestId}|{objectId}|{direction}|{steps}|in-place";
        var request = new NativeMovementRequest(executionId, objectId, direction, steps, 0, token, true);
        _active[token] = request;
        ResetAmbientCallbackForHeldMovement002(objectId);
        return request;
    }

    public NativeMovementRequest ApplyDelay(string executionId, string objectId, int steps)
    {
        if (string.IsNullOrWhiteSpace(executionId) || string.IsNullOrWhiteSpace(objectId) || steps is < 1 or > 65535)
            throw new ArgumentException("Movement delay requires valid identity and bounded duration.");
        if (!string.Equals(objectId, "PLAYER", StringComparison.Ordinal) &&
            (_registry is null || _registry.CurrentMap != _world.CurrentMap || _registry.Find(objectId) is null))
            throw new InvalidOperationException($"Object '{objectId}' is not registered on map '{_world.CurrentMap}'.");
        if (_active.Values.Any(active => active.ObjectId == objectId))
            throw new InvalidOperationException("The same event object already has an active movement request.");
        var token = $"{executionId}|{++_nextRequestId}|{objectId}|delay|{steps}";
        var request = new NativeMovementRequest(executionId, objectId, Facing.Down, steps, 0, token, false, true);
        _active[token] = request;
        ResetAmbientCallbackForHeldMovement002(objectId);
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
        npc.ResetFacingCallback002();
        npc.SetFacing(direction);
    }

    private void ResetAmbientCallbackForHeldMovement002(string objectId)
        => _registry?.Find(objectId)?.ResetFacingCallback002();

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
        if (!token.StartsWith(executionId + "|", StringComparison.Ordinal) || !_active.TryGetValue(token, out var request))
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
        if (_registry?.Find(request.ObjectId) is not { } npc)
        {
            _active.Remove(token);
            return new(NativeMovementOutcome.InvalidTarget, request, null, $"Object '{request.ObjectId}' disappeared during movement.");
        }
        var nextX = npc.X + (request.Direction == Facing.Left ? -1 : request.Direction == Facing.Right ? 1 : 0);
        var nextY = npc.Y + (request.Direction == Facing.Up ? -1 : request.Direction == Facing.Down ? 1 : 0);
        var attempted = new MapPosition(npc.Definition.Map, (ushort)Math.Clamp(nextX, 0, ushort.MaxValue), (ushort)Math.Clamp(nextY, 0, ushort.MaxValue));
        // This is the commit point: no separate preflight result can reserve
        // this tile after the checks below and before TryMove executes.
        if (!request.AllowScriptedOverlap && _registry.IsOccupied(npc.Definition.Map, attempted.X, attempted.Y, request.ObjectId))
        {
            _active.Remove(token);
            return new(NativeMovementOutcome.BlockedByObject, request, attempted, "Destination is occupied by another source object.");
        }
        if (_world.CurrentMap == npc.Definition.Map && _world.Position.X == attempted.X && _world.Position.Y == attempted.Y)
        {
            _active.Remove(token);
            return new(NativeMovementOutcome.BlockedByPlayer, request, attempted, "Destination is occupied by the player.");
        }
        if (!npc.TryMove(_world, request.Direction))
        {
            _active.Remove(token);
            return new(NativeMovementOutcome.BlockedByTerrain, request, attempted, "Destination is outside the source walkable area.");
        }
        return CommitStep(request, NativeMovementOutcome.Moved, attempted);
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
            _completed.Add(request.Token);
        }
        else _active[request.Token] = next;
        return new(outcome, next, destination, null);
    }

    public bool IsComplete(string executionId, string token)
        => token.StartsWith(executionId + "|", StringComparison.Ordinal) && _completed.Contains(token);

    public bool AreAllComplete(string executionId, IEnumerable<string> tokens)
        => tokens.All(token => IsComplete(executionId, token));

    public bool TryGetActive(string executionId, string token, out NativeMovementRequest request)
    {
        if (token.StartsWith(executionId + "|", StringComparison.Ordinal) && _active.TryGetValue(token, out request))
            return true;
        request = default;
        return false;
    }

    public void Cancel(string executionId,string token)
    {
        if(!TryGetActive(executionId,token,out var request))throw new InvalidOperationException("Invalid movement cancellation token.");
        _active.Remove(token);_programs.Remove(token);_poses.Remove(request.ObjectId);
        _facingLocks.Remove(request.ObjectId);
        _invalidated[token]="Movement request cancelled.";
    }

    public void InvalidateObject(string objectId)
    {
        foreach(var request in _active.Values.Where(r=>r.ObjectId==objectId).ToArray())
        {
            _active.Remove(request.Token);
            if(_programs.Remove(request.Token))_invalidated[request.Token]="Movement actor invalidated: "+objectId;
            _poses.Remove(objectId);_facingLocks.Remove(objectId);
        }
    }

    private WorldMovementResult MoveRegisteredObject(string objectId, Facing direction)
    {
        if (_registry?.Find(objectId) is not { } npc)
            throw new InvalidOperationException($"Object '{objectId}' disappeared during movement.");
        var nextX = npc.X + (direction == Facing.Left ? -1 : direction == Facing.Right ? 1 : 0);
        var nextY = npc.Y + (direction == Facing.Up ? -1 : direction == Facing.Down ? 1 : 0);
        if (nextX < 0 || nextY < 0 || nextX > ushort.MaxValue || nextY > ushort.MaxValue ||
            _registry.IsOccupied(npc.Definition.Map, (ushort)nextX, (ushort)nextY, objectId) ||
            (_world.CurrentMap == npc.Definition.Map && _world.Position.X == nextX && _world.Position.Y == nextY))
            return WorldMovementResult.BlockedByBoundary;
        if (!npc.TryMove(_world, direction)) return WorldMovementResult.BlockedByBoundary;
        return WorldMovementResult.Moved;
    }
}
