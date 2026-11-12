namespace Emerald.Application;

public sealed record CampaignClockStateV2(bool Configured,long AbsoluteSeconds,long HostUtcSeconds,long? LastBerryUpdateMinute);

/// <summary>One configurable game clock, anchored to injectable host UTC seconds.
/// Absolute coordinates preserve elapsed days and sub-minute remainders across
/// processes. A backward host clock does not reset the berry update cursor.</summary>
public sealed class WorldClock
{
    private readonly Func<long> _seconds;
    private long _origin,_absolute;
    private const long Limit=315537897599;
    private const long MinBerryMinute = (-Limit - 59) / 60;
    public bool Configured {get;private set;}
    public long? LastBerryUpdateMinute002 {get;private set;}
    public long? LastBerryUpdateSeconds002 {get;private set;}
    public WorldClock(Func<long>? seconds=null)
    { _seconds=seconds??(()=>DateTimeOffset.UtcNow.ToUnixTimeSeconds()); _origin=HostNow(); }
    private long HostNow()
    {
        long value=_seconds();
        if(value is <0 or >253402300799) throw new InvalidDataException("Host UTC clock is outside the supported range.");
        return value;
    }
    internal WorldClock Fork002()=>new(_seconds);
    internal static long Minute002(long seconds)=>seconds>=0?seconds/60:(seconds-59)/60;
    public int MinutesOfDay
    {
        get { long minute=Minute002(Capture002().AbsoluteSeconds); return (int)((minute%1440+1440)%1440); }
    }
    public CampaignClockStateV2 Capture002()
    {
        long host=HostNow();
        var state=new CampaignClockStateV2(Configured,checked(_absolute+host-_origin),host,LastBerryUpdateMinute002);
        Validate002(state); return state;
    }
    public static void Validate002(CampaignClockStateV2 state)
    {
        if(state is null || state.AbsoluteSeconds is < -Limit or >Limit || state.HostUtcSeconds is <0 or >253402300799 ||
            state.LastBerryUpdateMinute is < MinBerryMinute or >Limit/60 || state.Configured!=state.LastBerryUpdateMinute.HasValue)
            throw new InvalidDataException("Invalid absolute campaign clock/cursor.");
        // A cursor ahead of the current coordinate is legal after clock rollback.
    }
    internal static void ValidateBerryCursor002(CampaignClockStateV2 state, long seconds)
    {
        if (seconds is < -Limit or > Limit || !state.Configured ||
            state.LastBerryUpdateMinute != Minute002(seconds))
            throw new InvalidDataException("Exact berry cursor differs from the campaign clock.");
    }

    public void Restore002(CampaignClockStateV2 state) => Restore002(state, null);

    internal void Restore002(CampaignClockStateV2 state, long? berryUpdateSeconds)
    {
        Validate002(state);
        if (berryUpdateSeconds is { } seconds) ValidateBerryCursor002(state, seconds);
        Validate002(state with{AbsoluteSeconds=checked(state.AbsoluteSeconds+HostNow()-state.HostUtcSeconds)});
        _absolute=state.AbsoluteSeconds; _origin=state.HostUtcSeconds;
        Configured=state.Configured; LastBerryUpdateMinute002=state.LastBerryUpdateMinute;
        LastBerryUpdateSeconds002=berryUpdateSeconds;
    }
    public void Restore(CampaignClockStateV1 state)
    {
        if(state is null || state.MinutesOfDay is <0 or >=1440) throw new InvalidDataException("Invalid legacy campaign clock.");
        // Legacy snapshots never recorded offline time. Start a new anchor NOW.
        _origin=HostNow(); _absolute=state.MinutesOfDay*60L; Configured=state.Configured;
        LastBerryUpdateMinute002=Configured?state.MinutesOfDay:null;
        LastBerryUpdateSeconds002=null;
    }
    public void Configure(int hours,int minutes)
    {
        if(hours is <0 or >23 || minutes is <0 or >59) throw new ArgumentOutOfRangeException(nameof(hours));
        _origin=HostNow(); _absolute=(hours*60L+minutes)*60; Configured=true;
        CommitBerryTime002(_absolute);
    }

    internal void InitializeBerryTime002()
    {
        if (Configured) CommitBerryTime002(Capture002().AbsoluteSeconds);
    }

    internal long ElapsedBerryMinutes002(long seconds)
    {
        if (LastBerryUpdateSeconds002 is { } exact)
            return Minute002(checked(seconds - exact));
        // Earlier saves recorded only the minute. Keep their old calculation
        // until a real update supplies a new cursor with seconds.
        return LastBerryUpdateMinute002 is { } minute ? Minute002(seconds) - minute : 0;
    }

    internal void CommitBerryTime002(long seconds)
    {
        LastBerryUpdateSeconds002=seconds;
        LastBerryUpdateMinute002=Minute002(seconds);
    }
}
