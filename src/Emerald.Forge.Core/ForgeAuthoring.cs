using Emerald.Content;

namespace Emerald.Forge.Core;

public static partial class ForgeWorkspace
{
    private static readonly NativeMapAuthoring EmptyAuthoring = new([], [], []);

    public static NativeProject WithResources(NativeProject project, IEnumerable<NativePrefab> prefabs,
        IEnumerable<NativeTerrainBrush> brushes)
    {
        var catalog = new NativeAuthoringCatalog(1, [.. project.Prefabs, .. prefabs], [.. project.TerrainBrushes, .. brushes]);
        var updated = project with { Authoring = catalog };
        ValidateResources(updated);
        return updated;
    }

    public static NativePrefab Prefab(NativeProject project, string id) =>
        project.Prefabs.FirstOrDefault(prefab => prefab.Id == id) ?? throw new KeyNotFoundException($"Unknown prefab '{id}'.");

    public static NativeTerrainBrush TerrainBrush(NativeProject project, string id) =>
        project.TerrainBrushes.FirstOrDefault(brush => brush.Id == id) ?? throw new KeyNotFoundException($"Unknown terrain brush '{id}'.");

    public static NativeRegion Footprint(NativePrefab prefab, NativePoint at) =>
        new(checked(at.X - prefab.Anchor.X), checked(at.Y - prefab.Anchor.Y), prefab.Width, prefab.Height);

    public static NativePoint AttachmentAt(NativePrefab prefab, NativePrefabInstance instance, string attachment)
    {
        var point = prefab.Attachments.FirstOrDefault(item => item.Id == attachment)
            ?? throw new KeyNotFoundException($"Prefab '{prefab.Id}' has no attachment '{attachment}'.");
        var area = Footprint(prefab, instance.At);
        return new(checked(area.X + point.At.X), checked(area.Y + point.At.Y));
    }

    public static NativeProject PlacePrefab(NativeProject project, string mapId, string prefabId, string instanceId, NativePoint at)
    {
        var map = Map(project, mapId);
        var authoring = map.Authoring ?? EmptyAuthoring;
        if (!NativeContentValidation.IsId(instanceId) || authoring.Prefabs.Any(instance =>
            string.Equals(instance.Id, instanceId, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException($"Prefab instance ID '{instanceId}' is invalid or already in use.");
        return ApplyAuthoring(project, map, authoring with { Prefabs = [.. authoring.Prefabs, new(instanceId, prefabId, at)] });
    }

    public static NativeProject MovePrefab(NativeProject project, string mapId, string instanceId, NativePoint at)
    {
        var map = Map(project, mapId);
        var instance = FindInstance(map, instanceId);
        CheckAttachedWarp(project, map, instance);
        var authoring = map.Authoring!;
        return ApplyAuthoring(project, map, authoring with
        {
            Prefabs = authoring.Prefabs.Select(item => item == instance ? item with { At = at } : item).ToArray()
        });
    }

    public static NativeProject ReplacePrefab(NativeProject project, string mapId, string instanceId, string replacement)
    {
        var map = Map(project, mapId);
        var instance = FindInstance(map, instanceId);
        CheckAttachedWarp(project, map, instance);
        var authoring = map.Authoring!;
        return ApplyAuthoring(project, map, authoring with
        {
            Prefabs = authoring.Prefabs.Select(item => item == instance ? item with { Prefab = replacement } : item).ToArray()
        });
    }

    public static NativeProject RemovePrefab(NativeProject project, string mapId, string instanceId)
    {
        var map = Map(project, mapId);
        var instance = FindInstance(map, instanceId);
        CheckAttachedWarp(project, map, instance);
        var authoring = map.Authoring!;
        return ApplyAuthoring(project, map, authoring with { Prefabs = authoring.Prefabs.Where(item => item != instance).ToArray() });
    }

    private static NativePrefabInstance FindInstance(NativeMap map, string id) =>
        map.PrefabInstances.FirstOrDefault(instance => instance.Id == id)
            ?? throw new KeyNotFoundException($"Map '{map.Id}' has no prefab instance '{id}'.");

    private static void CheckAttachedWarp(NativeProject project, NativeMap map, NativePrefabInstance instance)
    {
        var prefab = Prefab(project, instance.Prefab);
        if (prefab.Attachments.Where(point => point.Kind == NativeAttachmentKind.Door)
            .Any(point => map.Warps.Any(warp => warp.At == AttachmentAt(prefab, instance, point.Id))))
            throw new InvalidOperationException($"Unlink the door on '{instance.Id}' before moving, replacing or removing it.");
    }

    public static NativeProject PaintTerrain(NativeProject project, string mapId, string brushId, NativePoint from,
        NativePoint to, bool erase = false)
    {
        var map = Map(project, mapId);
        if (!map.Contains(from) || !map.Contains(to)) throw new ArgumentOutOfRangeException(nameof(to), "The brush exceeds the map.");
        int left = Math.Min(from.X, to.X), right = Math.Max(from.X, to.X);
        int top = Math.Min(from.Y, to.Y), bottom = Math.Max(from.Y, to.Y);
        var cells = Enumerable.Range(top, bottom - top + 1)
            .SelectMany(y => Enumerable.Range(left, right - left + 1).Select(x => new NativePoint(x, y)));
        return PaintTerrainCells(project, mapId, brushId, cells, erase);
    }

    public static NativeProject PaintTerrainCells(NativeProject project, string mapId, string brushId, IEnumerable<NativePoint> cells, bool erase)
    {
        var map = Map(project, mapId);
        var brush = TerrainBrush(project, brushId);
        if (brush.Tileset != map.Tileset) throw new InvalidOperationException($"Brush '{brushId}' requires tileset '{brush.Tileset}'.");
        var authoring = map.Authoring ?? EmptyAuthoring;
        var owners = new Dictionary<NativePoint, string>();
        foreach (var area in authoring.Terrain)
        foreach (var cell in area.Cells)
            owners.Add(cell, area.Brush);
        foreach (var point in cells)
        {
            if (!map.Contains(point)) throw new ArgumentOutOfRangeException(nameof(cells), "The brush exceeds the map.");
            if (!erase) owners[point] = brushId;
            else if (owners.GetValueOrDefault(point) == brushId) owners.Remove(point);
        }
        var areas = owners.OrderBy(pair => pair.Key.Y).ThenBy(pair => pair.Key.X)
            .GroupBy(pair => pair.Value, StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => new NativeBrushArea(group.Key, group.Select(pair => pair.Key).ToArray())).ToArray();
        return ApplyAuthoring(project, map, authoring with { Terrain = areas });
    }

    public static NativeProject OverrideCell(NativeProject project, string mapId, NativeCellOverride cell) =>
        OverrideCells(project, mapId, [cell]);

    public static NativeProject OverrideCells(NativeProject project, string mapId, IEnumerable<NativeCellOverride> cells)
    {
        var map = Map(project, mapId);
        var authoring = map.Authoring ?? EmptyAuthoring;
        var overrides = authoring.Overrides.ToDictionary(cell => (cell.At, cell.Layer));
        var validTiles = Tileset(project, map.Tileset).Tiles.Select(tile => tile.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var cell in cells)
        {
            if (cell.Tile is { } tile && !validTiles.Contains(tile))
                throw new KeyNotFoundException($"Unknown tile '{tile}' in '{map.Tileset}'.");
            var key = (cell.At, cell.Layer);
            var prior = overrides.GetValueOrDefault(key);
            overrides[key] = cell with { Terrain = cell.Terrain ?? prior?.Terrain, Elevation = cell.Elevation ?? prior?.Elevation };
        }
        return ApplyAuthoring(project, map, authoring with { Overrides = overrides.Values.ToArray() });
    }

    public static NativeProject ClearOverrides(NativeProject project, string mapId, NativePoint at)
    {
        var map = Map(project, mapId);
        if (map.Authoring is not { } authoring || authoring.Overrides.All(item => item.At != at)) return project;
        return ApplyAuthoring(project, map, authoring with { Overrides = authoring.Overrides.Where(item => item.At != at).ToArray() });
    }

    private static NativeProject ApplyAuthoring(NativeProject project, NativeMap map, NativeMapAuthoring authoring)
    {
        var candidate = map with
        {
            Authoring = authoring is { Prefabs.Length: 0, Terrain.Length: 0, Overrides.Length: 0 } ? null : authoring
        };
        var resolved = ResolveMap(project, candidate);
        if (!NativeContentValidation.IsWalkable(resolved, resolved.Spawn))
            throw AuthoringError("blocked-spawn", resolved.Id, "The edit covers the player spawn with non-walkable terrain.");
        foreach (var actor in resolved.Actors)
            if (!NativeContentValidation.IsWalkable(resolved, actor.At))
                throw AuthoringError("blocked-actor", resolved.Id, $"The edit would block actor '{actor.Id}'.");
        foreach (var trigger in resolved.StepTriggers ?? [])
            if (!NativeContentValidation.IsWalkable(resolved, trigger.At))
                throw AuthoringError("blocked-step-trigger", resolved.Id, $"The edit would block step trigger '{trigger.Id}'.");
        foreach (var warp in resolved.Warps)
            if (!resolved.Contains(warp.At) || resolved.Terrain[resolved.Index(warp.At)] != NativeTerrain.Portal)
                throw AuthoringError("covered-warp", resolved.Id, $"The edit would cover portal '{warp.Id}'.");
        return ReplaceMap(project, candidate);
    }
}
