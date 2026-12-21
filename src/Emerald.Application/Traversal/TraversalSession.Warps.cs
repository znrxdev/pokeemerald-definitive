using System.Text.Json;
using Emerald.World;
using MapPosition = Emerald.World.MapPosition;

namespace Emerald.Application;

public sealed partial class TraversalSession
{
    private enum WarpPhase
    {
        Idle,
        OpeningDoor,
        Preparing,
        CollapsingFloor,
        LandingFromFloor,
        Revealing,
        RevealingDoor,
        ClosingDoor,
        Recovering
    }

    private const int WarpTransitionTicks = 6;
    private const int FloorCollapseTicks = 24;
    private const int FloorLandingTicks = 24;
    private const int DoorAnimationTicks = 20;
    private const string WarpCommitted = "Committed";
    private readonly Func<WorldMap, WarpResourceStatus>? _warpResources;
    private readonly SourceDoorCatalog? _doors;
    private WarpPhase _warpPhase;
    private string _warpResult = "Ready";
    private int _warpTicks;
    private long _warpSequence;
    private bool _warpNeutral;
    private ResolvedWorldWarp? _pendingWarp;
    private MapPosition _warpRollback;
    private string? _warpDoorOwner;
    private string? _scriptWarpOwner, _scriptWarpCompleted, _scriptWarpFailure;
    private Facing? _authoredTransferFacing;

    public WarpTransitionSnapshot WarpSnapshot => new(_warpPhase.ToString(), _warpTicks > 0,
        _warpNeutral, _warpSequence, _warpResult, _pendingWarp);

    public FloorDropAnimation? FloorDropPresentation => _warpPhase switch
    {
        WarpPhase.CollapsingFloor => new(FloorDropStage.Collapse, FloorCollapseTicks - _warpTicks, FloorCollapseTicks),
        WarpPhase.LandingFromFloor => new(FloorDropStage.Landing, FloorLandingTicks - _warpTicks, FloorLandingTicks),
        _ => null
    };

    private void WarpSignal(string kind, string detail) =>
        _signals.Add(new(_tick, _step, kind, _world.CurrentMap, _world.Position.X, _world.Position.Y, detail));

    private EventCommandResult BeginSecondaryAccess(MapPosition target)
    {
        var resolution = WorldWarpResolver.ResolveScripted(Catalogue, _world.Position,
            target.Map, target.X, target.Y, allowDoorExit: false);
        if (!resolution.Accepted) return new(false, resolution.Reason);
        _warpRollback = _world.Position;
        PrepareWarp(resolution);
        return new(true, "SecondaryAccess");
    }

    private void BeginWarp()
    {
        if (_warpTicks > 0 || Events?.IsActive == true)
            return;
        var resolution = _world.ResolveWarp();
        if (!resolution.BlockedByProgression) PrepareWarp(resolution);
    }

    private void PrepareWarp(WarpResolution resolution, bool floorDrop = false)
    {
        ResetBikeMomentum();
        ClearFollowerTrail();
        _pendingWarp = resolution.Warp;
        _warpSequence++;
        _warpPhase = WarpPhase.Preparing;
        _warpResult = resolution.Reason;
        _warpTicks = WarpTransitionTicks;
        if (resolution.Accepted && floorDrop)
        {
            _warpPhase = WarpPhase.CollapsingFloor;
            _warpTicks = FloorCollapseTicks;
            Events?.Sounds?.Play("warp-" + _warpSequence, "SE_FALL");
        }
        else if (resolution.Accepted && FindAnimatedWarpDoor(_world.Position) is { } definition)
        {
            _warpDoorOwner = "warp-door-" + _warpSequence;
            Events!.Doors!.Start(_warpDoorOwner, _world.Position.X, _world.Position.Y, true);
            Events.Sounds?.Play(_warpDoorOwner, definition.Sound);
            _warpPhase = WarpPhase.OpeningDoor;
            _warpTicks = DoorAnimationTicks;
            WarpSignal("DoorOpening", _warpDoorOwner);
        }
        else if (resolution.Accepted)
        {
            Events?.Sounds?.Play("warp-" + _warpSequence, "SE_EXIT");
        }
        WarpSignal("WarpPreparing", resolution.Reason);
    }

    private SourceDoorDefinition? FindAnimatedWarpDoor(MapPosition position)
    {
        var map = Catalogue.Find(position.Map);
        var cell = map?.Cell(position.X, position.Y);
        if (Events?.Doors is null || _doors is null || cell?.Behavior != WorldWarpResolver.AnimatedDoorBehavior)
            return null;

        return _doors.Definitions.SingleOrDefault(definition => definition.MetatileId == cell.MetatileId &&
            map!.OriginalLayoutJson.Contains(definition.Tileset, StringComparison.Ordinal));
    }

    private void AdvanceWarp()
    {
        if (_warpPhase is WarpPhase.OpeningDoor or WarpPhase.ClosingDoor)
            Events!.Doors!.AdvanceClock(_warpDoorOwner!, _tick);
        if (--_warpTicks > 0)
            return;

        switch (_warpPhase)
        {
            case WarpPhase.OpeningDoor:
                _warpPhase = WarpPhase.Preparing;
                _warpTicks = WarpTransitionTicks;
                break;
            case WarpPhase.CollapsingFloor:
            case WarpPhase.Preparing:
                FinishWarpPreparation();
                break;
            case WarpPhase.RevealingDoor:
                _warpPhase = WarpPhase.ClosingDoor;
                _warpTicks = DoorAnimationTicks;
                WarpSignal("DoorClosing", _warpDoorOwner!);
                break;
            default:
                ReleaseWarpControl();
                break;
        }
    }

    private bool TryCommitPendingWarp(out string reason)
    {
        reason = _warpResult;
        if (_pendingWarp is not { } warp)
            return false;

        try
        {
            _lifecycle?.ValidateEntry(warp.DestinationMap);
            var target = Catalogue.Find(warp.DestinationMap)!;
            var resources = _warpResources!(target);
            reason = resources.Reason;
            if (!resources.Ready)
                return false;

            NativeObjectRegistry.ValidateDefinitions(target.Objects.Select(actor => new SourceObjectEvent(
                target.Id, actor.LocalId, actor.GraphicsId, actor.X, actor.Y, Facing.Down, actor.MovementType,
                ScriptFor(actor), "", "", actor.Flag)));
            return _world.TryCommitWarp(warp, out reason);
        }
        catch (Exception error)
        {
            reason = $"ResourceLoadFailed:{error.GetType().Name}:{error.Message}";
            return false;
        }
    }

    private void FinishWarpPreparation()
    {
        bool floorDrop = _warpPhase == WarpPhase.CollapsingFloor;
        if (TryCommitPendingWarp(out string reason))
        {
            ClearWarpDoor();
            if (_authoredTransferFacing is not { } authoredFacing)
                _world.SetPlayerHidden(false);
            else
                _world.Face(authoredFacing);
            EnterMap();
            _from = _world.Position;
            _to = _from;
            _warpResult = WarpCommitted;
            if (_authoredTransferFacing is not null)
            {
                ReleaseWarpControl();
                return;
            }
            _warpPhase = WarpPhase.Revealing;
            WarpSignal("WarpCommitted", JsonSerializer.Serialize(_pendingWarp));
            if (floorDrop)
            {
                _warpPhase = WarpPhase.LandingFromFloor;
                _warpTicks = FloorLandingTicks;
                return;
            }
            var arrival = _pendingWarp!;
            if ((_scriptWarpOwner is null || arrival.SpawnPolicy == "OriginalScriptDoorForcedStepDown") &&
                FindAnimatedWarpDoor(arrival.WarpPosition) is not null)
            {
                var door = arrival.WarpPosition;
                _warpDoorOwner = "warp-door-" + _warpSequence;
                Events!.Doors!.Start(_warpDoorOwner, door.X, door.Y, false);
                _warpPhase = WarpPhase.RevealingDoor;
            }
        }
        else
        {
            // A save from before floor-drop authoring can start on the new trap.
            // If no earlier safe step exists, allow leaving that cell after a failed transfer.
            if (_warpRollback == _world.Position && FloorDropAt(_world.Position) is not null)
                _floorDropFailedAt = _world.Position;
            _world.SetPosition(_warpRollback.Map, _warpRollback.X, _warpRollback.Y);
            _from = _world.Position;
            _to = _from;
            _warpResult = reason;
            _warpPhase = WarpPhase.Recovering;
            WarpSignal("WarpRejected", reason);
        }
        _warpTicks = WarpTransitionTicks;
    }

    private void ClearWarpDoor()
    {
        if (_warpDoorOwner is not { } owner)
            return;
        Events?.Doors?.ClearExecution(owner);
        _warpDoorOwner = null;
    }

    private void ReleaseWarpControl()
    {
        ClearWarpDoor();
        // Wait for neutral input so holding a direction cannot enter the same warp twice.
        _warpPhase = WarpPhase.Idle;
        _warpNeutral = true;
        _movementPhase = MovementPhase.Idle;
        if (_scriptWarpOwner is { } owner)
        {
            if (_warpResult == WarpCommitted)
                _scriptWarpCompleted = owner;
            else
                _scriptWarpFailure = _warpResult;
            _scriptWarpOwner = null;
        }
        _authoredTransferFacing = null;
        WarpSignal("WarpControlReleased", _warpResult);
        _checkpoints.Add(Snapshot);
    }

    public void Request(string execution, string destination, ushort x, ushort y, bool silent)
    {
        if (_warpTicks > 0 || _scriptWarpOwner is not null || _scriptWarpCompleted is not null || _scriptWarpFailure is not null)
            throw new InvalidOperationException("Warp request already owned.");
        if (Events?.Snapshot.ExecutionId != execution || !Events.IsActive || Events.MovementPoses.Any(p => p.ElapsedTicks < p.DurationTicks))
            throw new InvalidOperationException("Stale or moving event warp owner.");

        var resolution = WorldWarpResolver.ResolveScripted(Catalogue, _world.Position, destination, x, y, allowDoorExit: !silent);
        if (!resolution.Accepted)
            throw new InvalidOperationException(resolution.Reason);

        ClearFollowerTrail();
        _scriptWarpOwner = execution;
        _pendingWarp = resolution.Warp;
        _warpRollback = _world.Position;
        _warpSequence++;
        _warpPhase = WarpPhase.Preparing;
        _warpResult = resolution.Reason;
        _warpTicks = WarpTransitionTicks;
        WarpSignal("ScriptWarpRequested", $"{execution}; silent={silent}; {destination}({x},{y})");
    }

    public void RequestTransfer(string execution, string destination, ushort x, ushort y, Facing facing)
    {
        var map = Catalogue.Find(destination);
        if (destination == _world.CurrentMap || map?.Cell(x, y) is not { Collision: 0 } cell ||
            !TerrainRules.SupportsWalking(cell) || map.Warps.Any(warp => warp.X == x && warp.Y == y))
            throw new InvalidOperationException("Transfer requires a safe destination outside a doorway on another map.");
        Request(execution, destination, x, y, silent: true);
        _authoredTransferFacing = facing;
    }

    public bool Complete(string execution)
    {
        if (_scriptWarpFailure is { } failure)
        {
            _scriptWarpFailure = null;
            throw new InvalidOperationException("Script warp rejected: " + failure);
        }
        if (_scriptWarpCompleted == execution)
        {
            _scriptWarpCompleted = null;
            return true;
        }
        if (_scriptWarpOwner == execution)
            return false;
        throw new InvalidOperationException("No matching warp continuation.");
    }

    public void Cancel(string execution)
    {
        if (_scriptWarpOwner == execution)
        {
            _scriptWarpOwner = null;
            _authoredTransferFacing = null;
            _warpTicks = 0;
            _pendingWarp = null;
            _warpPhase = WarpPhase.Idle;
        }
        if (_scriptWarpCompleted == execution)
            _scriptWarpCompleted = null;
        _scriptWarpFailure = null;
    }
}
