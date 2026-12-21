using Emerald.Content;
using Emerald.Core;
using Emerald.World;

namespace Emerald.Application;

public sealed partial class TraversalSession
{
    public NativeBikeKind? MountedBike { get; private set; }
    public int BikeSpeed { get; private set; }
    private bool _bikeStep, _bikeBraking;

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

    private bool CanMountBike() => !IsSurfing && !SurfOwnsInput &&
        BikeTravelRules.AllowsMap(Catalogue.Find(_world.CurrentMap)!) &&
        EffectiveCell(_world.Position.X, _world.Position.Y) is { } cell &&
        BikeTravelRules.AllowsCell(cell, _world.Elevation);

    private bool CanUseBike(ItemId item) => BikeKindOf(item) is not null && GameState.Inventory.Count(item) == 1 &&
        (MountedBike is not null || CanMountBike());

    public bool TryToggleBike(ItemId item)
    {
        if (FieldInputBlocked() || Events is { IsActive: true } or { RequiresNeutralInput: true } ||
            FloorDropAt(_world.Position) is not null || !CanUseBike(item)) return false;
        SetMountedBike(MountedBike is null ? BikeKindOf(item) : null);
        return true;
    }

    private void SetMountedBike(NativeBikeKind? kind)
    {
        MountedBike = kind;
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
        if (GameState.Inventory.Count(BikeItem(mounted)) != 1 || !CanMountBike())
            throw new InvalidDataException("The saved bicycle is not owned or cannot be ridden here.");
        SetMountedBike(kind);
    }
}
