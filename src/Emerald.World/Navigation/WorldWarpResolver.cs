using System.Text.Json;

namespace Emerald.World;

public sealed record ResolvedWorldWarp(MapPosition Source, int SourceWarpId, string DestinationMap,
    int DestinationWarpId, MapPosition WarpPosition, MapPosition ArrivalPosition, Facing Facing,
    byte Elevation, string SpawnPolicy);

public sealed record WarpResolution(ResolvedWorldWarp? Warp, string Reason)
{
    public bool Accepted => Warp is not null;
    public bool BlockedByProgression => Reason == WorldWarpResolver.ProgressionBlockedReason;
}

public static class WorldWarpResolver
{
    public const int AnimatedDoorBehavior = 0x69;
    private const int DoorBehavior = 0x60;
    private const int PortalBehavior = 0x61;
    internal const string ProgressionBlockedReason = "WarpConditionUnmet";

    public static WarpResolution ResolveScripted(IWorldMapData maps, MapPosition source, string destinationMap, ushort x, ushort y,
        bool allowDoorExit = true)
    {
        var origin = maps.Find(source.Map);
        if (origin?.Cell(source.X, source.Y) is not { } originCell)
            return new(null, "ScriptWarpSourceInvalid");
        var destination = maps.Find(destinationMap);
        if (destination?.Cell(x, y) is not { } cell)
            return new(null, "ScriptWarpDestinationInvalid");
        if (!LayoutMatches(destination))
            return new(null, "DestinationLayoutMismatch");
        var point = new MapPosition(destinationMap, x, y);
        var arrival = point;
        string policy = "OriginalScriptCoordinates";
        if (allowDoorExit && cell.Behavior is DoorBehavior or AnimatedDoorBehavior)
        {
            var exit = DoorExit(destination, cell);
            if (exit.Error is { } error)
                return new(null, error);
            arrival = exit.Arrival;
            policy = "OriginalScriptDoorForcedStepDown";
        }
        else if (cell.Collision != 0 || !(TerrainRules.SupportsWalking(cell) || IsSupported(cell.Behavior)))
            return new(null, "ScriptWarpArrivalTerrainBlocked");
        return new(new(source, Find(origin, source.X, source.Y, originCell.Elevation), destinationMap, -1,
            point, arrival, Facing.Down, destination.Cell(arrival.X, arrival.Y)!.Elevation, policy), "Resolved");
    }
    public static bool IsSupported(int behavior) => behavior is >= DoorBehavior and <= 0x65 or AnimatedDoorBehavior;
    public static bool ActivatesOnEntry(int behavior) => behavior is DoorBehavior or PortalBehavior or AnimatedDoorBehavior;
    public static Facing? ArrowDirection(int behavior) => behavior switch
    {
        0x62 => Facing.Right,
        0x63 => Facing.Left,
        0x64 => Facing.Up,
        0x65 => Facing.Down,
        _ => null
    };

    public static int Find(WorldMap map, int x, int y, byte elevation)
    {
        for (int i = 0; i < map.Warps.Count; i++)
        {
            var warp = map.Warps[i];
            if (warp.X != x || warp.Y != y)
                continue;
            if (warp.AuthoredElevation is { } authored)
            {
                if (authored is 0 or 15 || authored == elevation)
                    return i;
                continue;
            }
            using var json = JsonDocument.Parse(warp.RawJson);
            int sourceElevation = json.RootElement.GetProperty("elevation").GetInt32();
            if (sourceElevation == 0 || sourceElevation == elevation)
                return i;
        }
        return -1;
    }

    public static WarpResolution Resolve(IWorldMapData maps, MapPosition source, byte elevation, Facing entryFacing, MapPosition? dynamicWarp = null)
        => Resolve(maps, source, elevation, entryFacing, dynamicWarp, null);

    internal static WarpResolution Resolve(IWorldMapData maps, MapPosition source, byte elevation, Facing entryFacing,
        MapPosition? dynamicWarp, Func<string, int>? readVariable)
    {
        WarpResolution Reject(string reason) => new(null, reason);
        var origin = maps.Find(source.Map);
        if (origin?.Cell(source.X, source.Y) is not { } originCell)
            return Reject("SourceMapOrCellMissing");
        int index = Find(origin, source.X, source.Y, elevation);
        if (index < 0)
            return Reject("SourceWarpMissingOrElevationMismatch");
        if (!IsSupported(originCell.Behavior))
            return Reject("SourceWarpBehaviorUnsupported");
        var sourceWarp = origin.Warps[index];
        if (sourceWarp.Condition is { } requirement &&
            (readVariable is null || readVariable(requirement.Variable) != requirement.Value))
            return Reject(ProgressionBlockedReason);
        bool dynamic = sourceWarp.DestinationMap == "MAP_DYNAMIC" && sourceWarp.DestinationWarpId == 0x7F;
        if (dynamic && dynamicWarp is null)
            return Reject("DynamicWarpUnset");
        var destination = maps.Find(dynamic ? dynamicWarp!.Value.Map : sourceWarp.DestinationMap);
        if (destination is null)
            return Reject("DestinationMapMissing:" + sourceWarp.DestinationMap);
        try
        {
            if (!LayoutMatches(destination))
                return Reject("DestinationLayoutMismatch");
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return Reject("DestinationLayoutMissing");
        }
        if (dynamic)
        {
            var point = dynamicWarp!.Value;
            if (destination.Cell(point.X, point.Y) is not { } dynamicCell)
                return Reject("DynamicCoordinatesInvalid");
            if (dynamicCell.Collision != 0 || !TerrainRules.SupportsWalking(dynamicCell))
                return Reject("DynamicArrivalTerrainBlocked");
            return new(new(source, index, destination.Id, -1, point, point, entryFacing, dynamicCell.Elevation, "OriginalSetDynamicWarpCoordinates"), "Resolved");
        }
        int id = sourceWarp.DestinationWarpId;
        if (id < 0 || id >= destination.Warps.Count)
            return Reject("DestinationWarpIdInvalid");
        var target = destination.Warps[id];
        if (destination.Cell(target.X, target.Y) is not { } cell)
            return Reject("DestinationCoordinatesInvalid");
        if (!IsSupported(cell.Behavior))
            return Reject("DestinationWarpBehaviorUnsupported");
        if (cell.Collision != 0 && cell.Behavior != AnimatedDoorBehavior)
            return Reject("DestinationCollision");
        var warpPosition = new MapPosition(destination.Id, checked((ushort)target.X), checked((ushort)target.Y));
        Facing facing = ArrowDirection(cell.Behavior) is { } arrow ? TerrainRules.Opposite(arrow)
            : cell.Behavior == PortalBehavior ? entryFacing : Facing.Down;
        var arrival = warpPosition;
        string policy = destination.AuthoredPackageId is null ? "OriginalWarpCell" : "AuthoredPortal";
        // Las puertas originales fuerzan un paso de salida; las flechas y escaleras conservan la celda del warp.
        if (cell.Behavior is DoorBehavior or AnimatedDoorBehavior)
        {
            var exit = DoorExit(destination, cell);
            if (exit.Error is { } error)
                return Reject(error);
            arrival = exit.Arrival;
            policy = "OriginalDoorForcedStepDown";
        }
        byte arrivalElevation = destination.Cell(arrival.X, arrival.Y)!.Elevation;
        return new(new(source, index, destination.Id, id, warpPosition, arrival, facing, arrivalElevation, policy), "Resolved");
    }

    private static bool LayoutMatches(WorldMap destination)
    {
        if (destination.AuthoredPackageId is not null)
            return destination.Cells.Count == destination.Width * destination.Height;
        using var layout = JsonDocument.Parse(destination.OriginalLayoutJson);
        using var header = JsonDocument.Parse(destination.OriginalHeaderJson);
        return layout.RootElement.GetProperty("id").GetString() == header.RootElement.GetProperty("layout").GetString()
            && layout.RootElement.GetProperty("width").GetInt32() == destination.Width
            && layout.RootElement.GetProperty("height").GetInt32() == destination.Height;
    }

    private static (MapPosition Arrival, string? Error) DoorExit(WorldMap destination, WorldCell door)
    {
        if (destination.Cell(door.X, door.Y + 1) is not { } exit)
            return (default, "DoorExitCoordinatesInvalid");
        var check = TerrainRules.Check(door, exit, Facing.Down, door.Elevation);
        if (check != WorldMovementBlockReason.None)
            return (default, "DoorExitBlocked:" + check);
        return (new(destination.Id, checked((ushort)exit.X), checked((ushort)exit.Y)), null);
    }
}
