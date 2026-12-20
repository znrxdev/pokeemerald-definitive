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
        bool fastCrossing = drop.AllowRunningCrossing && runHeld && held == _world.Facing &&
            _world.HasFlag(RunningShoesFlag) && !IsSurfing &&
            _world.EffectiveCell(source.Map, source.X, source.Y) is { } cell &&
            TerrainRules.AllowsRunning(cell.Behavior, _world.Elevation);
        if (fastCrossing) return false;

        var resolution = WorldWarpResolver.ResolveScripted(Catalogue, source, drop.Map,
            (ushort)drop.Arrival.X, (ushort)drop.Arrival.Y, allowDoorExit: false);
        _warpRollback = _floorDropRollback ?? source;
        _floorDropRollback = null;
        PrepareWarp(resolution, floorDrop: true);
        WarpSignal("FloorDrop", resolution.Reason);
        return true;
    }
}
