using Emerald.Core;

namespace Emerald.World;

/// <summary>Stable scene data only. Actors, pending operations and the absolute clock have separate owners.</summary>
public sealed record WorldScenePersistentState(bool FreshCampaign, MapPosition? DynamicWarp, string? Respawn,
    Dictionary<string, string> SourceGraphics, BerryTreeState[] BerryPlots, int? InitialBerryTimeOfDay, string? SavedMusic,
    SourceMetatileChange[] SourceMetatiles);

public sealed partial class WorldState
{
    public WorldScenePersistentState CaptureSceneState() => new(IsFreshNewGame, DynamicWarp, Respawn,
        _sourceGraphics.OrderBy(p => p.Key, StringComparer.Ordinal).ToDictionary(),
        _berryPlots.ToArray(), BerryTimeOriginMinutes, SavedMusic,
        _sourceMetatiles.Values.OrderBy(p => p.Position.Map, StringComparer.Ordinal)
            .ThenBy(p => p.Position.Y).ThenBy(p => p.Position.X).ToArray());

    public void RestoreSceneState(WorldScenePersistentState scene)
    {
        ValidateSceneState(scene);
        IsFreshNewGame = scene.FreshCampaign;
        DynamicWarp = scene.DynamicWarp;
        Respawn = scene.Respawn;
        BerryTimeOriginMinutes = scene.InitialBerryTimeOfDay;
        SavedMusic = scene.SavedMusic;
        _berryPlots = scene.BerryPlots.ToArray();

        _sourceGraphics.Clear();
        foreach (var pair in scene.SourceGraphics)
            _sourceGraphics.Add(pair.Key, pair.Value);
        _sourceMetatiles.Clear();
        foreach (var change in scene.SourceMetatiles)
            _sourceMetatiles.Add(change.Position, change);
    }

    public void ValidateSceneState(WorldScenePersistentState scene)
    {
        ArgumentNullException.ThrowIfNull(scene);
        if (!scene.FreshCampaign || scene.SourceGraphics is not { Count: <= 256 } ||
            scene.SourceMetatiles is not { Length: <= 4096 } || scene.BerryPlots is not { Length: BerryCatalog.PlotCount })
            throw new InvalidDataException("Invalid campaign origin or scene collections.");
        if (scene.DynamicWarp is { } warp && Maps.Find(warp.Map)?.Cell(warp.X, warp.Y) is not { Collision: 0 })
            throw new InvalidDataException("Invalid saved dynamic destination.");
        if (scene.Respawn is not null && !scene.Respawn.StartsWith("HEAL_LOCATION_", StringComparison.Ordinal))
            throw new InvalidDataException("Invalid source respawn.");
        if (scene.InitialBerryTimeOfDay is < 0 or >= 1440 ||
            scene.SavedMusic is not null && !scene.SavedMusic.StartsWith("MUS_", StringComparison.Ordinal))
            throw new InvalidDataException("Invalid scene clock or music.");
        if (scene.SourceGraphics.Any(p => !p.Key.StartsWith("VAR_OBJ_GFX_ID_", StringComparison.Ordinal) ||
            p.Value?.StartsWith("OBJ_EVENT_GFX_", StringComparison.Ordinal) != true))
            throw new InvalidDataException("Invalid source graphics.");

        foreach (var tree in scene.BerryPlots)
            BerryGrowthRules.Validate(tree);
        var positions = new HashSet<MapPosition>();
        foreach (var change in scene.SourceMetatiles)
        {
            if (change is null || !positions.Add(change.Position))
                throw new InvalidDataException("Missing or duplicate source metatile.");
            var map = Maps.Find(change.Position.Map);
            if (map?.Cell(change.Position.X, change.Position.Y) is null ||
                map.Metatiles?.ContainsKey(change.MetatileId) != true)
                throw new InvalidDataException("Unimported source metatile.");
        }
    }
}
