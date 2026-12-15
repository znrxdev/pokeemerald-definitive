using Emerald.Content;
namespace Emerald.World;

public sealed record FanfareSnapshot067(long Sequence,string ExecutionId,string Identity,int RemainingTicks,bool TaskActive,string LogicalStatus,string PlaybackStatus);

/// <summary>Source task lifetime is independent of presentation playback.</summary>
public sealed class SourceFanfareService067
{
    private long _sequence,_tick=-1;
    public FanfareSnapshot067? Snapshot {get;private set;}
    public static bool Supports(string identity)=>FanfareCatalog.Supports(identity);
    public void Play(string execution,string identity)
    {
        if(!FanfareCatalog.TryGetDuration(identity,out int duration))throw new NotSupportedException("Unimported source fanfare: "+identity);
        if(Snapshot is{TaskActive:true} active&&active.ExecutionId!=execution)throw new InvalidOperationException("Fanfare task belongs to another event.");
        Snapshot=new(++_sequence,execution,identity,duration,true,"RUNNING","REQUESTED; presentation resolves playback");
    }
    public void Tick(long tick)
    {
        if(tick<=_tick)return;
        _tick=tick;
        AdvanceFrame();
    }
    /// <summary>Borrow the same source task while a field menu pauses World ticks.
    /// This must not advance the World tick guard, or later event fanfares stall.</summary>
    public void AdvanceFrame()
    {
        if(Snapshot is not{TaskActive:true} active)return;
        Snapshot=active.RemainingTicks>0?active with{RemainingTicks=active.RemainingTicks-1}:active with{TaskActive=false,LogicalStatus="COMPLETED"};
    }
    public bool Complete(string execution)
    {
        if(Snapshot is null||!Snapshot.TaskActive)return true;
        if(Snapshot.ExecutionId!=execution)throw new InvalidOperationException("Stale fanfare continuation.");
        return false;
    }
    public void Cancel(string execution)
    {
        if(Snapshot is{} active&&active.ExecutionId==execution&&active.TaskActive)Snapshot=active with{TaskActive=false,LogicalStatus="CANCELLED"};
    }
}
