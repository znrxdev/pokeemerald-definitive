using Emerald.World;
using MapPosition = Emerald.World.MapPosition;

namespace Emerald.Application;

public sealed partial class TraversalSession
{
    private enum MovementPhase
    {
        Idle,
        Turning,
        Walking,
        Blocked,
        Transition,
        LedgeJump,
        AcroSideHop,
        AcroTurnJump,
        AcroStandingHop,
        SurfMount,
        SurfDismount
    }

    public const int WalkTicks = 16;
    public const int TurnTicks = 4;
    public const int LedgeJumpTicks = 32;
    public const int RunTicks = 8;

    private const string RunningShoesFlag = "FLAG_SYS_B_DASH";
    private MovementPhase _movementPhase;
    private string _outcome = "Ready";
    private int _remaining, _duration, _completed;
    private long _step;
    private MapPosition _from, _to, _fromBeforeStep;

    public bool IsRunningStep => !IsSurfing && !_bikeStep && _duration == RunTicks &&
        _movementPhase is MovementPhase.Walking or MovementPhase.Transition;

    /// <summary>Accepts a field direction. A turn or a blocked step still consumes its field animation.</summary>
    public bool TryCommand(Facing direction, bool runHeld = false)
    {
        if (FieldInputBlocked() || !Enum.IsDefined(direction) || Events is { IsActive: true } or { RequiresNeutralInput: true })
            return false;

        if (TryBeginFloorDrop(direction, runHeld))
            return true;
        var position = _world.Position;
        _from = position;
        _to = position;
        _fromBeforeStep = position;
        _bikeStep = false;
        bool acroJump = IsAcroJump(direction, runHeld);
        bool sideHop = acroJump && BikeTravelRules.IsPerpendicular(_world.Facing, direction);
        if (acroJump && direction == TerrainRules.Opposite(_world.Facing))
        {
            ResetBikeMomentum();
            BeginAcroJump();
            _movementPhase = MovementPhase.AcroTurnJump;
            _duration = _remaining = SourceMovementRules.NormalJumpTicks;
            _outcome = "AcroTurnJump";
            _signals.Add(new(_tick, _step, "AcroTurnJump", position.Map, position.X, position.Y, direction.ToString()));
            return true;
        }
        if (direction != _world.Facing && !sideHop)
        {
            if (MountedBike == Emerald.Content.NativeBikeKind.Acro && EffectiveCell(position.X, position.Y) is { } rail &&
                !BikeTravelRules.CanFaceOnRail(rail.Behavior, direction))
            {
                if (AcroHopping)
                    HopInPlace();
                return AcroHopping;
            }
            ResetBikeMomentum();
            _world.Face(direction);
            if (AcroHopping)
            {
                HopInPlace();
                return true;
            }
            _movementPhase = MovementPhase.Turning;
            _duration = TurnTicks;
            _remaining = _duration;
            _outcome = "TurnOnly";
            _signals.Add(new(_tick, _step, "Turn", position.Map, position.X, position.Y, direction.ToString()));
            return true;
        }

        var map = Catalogue.Find(position.Map)!;
        if (!sideHop && _warpResources is not null && WorldWarpResolver.ArrowDirection(map.Cell(position.X, position.Y)!.Behavior) == direction)
        {
            if (HasCoordinateCandidate())
            {
                WarpSignal("WarpBlockedByCoordinateEvent", "Source step script has priority");
                return false;
            }
            _warpRollback = position;
            BeginWarp();
            return true;
        }

        bool surfing = IsSurfing;
        bool biking = MountedBike is not null;
        bool running = !biking && !surfing && runHeld && _world.HasFlag(RunningShoesFlag) &&
            _world.EffectiveCell(position.Map, position.X, position.Y) is { } current &&
            TerrainRules.AllowsRunning(current.Behavior, _world.Elevation);
        var mode = sideHop ? WorldTravelMode.AcroSideHop : surfing ? WorldTravelMode.Surfing : biking ? BikeMode : WorldTravelMode.Walking;
        var result = _world.Move(direction, mode);
        if (result == WorldMovementResult.BlockedByBoundary)
        {
            ResetBikeMomentum();
            if (AcroHopping)
                PlayAcroHop();
            _outcome = _world.LastMovementBlockReason.ToString();
            _movementPhase = MovementPhase.Blocked;
            _duration = AcroHopping ? SourceMovementRules.NormalJumpTicks : TurnTicks;
            _remaining = _duration;
            _signals.Add(new(_tick, _step, "Blocked", position.Map, position.X, position.Y, _outcome));

            var (dx, dy) = direction switch
            {
                Facing.Left => (-1, 0),
                Facing.Right => (1, 0),
                Facing.Up => (0, -1),
                _ => (0, 1)
            };
            int x = position.X + dx;
            int y = position.Y + dy;
            foreach (var warp in map.Warps.Where(warp => warp.X == x && warp.Y == y))
                _signals.Add(new(_tick, _step, "WarpRecognized", position.Map, x, y,
                    $"{warp.DestinationMap}:{warp.DestinationWarpId}; interior lifecycle NOT_RUN"));
            return true;
        }

        _outcome = result.ToString();
        _bikeStep = biking;
        _to = _world.Position;
        if (FloorDropAt(position) is null)
            _floorDropRollback = position;
        _floorDropFailedAt = null;
        _step++;
        _movementPhase = result switch
        {
            WorldMovementResult.Warped => MovementPhase.Transition,
            WorldMovementResult.JumpedLedge => MovementPhase.LedgeJump,
            WorldMovementResult.AcroSideHop => MovementPhase.AcroSideHop,
            _ => MovementPhase.Walking
        };
        if (surfing && !IsSurfing)
        {
            _movementPhase = MovementPhase.SurfDismount;
            _world.SaveMusic("MUS_DUMMY");
            Events?.Sounds?.Music("surf-dismount-" + _step, _world.DefaultMusic, "BGM_FADE_TO_DEFAULT");
        }
        int bikeTicks = biking ? BikeStepTicks() : 0;
        _duration = _movementPhase switch
        {
            MovementPhase.SurfDismount => SourceSurfRules.JumpTicks,
            MovementPhase.LedgeJump => LedgeJumpTicks,
            MovementPhase.AcroSideHop => WalkTicks,
            _ when surfing => SourceSurfRules.StepTicks,
            _ when biking => bikeTicks,
            _ when running => RunTicks,
            _ => WalkTicks
        };
        _remaining = _duration;

        if (_followerPersonality.HasValue)
            StartFollowerStep();
        if (sideHop)
            BeginAcroJump();
        else if (AcroHopping || result == WorldMovementResult.JumpedLedge && AcroWheelie)
            PlayAcroHop();
        else if (result == WorldMovementResult.JumpedLedge)
            Events?.Sounds?.Play("ledge-" + _step, "SE_LEDGE");
        _signals.Add(new(_tick, _step, "StepStarted", _to.Map, _to.X, _to.Y, _outcome));
        if (result == WorldMovementResult.Warped)
            EnterMap();
        return true;
    }

    private void FinishMovementPhase(Facing? held, bool runHeld)
    {
        bool enteredCell = _movementPhase is MovementPhase.Walking or MovementPhase.Transition or
            MovementPhase.LedgeJump or MovementPhase.AcroSideHop or MovementPhase.SurfMount or MovementPhase.SurfDismount;
        bool surfTransfer = _movementPhase is MovementPhase.SurfMount or MovementPhase.SurfDismount;
        if (enteredCell)
        {
            _completed++;
            if (_followerPersonality.HasValue)
                FinishFollowerStep();
            RecordTelevisionStep();
            RecordIncomingCallStep();
            if (IsCampaign) GameState.DayCare.CountStep();
            _signals.Add(new(_tick, _step, "PositionEntered", _to.Map, _to.X, _to.Y, "Completed logical step"));
            if (_movementPhase == MovementPhase.Transition)
                _signals.Add(new(_tick, _step, "MapTransitioned", _to.Map, _to.X, _to.Y,
                    "Imported edge connection; once per completed step"));

            foreach (var trigger in Catalogue.Find(_to.Map)!.CoordEvents)
                if (MatchesCoordinateTrigger(trigger, _to))
                    _signals.Add(new(_tick, _step, "CoordTriggerRecognized", _to.Map, _to.X, _to.Y,
                        $"{trigger.Index}:{trigger.Script}; {trigger.Variable}={trigger.Value}; executor NOT_RUN"));
        }
        if (_movementPhase == MovementPhase.SurfMount)
        {
            _signals.Add(new(_tick, _step, "SurfFieldEffectCompleted", _world.CurrentMap,
                _world.Position.X, _world.Position.Y, _surfAction!.Owner));
            _surfAction = null;
        }

        bool lostMomentum = _movementPhase == MovementPhase.Blocked;
        bool fastStep = IsRunningStep;
        _movementPhase = MovementPhase.Idle;
        _bikeStep = false;
        _from = _world.Position;
        _to = _from;
        _checkpoints.Add(Snapshot);
        if ((enteredCell || lostMomentum) && FloorDropAt(_world.Position) is not null)
        {
            TryBeginFloorDrop(enteredCell ? held : null, fastStep && runHeld);
            return;
        }
        if (!enteredCell || TryTrainerSight())
            return;

        // Coordinate events have priority over an automatic warp on the same tile.
        Events?.PositionEntered(_step);
        bool coordinateCandidate = HasCoordinateCandidate();
        var position = _world.Position;
        var map = Catalogue.Find(position.Map)!;
        if (_warpResources is not null && !coordinateCandidate &&
            WorldWarpResolver.ActivatesOnEntry(map.Cell(position.X, position.Y)!.Behavior) &&
            WorldWarpResolver.Find(map, position.X, position.Y, _world.Elevation) >= 0)
        {
            _warpRollback = _fromBeforeStep;
            BeginWarp();
        }
        if (AdvanceRepelOnCompletedStep(coordinateCandidate))
            return;

        if (!surfTransfer)
            TryWildOnCompletedStep(coordinateCandidate);
    }

    private bool HasCoordinateCandidate() =>
        Catalogue.Find(_world.CurrentMap)!.CoordEvents.Any(trigger => MatchesCoordinateTrigger(trigger, _world.Position));

    private bool MatchesCoordinateTrigger(WorldCoordEvent trigger, MapPosition position) =>
        trigger.X == position.X && trigger.Y == position.Y &&
        (trigger.Elevation == 0 || trigger.Elevation == _world.Elevation) &&
        _world.GetVar(trigger.Variable) == trigger.Value;
}
