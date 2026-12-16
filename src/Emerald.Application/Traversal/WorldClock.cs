namespace Emerald.Application;

public sealed record CampaignClockSnapshot(bool Configured,long AbsoluteSeconds,long HostUtcSeconds,long? LastBerryUpdateMinute);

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
    public long? LastBerryUpdateMinute {get;private set;}
    public long? LastBerryUpdateSeconds {get;private set;}
    public WorldClock(Func<long>? seconds=null)
    { _seconds=seconds??(()=>DateTimeOffset.UtcNow.ToUnixTimeSeconds()); _origin=HostNow(); }
    private long HostNow()
    {
        long value=_seconds();
        if(value is <0 or >253402300799) throw new InvalidDataException("Host UTC clock is outside the supported range.");
        return value;
    }
    internal WorldClock Fork()=>new(_seconds);
    internal static long Minute(long seconds)=>seconds>=0?seconds/60:(seconds-59)/60;
    public int MinutesOfDay
    {
        get { long minute=Minute(Capture().AbsoluteSeconds); return (int)((minute%1440+1440)%1440); }
    }
    public CampaignClockSnapshot Capture()
    {
        long host=HostNow();
        var state=new CampaignClockSnapshot(Configured,checked(_absolute+host-_origin),host,LastBerryUpdateMinute);
        Validate(state); return state;
    }
    public static void Validate(CampaignClockSnapshot state)
    {
        if(state is null || state.AbsoluteSeconds is < -Limit or >Limit || state.HostUtcSeconds is <0 or >253402300799 ||
            state.LastBerryUpdateMinute is < MinBerryMinute or >Limit/60 || state.Configured!=state.LastBerryUpdateMinute.HasValue)
            throw new InvalidDataException("Invalid absolute campaign clock/cursor.");
        // A cursor ahead of the current coordinate is legal after clock rollback.
    }
    internal static void ValidateBerryCursor(CampaignClockSnapshot state, long seconds)
    {
        if (seconds is < -Limit or > Limit || !state.Configured ||
            state.LastBerryUpdateMinute != Minute(seconds))
            throw new InvalidDataException("Exact berry cursor differs from the campaign clock.");
    }

    public void Restore(CampaignClockSnapshot state) => Restore(state, null);

    internal void Restore(CampaignClockSnapshot state, long? berryUpdateSeconds)
    {
        Validate(state);
        if (berryUpdateSeconds is { } seconds) ValidateBerryCursor(state, seconds);
        Validate(state with{AbsoluteSeconds=checked(state.AbsoluteSeconds+HostNow()-state.HostUtcSeconds)});
        _absolute=state.AbsoluteSeconds; _origin=state.HostUtcSeconds;
        Configured=state.Configured; LastBerryUpdateMinute=state.LastBerryUpdateMinute;
        LastBerryUpdateSeconds=berryUpdateSeconds;
    }
    public void Restore(CampaignClockStateV1 state)
    {
        if(state is null || state.MinutesOfDay is <0 or >=1440) throw new InvalidDataException("Invalid legacy campaign clock.");
        // Legacy snapshots never recorded offline time. Start a new anchor NOW.
        _origin=HostNow(); _absolute=state.MinutesOfDay*60L; Configured=state.Configured;
        LastBerryUpdateMinute=Configured?state.MinutesOfDay:null;
        LastBerryUpdateSeconds=null;
    }
    public void Configure(int hours,int minutes)
    {
        if(hours is <0 or >23 || minutes is <0 or >59) throw new ArgumentOutOfRangeException(nameof(hours));
        _origin=HostNow(); _absolute=(hours*60L+minutes)*60; Configured=true;
        CommitBerryTime(_absolute);
    }

    internal void InitializeBerryTime()
    {
        if (Configured) CommitBerryTime(Capture().AbsoluteSeconds);
    }

    internal long ElapsedBerryMinutes(long seconds)
    {
        if (LastBerryUpdateSeconds is { } exact)
            return Minute(checked(seconds - exact));
        // Earlier saves recorded only the minute. Keep their old calculation
        // until a real update supplies a new cursor with seconds.
        return LastBerryUpdateMinute is { } minute ? Minute(seconds) - minute : 0;
    }

    internal void CommitBerryTime(long seconds)
    {
        LastBerryUpdateSeconds=seconds;
        LastBerryUpdateMinute=Minute(seconds);
    }
}
