using System.Text.Json;

namespace Emerald.World;

public sealed record ResolvedWorldWarp(MapPosition Source, int SourceWarpId, string DestinationMap,
    int DestinationWarpId, MapPosition WarpPosition, MapPosition ArrivalPosition, Facing Facing,
    byte Elevation, string SpawnPolicy);

public sealed record WarpResolution(ResolvedWorldWarp? Warp, string Reason)
{
    public bool Accepted => Warp is not null;
}

public static class WorldWarpResolver
{
    public static WarpResolution ResolveScripted(IWorldMapData maps,MapPosition source,string destinationMap,ushort x,ushort y)
    {
        if(maps.Find(source.Map)?.Cell(source.X,source.Y) is null)return new(null,"ScriptWarpSourceInvalid");
        var destination=maps.Find(destinationMap);
        if(destination?.Cell(x,y) is not {} cell)return new(null,"ScriptWarpDestinationInvalid");
        using var layout=JsonDocument.Parse(destination.OriginalLayoutJson);
        using var header=JsonDocument.Parse(destination.OriginalHeaderJson);
        if(layout.RootElement.GetProperty("id").GetString()!=header.RootElement.GetProperty("layout").GetString()||layout.RootElement.GetProperty("width").GetInt32()!=destination.Width||layout.RootElement.GetProperty("height").GetInt32()!=destination.Height)return new(null,"DestinationLayoutMismatch");
        if(cell.Collision!=0||!(TerrainRules.SupportedWalkBehavior(cell.Behavior)||IsSupported(cell.Behavior)))return new(null,"ScriptWarpArrivalTerrainBlocked");
        var point=new MapPosition(destinationMap,x,y);
        return new(new(source,Find(maps.Find(source.Map)!,source.X,source.Y,maps.Find(source.Map)!.Cell(source.X,source.Y)!.Elevation),destinationMap,-1,point,point,Facing.Down,cell.Elevation,"OriginalScriptCoordinates"),"Resolved");
    }
    public static bool IsSupported(int behavior) => behavior is >= 0x60 and <= 0x65 or 0x69;
    public static Facing? ArrowDirection(int behavior) => behavior switch
    {
        0x62 => Facing.Right, 0x63 => Facing.Left, 0x64 => Facing.Up, 0x65 => Facing.Down, _ => null
    };

    public static int Find(WorldMap map, int x, int y, byte elevation)
    {
        for (int i = 0; i < map.Warps.Count; i++)
        {
            var warp = map.Warps[i];
            using var json = JsonDocument.Parse(warp.RawJson);
            int sourceElevation = json.RootElement.GetProperty("elevation").GetInt32();
            if (warp.X == x && warp.Y == y && (sourceElevation == 0 || sourceElevation == elevation)) return i;
        }
        return -1;
    }

    public static WarpResolution Resolve(IWorldMapData maps, MapPosition source, byte elevation, Facing entryFacing, MapPosition? dynamicWarp=null)
    {
        WarpResolution Reject(string reason) => new(null, reason);
        var origin = maps.Find(source.Map);
        if (origin?.Cell(source.X, source.Y) is not {} originCell) return Reject("SourceMapOrCellMissing");
        int index = Find(origin, source.X, source.Y, elevation);
        if (index < 0) return Reject("SourceWarpMissingOrElevationMismatch");
        if (!IsSupported(originCell.Behavior)) return Reject("SourceWarpBehaviorUnsupported");
        var sourceWarp = origin.Warps[index];
        bool dynamic=sourceWarp.DestinationMap=="MAP_DYNAMIC" && sourceWarp.DestinationWarpId==0x7F;
        if(dynamic && dynamicWarp is null)return Reject("DynamicWarpUnset");
        var destination = maps.Find(dynamic?dynamicWarp!.Value.Map:sourceWarp.DestinationMap);
        if (destination is null) return Reject("DestinationMapMissing:" + sourceWarp.DestinationMap);
        try
        {
            using var layout = JsonDocument.Parse(destination.OriginalLayoutJson);
            using var header = JsonDocument.Parse(destination.OriginalHeaderJson);
            if (layout.RootElement.GetProperty("id").GetString() != header.RootElement.GetProperty("layout").GetString()
                || layout.RootElement.GetProperty("width").GetInt32() != destination.Width
                || layout.RootElement.GetProperty("height").GetInt32() != destination.Height)
                return Reject("DestinationLayoutMismatch");
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException)
        { return Reject("DestinationLayoutMissing"); }
        if(dynamic)
        {
            var point=dynamicWarp!.Value;
            if(destination.Cell(point.X,point.Y) is not {} dynamicCell)return Reject("DynamicCoordinatesInvalid");
            if(dynamicCell.Collision!=0 || !TerrainRules.SupportedWalkBehavior(dynamicCell.Behavior))return Reject("DynamicArrivalTerrainBlocked");
            return new(new(source,index,destination.Id,-1,point,point,entryFacing,dynamicCell.Elevation,"OriginalSetDynamicWarpCoordinates"),"Resolved");
        }
        int id = sourceWarp.DestinationWarpId;
        if (id < 0 || id >= destination.Warps.Count) return Reject("DestinationWarpIdInvalid");
        var target = destination.Warps[id];
        if (destination.Cell(target.X, target.Y) is not {} cell) return Reject("DestinationCoordinatesInvalid");
        if (!IsSupported(cell.Behavior)) return Reject("DestinationWarpBehaviorUnsupported");
        if (cell.Collision != 0 && cell.Behavior != 0x69) return Reject("DestinationCollision");
        var warpPosition = new MapPosition(destination.Id, checked((ushort)target.X), checked((ushort)target.Y));
        Facing facing = ArrowDirection(cell.Behavior) is {} arrow ? TerrainRules.Opposite(arrow)
            : cell.Behavior == 0x61 ? entryFacing : Facing.Down;
        var arrival = warpPosition;
        string policy = "OriginalWarpCell";
        // Las puertas originales fuerzan un paso de salida; las flechas y escaleras conservan la celda del warp.
        if (cell.Behavior is 0x60 or 0x69)
        {
            if (destination.Cell(target.X, target.Y + 1) is not {} exit) return Reject("DoorExitCoordinatesInvalid");
            var check = TerrainRules.Check(cell, exit, Facing.Down, cell.Elevation);
            if (check != WorldMovementBlockReason.None) return Reject("DoorExitBlocked:" + check);
            arrival = new(destination.Id, checked((ushort)target.X), checked((ushort)(target.Y + 1)));
            policy = "OriginalDoorForcedStepDown";
        }
        byte arrivalElevation = destination.Cell(arrival.X, arrival.Y)!.Elevation;
        return new(new(source, index, destination.Id, id, warpPosition, arrival, facing, arrivalElevation, policy), "Resolved");
    }
}
