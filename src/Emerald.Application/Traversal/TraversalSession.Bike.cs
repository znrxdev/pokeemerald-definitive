using Emerald.Content;
using Emerald.Core;
using Emerald.World;

namespace Emerald.Application;

public enum AcroWheeliePhase { Grounded, Rising, Raised, Lowering, Hopping }

public sealed partial class TraversalSession
{
    public NativeBikeKind? MountedBike { get; private set; }
    public int BikeSpeed { get; private set; }
    private bool _bikeStep, _bikeBraking;
    private int _acroButtonTicks;
    private int _acroStationaryTicks;
    private long _acroPhaseStart;
    private AcroWheeliePhase _acroPhase;
    private Facing? _acroDirection, _acroPendingTurn;
    private int _acroDirectionTicks, _acroPendingTurnTicks;
    private const int AcroGestureTicks = 4;
    private const int AcroTurnWaitTicks = 6;
    private bool OnBumpySlope => MountedBike == NativeBikeKind.Acro &&
        EffectiveCell(_world.Position.X, _world.Position.Y)?.Behavior == BikeTravelRules.BumpySlope;
    public AcroWheeliePhase AcroPhase => _acroPhase == AcroWheeliePhase.Grounded && OnBumpySlope
        ? AcroWheeliePhase.Raised : _acroPhase;
    public int AcroPhaseTicks => (int)Math.Min(_tick - _acroPhaseStart, int.MaxValue);
    public bool AcroWheelie => AcroPhase != AcroWheeliePhase.Grounded;
    public bool AcroHopping => AcroPhase == AcroWheeliePhase.Hopping;
    public const int AcroHopDelay = 40;
    private WorldTravelMode BikeMode => MountedBike == NativeBikeKind.Acro
        ? AcroHopping ? WorldTravelMode.AcroHop : WorldTravelMode.Acro
        : WorldTravelMode.Cycling;

    public bool IsBikingStep => _bikeStep && _movementPhase is MovementPhase.Walking or MovementPhase.Transition or MovementPhase.LedgeJump;

    public static NativeBikeKind? BikeKindOf(ItemId item) => item switch
    {
        ItemCatalog.MachBike => NativeBikeKind.Mach,
        ItemCatalog.AcroBike => NativeBikeKind.Acro,
        _ => null
    };

    private static ItemId BikeItem(NativeBikeKind kind) => kind switch
    {
        NativeBikeKind.Mach => ItemCatalog.MachBike,
        NativeBikeKind.Acro => ItemCatalog.AcroBike,
        _ => throw new InvalidDataException("Unknown bicycle.")
    };

    private bool CanMountBike(NativeBikeKind? kind = null) => !IsSurfing && !SurfOwnsInput &&
        BikeTravelRules.AllowsMap(Catalogue.Find(_world.CurrentMap)!) &&
        EffectiveCell(_world.Position.X, _world.Position.Y) is { } cell &&
        BikeTravelRules.AllowsCell(cell, _world.Elevation, kind == NativeBikeKind.Acro ? WorldTravelMode.Acro : BikeMode);

    private bool CanUseBike(ItemId item) => BikeKindOf(item) is not null && GameState.Inventory.Count(item) == 1 &&
        (MountedBike is not null || CanMountBike(BikeKindOf(item)));

    public bool TryToggleBike(ItemId item)
    {
        if (FieldInputBlocked() || Events is { IsActive: true } or { RequiresNeutralInput: true } ||
            FloorDropAt(_world.Position) is not null || !CanUseBike(item) ||
            MountedBike is not null && EffectiveCell(_world.Position.X, _world.Position.Y) is { } cell &&
            BikeTravelRules.ProjectTerrain(cell.Behavior) is not null) return false;
        SetMountedBike(MountedBike is null ? BikeKindOf(item) : null);
        return true;
    }

    private void SetMountedBike(NativeBikeKind? kind)
    {
        MountedBike = kind;
        ResetAcroInput();
        ResetBikeMomentum();
        ClearFollowerTrail();
        _signals.Add(new(_tick, _step, kind is null ? "BikeDismounted" : "BikeMounted",
            _world.CurrentMap, _world.Position.X, _world.Position.Y, kind?.ToString() ?? "OnFoot"));
    }

    private void ResetBikeMomentum() => BikeSpeed = 0;

    private void ReconcileBikeMount(bool resetSpeed = false)
    {
        if (MountedBike is not { } mounted) return;
        if (GameState.Inventory.Count(BikeItem(mounted)) != 1 || !CanMountBike())
            SetMountedBike(null);
        else if (resetSpeed)
            ResetBikeMomentum();
    }

    private void ResetAcroInput()
    {
        _acroButtonTicks = 0;
        _acroStationaryTicks = 0;
        SetWheeliePhase(AcroWheeliePhase.Grounded);
        _acroDirection = _acroPendingTurn = null;
        _acroDirectionTicks = _acroPendingTurnTicks = 0;
    }

    private void UpdateAcroTrick(Facing? direction, bool held, bool blocked)
    {
        if (MountedBike != NativeBikeKind.Acro || blocked)
        {
            ResetAcroInput();
            return;
        }
        if (direction != _acroDirection)
        {
            _acroDirection = direction;
            _acroDirectionTicks = 1;
        }
        else if (_acroDirectionTicks <= AcroGestureTicks)
            _acroDirectionTicks++;
        _acroButtonTicks = held ? Math.Min(_acroButtonTicks + 1, AcroGestureTicks + 1) : 0;

        // La entrada se recuerda en marcha, pero la maniobra iniciada termina antes
        // de levantar o bajar la rueda. Solo se carga el salto estando parado.
        if (_remaining > 0)
            return;
        if (_acroPhase == AcroWheeliePhase.Lowering && AcroPhaseTicks >= RunTicks)
            SetWheeliePhase(AcroWheeliePhase.Grounded);
        if (!held)
        {
            _acroStationaryTicks = 0;
            if (OnBumpySlope)
                SetWheeliePhase(AcroWheeliePhase.Raised);
            else if (_acroPhase is AcroWheeliePhase.Raised or AcroWheeliePhase.Rising or AcroWheeliePhase.Hopping)
                SetWheeliePhase(AcroWheeliePhase.Lowering);
            return;
        }
        if (AcroHopping)
            return;
        if (AcroPhase is AcroWheeliePhase.Grounded or AcroWheeliePhase.Lowering)
            SetWheeliePhase(AcroWheeliePhase.Rising);
        else if (_acroPhase == AcroWheeliePhase.Rising && AcroPhaseTicks >= RunTicks)
            SetWheeliePhase(AcroWheeliePhase.Raised);
        _acroStationaryTicks = direction is null ? _acroStationaryTicks + 1 : 0;
        if (_acroStationaryTicks >= AcroHopDelay)
            SetWheeliePhase(AcroWheeliePhase.Hopping);
    }

    private void SetWheeliePhase(AcroWheeliePhase phase)
    {
        if (_acroPhase == phase)
            return;
        _acroPhase = phase;
        _acroPhaseStart = _tick;
    }

    private void BeginAcroJump()
    {
        _acroStationaryTicks = 0;
        SetWheeliePhase(AcroWheeliePhase.Grounded);
        PlayAcroHop();
    }

    private void PlayAcroHop() => Events?.Sounds?.Play("acro-hop-" + _tick, "SE_BIKE_HOP");

    private void HopInPlace()
    {
        _from = _to = _world.Position;
        _movementPhase = MovementPhase.AcroStandingHop;
        _duration = _remaining = SourceMovementRules.NormalJumpTicks;
        _outcome = "AcroStandingHop";
        PlayAcroHop();
    }

    private bool IsAcroJump(Facing direction, bool held) => MountedBike == NativeBikeKind.Acro && held &&
        !OnBumpySlope && _acroButtonTicks is > 0 and <= AcroGestureTicks && _acroDirection == direction &&
        _acroDirectionTicks <= AcroGestureTicks && direction != _world.Facing;

    private Facing? AcroTurnInput(Facing? held, bool runHeld)
    {
        if (MountedBike != NativeBikeKind.Acro || held == _world.Facing || AcroHopping)
        {
            _acroPendingTurn = null;
            return held;
        }
        if (held is { } direction && direction != _acroPendingTurn)
        {
            _acroPendingTurn = direction;
            _acroPendingTurnTicks = 0;
        }
        if (_acroPendingTurn is not { } turn)
            return null;

        // La dirección queda pendiente mientras ambas entradas pueden formar un salto.
        if (!IsAcroJump(turn, runHeld) && ++_acroPendingTurnTicks <= AcroTurnWaitTicks)
            return null;
        _acroPendingTurn = null;
        return turn;
    }

    private int BikeStepTicks()
    {
        if (MountedBike == NativeBikeKind.Acro)
        {
            BikeSpeed = 1;
            return AcroHopping ? SourceMovementRules.NormalJumpTicks : RunTicks;
        }
        if (!_bikeBraking) BikeSpeed = Math.Min(3, BikeSpeed + 1);
        return BikeSpeed switch { 3 => 4, 2 => RunTicks, _ => WalkTicks };
    }

    private bool TryBrakeBike()
    {
        if (AcroHopping)
        {
            ResetBikeMomentum();
            HopInPlace();
            return true;
        }
        if (MountedBike != NativeBikeKind.Mach || BikeSpeed <= 1)
        {
            ResetBikeMomentum();
            return false;
        }
        BikeSpeed--;
        _bikeBraking = true;
        try { return TryCommand(_world.Facing); }
        finally { _bikeBraking = false; }
    }

    internal bool CanContinueBikeCrossing(Facing? held, NativeBikeKind? required, int minimumSpeed, bool continuous = true) =>
        MountedBike is not null && (required is null || MountedBike == required) && BikeSpeed >= minimumSpeed &&
        BikeSpeed > 0 && (!continuous || held == _world.Facing) && !_bikeBraking;

    private void RestoreMountedBike(NativeBikeKind? kind)
    {
        if (kind is not { } mounted) return;
        if (GameState.Inventory.Count(BikeItem(mounted)) != 1 || !CanMountBike(mounted))
            throw new InvalidDataException("The saved bicycle is not owned or cannot be ridden here.");
        SetMountedBike(kind);
    }
}
