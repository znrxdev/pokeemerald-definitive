using Emerald.Core;
using Emerald.World;

namespace Emerald.Application;

/// <summary>Explicit provenance for the native daily RNG segment and known
/// scalar fields. TV records, outbreak state and form timers are not implied.</summary>
public sealed class CampaignDailyState002
{
    public const string Contract="native-daily-rng-known-fields-v1";
    public uint DailySeed {get;}
    public byte WeatherCycle {get;}
    public IReadOnlyList<DewfordTrendState002> Trends {get;}
    private CampaignDailyState002(uint seed,byte weather,IReadOnlyList<DewfordTrendState002> trends)
    {
        if(weather>3)throw new InvalidDataException("Invalid weather cycle.");
        DewfordTrendRules002.Validate(trends);
        DailySeed=seed;WeatherCycle=weather;Trends=Array.AsReadOnly(trends.ToArray());
    }
    internal static CampaignDailyState002 Restore(uint seed,byte weather,IReadOnlyList<DewfordTrendState002> trends)
        =>new(seed,weather,trends);
    internal static (CampaignDailyState002 State,uint Lottery) Initialize(ref Sfc32Random random)
    {
        var pending=random;
        var trends=DewfordTrendRules002.Initialize(ref pending);
        uint lottery=pending.Next32(); // new_game.c ResetLotteryCorner
        uint seed=pending.Next32();    // clock.c UpdateDailySeed follows
        var owner=new CampaignDailyState002(seed,0,trends);
        random=pending;
        return(owner,lottery);
    }
    internal CampaignDailyState002 Advance(ushort days,ref Sfc32Random random)
    {
        if(days==0)return this;
        var pending=random;
        uint seed=pending.Next32();
        var trends=DewfordTrendRules002.Advance(Trends,days,ref pending);
        var owner=new CampaignDailyState002(seed,(byte)(unchecked((ushort)(WeatherCycle+days))%4),trends);
        random=pending;
        return owner;
    }
}

public sealed partial class ApplicationGameState
{
    public CampaignDailyState002? DailyState002 {get;internal set;}
}

public sealed partial class TraversalSession
{
    // A missing historical owner gates only the dependent time update. The
    // original save can still be inspected/preserved, without inventing data.
    public string? TimeUpdateBlockedReason002 {get;private set;}
    internal void InitializeDailyWorld002(uint lottery)
    {
        if(!IsCampaign||!_world.IsFreshNewGame||GameState.DailyState002 is null)
            throw new InvalidOperationException("Daily initialization requires its new-game owner.");
        _world.SetVar("VAR_DAYS",0);
        _world.SetVar("VAR_MIRAGE_RND_H",0);_world.SetVar("VAR_MIRAGE_RND_L",0);
        SetLottery002(lottery);
        _world.SetVar("VAR_POKELOT_PRIZE_ITEM",0);
        foreach(string variable in SourceDailyCalendarRules002.NumberOneThresholds.Keys)_world.SetVar(variable,0);
        _world.SetVar("VAR_FRONTIER_MANIAC_FACILITY",0);
        _world.SetVar("VAR_FRONTIER_GAMBLER_CHALLENGE",0);
        // ResetMapFlags has already established its own VAR_BIRCH_STATE.
    }
    private void SetLottery002(uint number)
    {
        _world.SetVar("VAR_POKELOT_RND1",(ushort)number);
        _world.SetVar("VAR_POKELOT_RND2",(ushort)(number>>16));
    }
    private static int SourceDay002(long seconds)
    {
        // RtcCalcLocalTime stores the day in s16. Expansion compares that
        // promoted signed value to the u16 VAR_DAYS before calculating delta.
        long day=WorldClock.Minute002(seconds)/1440;
        if(seconds<0&&WorldClock.Minute002(seconds)%1440!=0)day--;
        return unchecked((short)day);
    }
}
