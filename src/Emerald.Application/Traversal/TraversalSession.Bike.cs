using Emerald.Content;
using Emerald.Core;
using Emerald.World;

namespace Emerald.Application;

public sealed partial class TraversalSession
{
    public NativeBikeKind? MountedBike { get; private set; }
    public int BikeSpeed { get; private set; }
    private bool _bikeStep, _bikeBraking;
    private int _acroTrickTicks;
    private Facing? _acroDirection, _acroPendingTurn;
    private int _acroDirectionTicks, _acroPendingTurnTicks;
    private const int AcroGestureTicks = 4;
    private const int AcroTurnWaitTicks = 6;
    public bool AcroWheelie => MountedBike == NativeBikeKind.Acro &&
        (_acroTrickTicks > 0 || EffectiveCell(_world.Position.X, _world.Position.Y)?.Behavior == BikeTravelRules.BumpySlope);
    public bool AcroHopping => _acroTrickTicks >= AcroHopDelay;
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
        _acroTrickTicks = 0;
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
        if (!held)
            _acroTrickTicks = 0;
        else if (_acroTrickTicks < AcroHopDelay)
            _acroTrickTicks++;
    }

    private bool IsAcroJump(Facing direction, bool held) => MountedBike == NativeBikeKind.Acro && held &&
        _acroTrickTicks is > 0 and <= AcroGestureTicks && _acroDirection == direction &&
        _acroDirectionTicks <= AcroGestureTicks && direction != _world.Facing;

    private Facing? AcroTurnInput(Facing? held, bool runHeld)
    {
        if (MountedBike != NativeBikeKind.Acro || held == _world.Facing)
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
            return RunTicks;
        }
        if (!_bikeBraking) BikeSpeed = Math.Min(3, BikeSpeed + 1);
        return BikeSpeed switch { 3 => 4, 2 => RunTicks, _ => WalkTicks };
    }

    private bool TryBrakeBike()
    {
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
