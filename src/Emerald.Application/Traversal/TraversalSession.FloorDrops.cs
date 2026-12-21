using Emerald.Content;
using Emerald.World;
using MapPosition = Emerald.World.MapPosition;

namespace Emerald.Application;

public sealed partial class TraversalSession
{
    private MapPosition? _floorDropRollback;
    private MapPosition? _floorDropFailedAt;

    private NativeFloorDrop? FloorDropAt(MapPosition position) =>
        position == _floorDropFailedAt ? null : Catalogue.Find(position.Map)?.FloorDrops.SingleOrDefault(drop =>
            drop.At.X == position.X && drop.At.Y == position.Y);

    private bool TryBeginFloorDrop(Facing? held, bool runHeld)
    {
        if (_warpResources is null || Events?.IsActive == true ||
            FloorDropAt(_world.Position) is not { } drop)
            return false;

        var source = _world.Position;
        if (SatisfiesFloorCrossing(drop.EffectiveCrossing, held, runHeld)) return false;

        var resolution = WorldWarpResolver.ResolveScripted(Catalogue, source, drop.Map,
            (ushort)drop.Arrival.X, (ushort)drop.Arrival.Y, allowDoorExit: false);
        _warpRollback = _floorDropRollback ?? source;
        _floorDropRollback = null;
        PrepareWarp(resolution, floorDrop: true);
        WarpSignal("FloorDrop", resolution.Reason);
        return true;
    }

    private bool SatisfiesFloorCrossing(NativeFloorCrossing? crossing, Facing? held, bool runHeld)
    {
        if (crossing is null || IsSurfing || (crossing.Continuous && held != _world.Facing))
            return false;
        if (crossing.Mode == NativeCrossingMode.Cycling)
            return CanContinueBikeCrossing(held, crossing.Bike, crossing.MinimumSpeed, crossing.Continuous);
        if (MountedBike is not null) return false;

        var position = _world.Position;
        bool running = runHeld && _world.HasFlag(RunningShoesFlag) &&
            _world.EffectiveCell(position.Map, position.X, position.Y) is { } cell &&
            TerrainRules.AllowsRunning(cell.Behavior, _world.Elevation);
        return crossing.Mode switch
        {
            NativeCrossingMode.Running => running,
            NativeCrossingMode.Walking => !running,
            _ => false
        };
    }
}
