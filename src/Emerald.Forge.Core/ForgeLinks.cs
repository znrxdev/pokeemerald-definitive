using Emerald.Content;

namespace Emerald.Forge.Core;

public static partial class ForgeWorkspace
{
    public static NativeProject ConnectMaps(NativeProject project, string sourceId, string targetId, NativeFacing direction, int offset)
    {
        var source = Map(project, sourceId);
        var target = Map(project, targetId);
        if (sourceId == targetId || !Enum.IsDefined(direction))
            throw new ArgumentException("Choose a different map and a valid edge.");
        var reverse = NativeLayout.Opposite(direction);
        if (source.Connections.Any(link => link.Direction == direction) || target.Connections.Any(link => link.Direction == reverse))
            throw new InvalidOperationException("A connection already uses one of those edges.");
        bool horizontal = direction is NativeFacing.Left or NativeFacing.Right;
        if (offset <= -(horizontal ? target.Height : target.Width) || offset >= (horizontal ? source.Height : source.Width))
            throw new ArgumentOutOfRangeException(nameof(offset), "The two edges must overlap.");

        var connection = new NativeConnection(direction, targetId, offset);
        if (!NativeContentValidation.EdgesMeet(MaterializeMap(project, sourceId), MaterializeMap(project, targetId), connection))
            throw new ArgumentException("Align walkable cells at compatible elevations on both edges.");
        var next = ReplaceMap(project, source with { Connections = [.. source.Connections, connection] });
        next = ReplaceMap(next, target with { Connections = [.. target.Connections, new(reverse, sourceId, -offset)] });
        NativeLayout.Place(next);
        return next;
    }

    public static NativeProject LinkWarps(NativeProject project, string source, string sourceDoor, NativePoint from,
        string target, string targetDoor, NativePoint to)
    {
        if (source == target && (from == to || sourceDoor.Equals(targetDoor, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("Choose different cells and warp IDs.");
        var next = AddWarp(project, source, new(sourceDoor, from, target, targetDoor));
        return AddWarp(next, target, new(targetDoor, to, source, sourceDoor));
    }

    public static NativeProject DisconnectMaps(NativeProject project, string sourceId, NativeFacing direction)
    {
        var source = Map(project, sourceId);
        var connection = source.Connections.FirstOrDefault(link => link.Direction == direction) ??
            throw new KeyNotFoundException($"Map '{sourceId}' has no {direction} connection.");
        var edited = ReplaceMap(project, source with { Connections = source.Connections.Where(link => link != connection).ToArray() });
        if (connection.OneWay) return edited;
        var target = Map(project, connection.Map);
        var opposite = NativeLayout.Opposite(direction);
        return ReplaceMap(edited, target with { Connections = target.Connections.Where(link =>
            link.Direction != opposite || link.Map != sourceId || link.Offset != -connection.Offset).ToArray() });
    }

    public static NativeProject UnlinkWarps(NativeProject project, string mapId, string warpId)
    {
        var map = Map(project, mapId);
        var warp = map.Warps.FirstOrDefault(candidate => candidate.Id == warpId) ??
            throw new KeyNotFoundException($"Map '{mapId}' has no warp '{warpId}'.");
        var target = Map(project, warp.Map);
        var reverse = target.Warps.FirstOrDefault(candidate =>
            candidate.Id == warp.Destination && candidate.Map == mapId && candidate.Destination == warpId);
        if (warp.OneWay || reverse is null || reverse.OneWay)
            throw new InvalidOperationException("This tool unlinks paired warps. Edit a one-way warp separately.");
        if (project.Maps.SelectMany(item => item.Warps).Any(candidate => candidate != warp && candidate != reverse &&
            (candidate.Map == mapId && candidate.Destination == warp.Id || candidate.Map == target.Id && candidate.Destination == reverse.Id)))
            throw new InvalidOperationException("Another warp uses one of these destinations.");
        var next = RemoveWarp(project, mapId, warp);
        return RemoveWarp(next, target.Id, reverse);
    }

    public static NativeProject SetFloorDrop(NativeProject project, string mapId, NativeFloorDrop drop)
    {
        if (!drop.HasValidCrossing)
            throw new ArgumentException("Choose a valid movement, bicycle and speed requirement.", nameof(drop));
        var map = Map(project, mapId);
        var target = Map(project, drop.Map);
        var from = MaterializeMap(project, mapId);
        var to = MaterializeMap(project, target.Id);
        if (mapId == target.Id || !NativeContentValidation.IsWalkable(from, drop.At) ||
            from.Spawn == drop.At || from.Actors.Any(actor => actor.At == drop.At) ||
            from.Warps.Any(warp => warp.At == drop.At) ||
            (from.StepTriggers ?? []).Any(trigger => trigger.At == drop.At))
            throw new ArgumentException("Choose a free walkable source cell on another map from the destination.");
        if (!NativeContentValidation.IsWalkable(to, drop.Arrival) ||
            to.Actors.Any(actor => actor.At == drop.Arrival) || to.Warps.Any(warp => warp.At == drop.Arrival) ||
            (to.StepTriggers ?? []).Any(trigger => trigger.At == drop.Arrival) ||
            (to.FloorDrops ?? []).Any(next => next.At == drop.Arrival))
            throw new ArgumentException("Choose a safe walkable arrival cell.");
        if (project.Maps.Any(other => (other.FloorDrops ?? []).Any(link =>
            link.Map == mapId && link.Arrival == drop.At)))
            throw new ArgumentException("A floor drop cannot occupy another drop's arrival cell.");
        var drops = (map.FloorDrops ?? []).Where(existing => existing.At != drop.At).Append(drop).ToArray();
        return ReplaceMap(project, map with { FloorDrops = drops });
    }

    public static NativeProject RemoveFloorDrop(NativeProject project, string mapId, NativePoint at)
    {
        var map = Map(project, mapId);
        var drops = (map.FloorDrops ?? []).Where(drop => drop.At != at).ToArray();
        if (drops.Length == (map.FloorDrops?.Length ?? 0))
            throw new ArgumentException("No floor drop at that cell.");
        return ReplaceMap(project, map with { FloorDrops = drops.Length == 0 ? null : drops });
    }

    private static NativeProject AddWarp(NativeProject project, string mapId, NativeWarp warp)
    {
        var map = Map(project, mapId);
        var resolved = MaterializeMap(project, mapId);
        if (!NativeContentValidation.IsId(warp.Id) || map.Warps.Any(item =>
            item.Id.Equals(warp.Id, StringComparison.OrdinalIgnoreCase) || item.At == warp.At))
            throw new ArgumentException("Use a unique warp ID and an unoccupied door cell.");
        if (!resolved.Contains(warp.At) || resolved.Terrain[resolved.Index(warp.At)] != NativeTerrain.Walk ||
            resolved.Spawn == warp.At || resolved.Actors.Any(actor => actor.At == warp.At) ||
            map.Authoring?.Overrides.Any(item => item.At == warp.At && item.Terrain is not null) == true)
            throw new ArgumentException("Choose a walkable door cell without a spawn, actor or terrain override.");
        var edited = PaintMap(project, map, new(warp.At, warp.At, Terrain: NativeTerrain.Portal)) with { Warps = [.. map.Warps, warp] };
        var linked = ReplaceMap(project, edited);
        var preview = MaterializeMap(linked, mapId);
        if (!NativeContentValidation.PortalHasExit(preview, warp.At, preview.Actors.Select(actor => actor.At).ToHashSet()))
            throw new ArgumentException("The door needs a neighboring walkable cell at a compatible elevation.");
        return linked;
    }

    private static NativeProject RemoveWarp(NativeProject project, string mapId, NativeWarp warp)
    {
        var map = Map(project, mapId);
        var edited = PaintMap(project, map, new(warp.At, warp.At, Terrain: NativeTerrain.Walk)) with
        {
            Warps = map.Warps.Where(item => item != warp).ToArray()
        };
        return ReplaceMap(project, edited);
    }
}
