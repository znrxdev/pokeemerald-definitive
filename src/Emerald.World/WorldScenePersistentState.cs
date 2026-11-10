namespace Emerald.World;

/// <summary>Only stable campaign scene data. Executor/warp/animation owners are never saved.</summary>
public sealed record WorldScenePersistentState(bool FreshCampaign,MapPosition? DynamicWarp,string? Respawn,
    Dictionary<string,string> SourceGraphics,InitialBerryTree[] BerryTrees,int? BerryTimeOriginMinutes,
    string? SavedMusic,SourceMetatileChange[] SourceMetatiles);

public sealed partial class WorldState
{
    public WorldScenePersistentState CaptureSceneState()=>new(IsFreshNewGame,DynamicWarp,Respawn,
        _sourceGraphics.OrderBy(p=>p.Key,StringComparer.Ordinal).ToDictionary(),InitialBerryTrees.ToArray(),
        BerryTimeOriginMinutes,SavedMusic,_sourceMetatiles.Values.OrderBy(p=>p.Position.Map,StringComparer.Ordinal).ThenBy(p=>p.Position.Y).ThenBy(p=>p.Position.X).ToArray());
    public void RestoreSceneState(WorldScenePersistentState s)
    {
        ValidateSceneState(s);
        IsFreshNewGame=s.FreshCampaign;DynamicWarp=s.DynamicWarp;Respawn=s.Respawn;BerryTimeOriginMinutes=s.BerryTimeOriginMinutes;SavedMusic=s.SavedMusic;
        _sourceGraphics.Clear();foreach(var p in s.SourceGraphics)_sourceGraphics.Add(p.Key,p.Value);
        RestoreLegacyBerryTrees002(s.BerryTrees);
        _sourceMetatiles.Clear();foreach(var p in s.SourceMetatiles)_sourceMetatiles.Add(p.Position,p);
    }
    public void ValidateSceneState(WorldScenePersistentState s)
    {
        if(!s.FreshCampaign||s.SourceGraphics is null||s.BerryTrees is null||s.SourceMetatiles is null||s.SourceGraphics.Count>256||s.BerryTrees.Length>256||s.SourceMetatiles.Length>4096)
            throw new InvalidDataException("Invalid campaign origin/scene collections.");
        if(s.BerryTrees.Any(b=>b is null)||s.SourceMetatiles.Any(m=>m is null)||s.SourceGraphics.Values.Any(v=>v is null))
            throw new InvalidDataException("Missing scene collection entry.");
        if(s.DynamicWarp is {} d&&Maps.Find(d.Map)?.Cell(d.X,d.Y) is not{Collision:0})throw new InvalidDataException("Invalid saved dynamic destination.");
        if(s.Respawn is not null&&!s.Respawn.StartsWith("HEAL_LOCATION_",StringComparison.Ordinal))throw new InvalidDataException("Invalid source respawn.");
        if(s.BerryTimeOriginMinutes is <0 or >=1440||s.SavedMusic is not null&&!s.SavedMusic.StartsWith("MUS_",StringComparison.Ordinal))throw new InvalidDataException("Invalid scene clock/music.");
        if(s.SourceGraphics.Any(p=>!p.Key.StartsWith("VAR_OBJ_GFX_ID_",StringComparison.Ordinal)||!p.Value.StartsWith("OBJ_EVENT_GFX_",StringComparison.Ordinal))||s.BerryTrees.Select(b=>b.TreeId).Distinct().Count()!=s.BerryTrees.Length)
            throw new InvalidDataException("Invalid source graphics or duplicated berries.");
        foreach(var b in s.BerryTrees)ValidateLegacyBerryTree002(b);
        if(s.SourceMetatiles.Select(p=>p.Position).Distinct().Count()!=s.SourceMetatiles.Length)throw new InvalidDataException("Duplicate source metatile position.");
        foreach(var m in s.SourceMetatiles)if(Maps.Find(m.Position.Map)?.Cell(m.Position.X,m.Position.Y) is null||Maps.Find(m.Position.Map)?.Metatiles?.ContainsKey(m.MetatileId)!=true)throw new InvalidDataException("Unimported source metatile.");
    }
}
