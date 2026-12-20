using Emerald.Core;
using Emerald.World;

namespace Emerald.Application;

/// <summary>Explicit provenance for the native daily RNG segment and known
/// scalar fields. TV records, outbreak state and form timers are not implied.</summary>
public sealed class CampaignDailyState
{
    public const string Contract="native-daily-rng-known-fields-v1";
    public uint DailySeed {get;}
    public byte WeatherCycle {get;}
    public IReadOnlyList<DewfordTrendState> Trends {get;}
    private CampaignDailyState(uint seed,byte weather,IReadOnlyList<DewfordTrendState> trends)
    {
        if(weather>3)throw new InvalidDataException("Invalid weather cycle.");
        DewfordTrendRules.Validate(trends);
        DailySeed=seed;WeatherCycle=weather;Trends=Array.AsReadOnly(trends.ToArray());
    }
    internal static CampaignDailyState Restore(uint seed,byte weather,IReadOnlyList<DewfordTrendState> trends)
        =>new(seed,weather,trends);
    internal static (CampaignDailyState State,uint Lottery) Initialize(ref Sfc32Random random)
    {
        var pending=random;
        var trends=DewfordTrendRules.Initialize(ref pending);
        uint lottery=pending.Next32(); // new_game.c ResetLotteryCorner
        uint seed=pending.Next32();    // clock.c UpdateDailySeed follows
        var owner=new CampaignDailyState(seed,0,trends);
        random=pending;
        return(owner,lottery);
    }
    internal (CampaignDailyState State, bool Accepted) ProposeTrend(ushort first, ushort second,
        bool firstSubmission, ref Sfc32Random random)
    {
        var result = DewfordTrendRules.Propose(Trends, first, second, firstSubmission, ref random);
        return (new CampaignDailyState(DailySeed, WeatherCycle, result.Trends), result.Accepted);
    }

    internal CampaignDailyState Advance(ushort days,ref Sfc32Random random)
    {
        if(days==0)return this;
        var pending=random;
        uint seed=pending.Next32();
        var trends=DewfordTrendRules.Advance(Trends,days,ref pending);
        var owner=new CampaignDailyState(seed,(byte)(unchecked((ushort)(WeatherCycle+days))%4),trends);
        random=pending;
        return owner;
    }
}

public sealed partial class ApplicationGameState
{
    public CampaignDailyState? DailyState {get;internal set;}
}

public sealed partial class TraversalSession
{
    // A missing historical owner gates only the dependent time update. The
    // original save can still be inspected/preserved, without inventing data.
    public string? TimeUpdateBlockedReason {get;private set;}
    internal void InitializeDailyWorld(uint lottery)
    {
        if(!IsCampaign||!_world.IsFreshNewGame||GameState.DailyState is null)
            throw new InvalidOperationException("Daily initialization requires its new-game owner.");
        _world.SetVar("VAR_DAYS",0);
        _world.SetVar("VAR_MIRAGE_RND_H",0);_world.SetVar("VAR_MIRAGE_RND_L",0);
        SetLottery(lottery);
        _world.SetVar("VAR_POKELOT_PRIZE_ITEM",0);
        foreach(string variable in DailyCalendarRules.NumberOneThresholds.Keys)_world.SetVar(variable,0);
        _world.SetVar("VAR_FRONTIER_MANIAC_FACILITY",0);
        _world.SetVar("VAR_FRONTIER_GAMBLER_CHALLENGE",0);
        // ResetMapFlags has already established its own VAR_BIRCH_STATE.
    }
    private void SetLottery(uint number)
    {
        _world.SetVar("VAR_POKELOT_RND1",(ushort)number);
        _world.SetVar("VAR_POKELOT_RND2",(ushort)(number>>16));
    }
    private static int SourceDay(long seconds)
    {
        // RtcCalcLocalTime stores the day in s16. Expansion compares that
        // promoted signed value to the u16 VAR_DAYS before calculating delta.
        long day=WorldClock.Minute(seconds)/1440;
        if(seconds<0&&WorldClock.Minute(seconds)%1440!=0)day--;
        return unchecked((short)day);
    }
}
