using Emerald.World;
namespace Emerald.Application;

public sealed record WallClockSnapshot(string ExecutionId,string Phase,int Hours,int Minutes,int MinuteAngle,int HourAngle,bool Yes,bool ViewOnly);
/// <summary>Configured clock uses elapsed seconds, independent of script/render ticks. Inject a manual source in tests.</summary>
public sealed class WorldClock
{
    private readonly Func<long> _seconds;
    private long _origin;
    private int _minutes;
    public bool Configured{get;private set;}
    public WorldClock(Func<long>? seconds=null){_seconds=seconds??(()=>Environment.TickCount64/1000);_origin=_seconds();}
    public int MinutesOfDay=>(int)((_minutes+Math.Max(0,_seconds()-_origin)/60)%1440);
    public void Restore(CampaignClockStateV1 state){if(state.MinutesOfDay is <0 or >=1440)throw new InvalidDataException("Invalid clock snapshot.");_minutes=state.MinutesOfDay;_origin=_seconds();Configured=state.Configured;}
    public void Configure(int hours,int minutes){if(hours is <0 or >23||minutes is <0 or >59)throw new ArgumentOutOfRangeException(nameof(hours));_minutes=hours*60+minutes;_origin=_seconds();Configured=true;}
}

public sealed class WallClockSession(WorldClock clock)
{
    private string? _owner;private string _phase="Idle";private int _minutes,_angle,_speed,_direction;private bool _yes=true,_view;
    public WallClockSnapshot? Snapshot=>_owner is null?null:new(_owner,_phase,_minutes/60,_minutes%60,_angle,(_minutes/60%12)*30+(_minutes%60/10)*5,_yes,_view);
    public bool Execute(string execution,bool view)
    {
        if(_owner is null){_owner=execution;_minutes=clock.MinutesOfDay;_angle=_minutes%60*6;_speed=_direction=0;_yes=true;_view=view;_phase=view?"Viewing":"Editing";return false;}
        if(_owner!=execution||_view!=view)throw new InvalidOperationException("Clock belongs to another continuation.");
        if(_phase!="Completed")return false;
        _owner=null;_phase="Idle";return true;
    }
    public void Tick(Facing? held)
    {
        if(_phase=="Viewing"){_minutes=clock.MinutesOfDay;return;}
        if(_phase!="Editing")return;
        if(_angle%6!=0){MoveAngle();return;}
        _angle=_minutes%60*6;
        _direction=held==Facing.Left?-1:held==Facing.Right?1:0;
        if(_direction==0){_speed=0;return;}
        _speed=Math.Min(255,_speed+1);MoveAngle();_minutes=(_minutes+_direction+1440)%1440;
    }
    private void MoveAngle(){int delta=_speed>60?6:_speed>30?3:_speed>10?2:1;_angle=(_angle+_direction*delta+360)%360;}
    public bool Confirm()
    {
        if(_phase=="Viewing"){_phase="Completed";return true;}
        if(_phase=="Editing"&&_angle%6==0){_phase="Confirming";_yes=true;return true;}
        if(_phase!="Confirming")return false;
        if(!_yes){_phase="Editing";return true;}
        clock.Configure(_minutes/60,_minutes%60);_phase="Completed";return true;
    }
    public void Navigate(){if(_phase=="Confirming")_yes=!_yes;}
    public void Cancel(){if(_phase=="Confirming")_phase="Editing";else if(_phase=="Viewing")_phase="Completed";}
    public void Abort(string execution){if(_owner==execution){_owner=null;_phase="Idle";}}
}

