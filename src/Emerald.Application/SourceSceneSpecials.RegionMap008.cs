using System.Text.Json;

namespace Emerald.Application;

internal sealed partial class SourceSceneSpecials
{
    internal FieldRegionMapSession008? RegionMap008 {get;private set;}
    private string? _regionMapReturning008;

    private bool ExecuteFieldRegionMap008(string execution)
    {
        if(_regionMapReturning008 is {} returning)
        {
            if(returning!=execution)throw new InvalidOperationException("Region map return owner changed.");
            if(!Execute(execution,"Fade:FADE_FROM_BLACK"))return false;
            _regionMapReturning008=null;
            return true;
        }
        if(RegionMap008 is null)
        {
            using var header=JsonDocument.Parse(world.Maps.Find(world.CurrentMap)!.OriginalHeaderJson);
            string section=header.RootElement.GetProperty("region_map_section").GetString()!;
            RegionMap008=new(execution,section,(PlayerAvatar)world.PlayerGender,
                world.HasFlag("FLAG_LANDMARK_BATTLE_FRONTIER"),world.HasFlag("FLAG_LANDMARK_SOUTHERN_ISLAND"));
            return false;
        }
        if(RegionMap008.ExecutionId!=execution)throw new InvalidOperationException("Region map owner changed.");
        if(!RegionMap008.Complete)return false;
        RegionMap008=null;
        _regionMapReturning008=execution;
        sounds.Music(execution,world.DefaultMusic,"BGM_FADE_TO_DEFAULT");
        return ExecuteFieldRegionMap008(execution);
    }

    private void AbortFieldRegionMap008(string execution)
    {
        if(RegionMap008?.ExecutionId==execution)RegionMap008=null;
        if(_regionMapReturning008==execution)_regionMapReturning008=null;
    }
}
