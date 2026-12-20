using System.Text.Json;

namespace Emerald.Application;

internal sealed partial class SourceSceneSpecials
{
    internal FieldRegionMapSession? RegionMap {get;private set;}
    private string? _regionMapReturning;

    private static string? RegionSection(Emerald.World.WorldState world)
    {
        using var header = JsonDocument.Parse(world.Maps.Find(world.CurrentMap)!.OriginalHeaderJson);
        return header.RootElement.TryGetProperty("region_map_section", out var section) ? section.GetString() : null;
    }

    private bool ExecuteFieldRegionMap(string execution)
    {
        if(_regionMapReturning is {} returning)
        {
            if(returning!=execution)throw new InvalidOperationException("Region map return owner changed.");
            if(!Execute(execution,"Fade:FADE_FROM_BLACK"))return false;
            _regionMapReturning=null;
            return true;
        }
        if(RegionMap is null)
        {
            string section=RegionSection(world)!;
            RegionMap=new(execution,section,(PlayerAvatar)world.PlayerGender,
                world.HasFlag("FLAG_LANDMARK_BATTLE_FRONTIER"),world.HasFlag("FLAG_LANDMARK_SOUTHERN_ISLAND"));
            return false;
        }
        if(RegionMap.ExecutionId!=execution)throw new InvalidOperationException("Region map owner changed.");
        if(!RegionMap.Complete)return false;
        RegionMap=null;
        _regionMapReturning=execution;
        sounds.Music(execution,world.DefaultMusic,"BGM_FADE_TO_DEFAULT");
        return ExecuteFieldRegionMap(execution);
    }

    private void AbortFieldRegionMap(string execution)
    {
        if(RegionMap?.ExecutionId==execution)RegionMap=null;
        if(_regionMapReturning==execution)_regionMapReturning=null;
    }
}
