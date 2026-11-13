using Emerald.Core;
using Emerald.World;
using MapPosition=Emerald.World.MapPosition;

namespace Emerald.Application;

public sealed record BerryPlotView002(string Map,string LocalId,int PlotId,ushort X,ushort Y,BerryTreeState002 Tree)
{
    public BerryVisualState002 Visual {get;init;}=new(Tree.Berry,Tree.Stage,0,Tree.Stage!=BerryStage002.Empty,false,null);
}

public sealed partial class TraversalSession
{
    private MapPosition? _berryCameraFocus002;
    private string? _berryVisualMap002;
    private readonly Dictionary<int,BerryPlotAnimation002> _berryAnimations002=[];
    public IReadOnlyList<BerryPlotView002> ActiveBerryPlots002()
    {
        var plots=_world.Maps.Find(_world.CurrentMap)!.Objects.Where(o=>o.BerryPlotId002.HasValue);
        var views=new List<BerryPlotView002>();
        foreach(var plot in plots)
        {
            if(_objects.Find(plot.LocalId) is not {IsInvisible:false} actor) continue;
            int id=plot.BerryPlotId002!.Value;
            var view=new BerryPlotView002(_world.CurrentMap,plot.LocalId,id,actor.X,actor.Y,_world.BerryPlot002(id));
            if(_berryVisualMap002==view.Map && _berryAnimations002.TryGetValue(id,out var animation))
                view=view with{Visual=animation.Snapshot};
            views.Add(view);
        }
        return views;
    }
    private bool IsBerrySparkling002(int plotId)=>_berryVisualMap002==_world.CurrentMap &&
        _berryAnimations002.TryGetValue(plotId,out var animation) && animation.Snapshot.Sparkling;
    private void MarkBerryPicked002(int plotId)
    {
        if(_berryVisualMap002==_world.CurrentMap && _berryAnimations002.TryGetValue(plotId,out var animation))
            animation.JustPicked();
    }
    private void TickBerryVisuals002()
    {
        if(!IsCampaign || Events?.WallyTutorial002?.IsActive==true || Events?.TrainerBattles?.Phase==TrainerCampaignPhase098.Active) return;
        if(_berryVisualMap002!=_world.CurrentMap)
        {
            _berryVisualMap002=_world.CurrentMap;
            _berryAnimations002.Clear();
        }
        foreach(var plot in ActiveBerryPlots002())
        {
            if(_berryAnimations002.TryGetValue(plot.PlotId,out var animation)) animation.Tick(plot.Tree);
            else _berryAnimations002.Add(plot.PlotId,new(plot.Tree));
        }
    }
    private void ObserveBerryCamera002()
    {
        if(!IsCampaign || _berryCameraFocus002==_world.Position) return;
        _berryCameraFocus002=_world.Position;
        foreach(var plot in ActiveBerryPlots002())
            if(plot.Tree.StopGrowth && Math.Abs(plot.X-_world.Position.X)<=7 && Math.Abs(plot.Y-_world.Position.Y)<=4)
                _world.SetBerryPlot002(plot.PlotId,BerryGrowthRules002.Seen(plot.Tree));
    }
    private int _berryFieldFrames002;
    private bool _berryTimeDeferred002;
    private bool BerryFieldOwnsTime002=>Events?.IsActive!=true && !WildOwnsInput && !RecoveryOwnsInput && Truck?.Snapshot.InputLocked!=true;
    private void TickBerryTime002()
    {
        // Battle borrows Application's stream. Do not interleave field yield
        // draws with committed combat actions or scripted temporary owners.
        if(!IsCampaign || !BerryFieldOwnsTime002) return;
        if(_berryTimeDeferred002 || ++_berryFieldFrames002>=8192)
        { _berryFieldFrames002=0; _berryTimeDeferred002=false; ProcessBerryTime002(); }
        if(_remaining==0) ObserveBerryCamera002();
    }
    // field_specials.c InPokemonCenter uses this exact list, not an indoor
    // suffix heuristic (the League and communication rooms are included).
    private static readonly HashSet<string> BerryTimeDeferredMaps002=new(StringComparer.Ordinal)
    {
        "MAP_OLDALE_TOWN_POKEMON_CENTER_1F","MAP_DEWFORD_TOWN_POKEMON_CENTER_1F",
        "MAP_LAVARIDGE_TOWN_POKEMON_CENTER_1F","MAP_FALLARBOR_TOWN_POKEMON_CENTER_1F",
        "MAP_VERDANTURF_TOWN_POKEMON_CENTER_1F","MAP_PACIFIDLOG_TOWN_POKEMON_CENTER_1F",
        "MAP_PETALBURG_CITY_POKEMON_CENTER_1F","MAP_SLATEPORT_CITY_POKEMON_CENTER_1F",
        "MAP_MAUVILLE_CITY_POKEMON_CENTER_1F","MAP_RUSTBORO_CITY_POKEMON_CENTER_1F",
        "MAP_FORTREE_CITY_POKEMON_CENTER_1F","MAP_LILYCOVE_CITY_POKEMON_CENTER_1F",
        "MAP_MOSSDEEP_CITY_POKEMON_CENTER_1F","MAP_SOOTOPOLIS_CITY_POKEMON_CENTER_1F",
        "MAP_EVER_GRANDE_CITY_POKEMON_CENTER_1F","MAP_EVER_GRANDE_CITY_POKEMON_LEAGUE_1F",
        "MAP_BATTLE_FRONTIER_POKEMON_CENTER_1F","MAP_BATTLE_COLOSSEUM_2P","MAP_TRADE_CENTER",
        "MAP_RECORD_CORNER","MAP_BATTLE_COLOSSEUM_4P","MAP_UNDEFINED"
    };
    internal bool ProcessBerryTime002(CampaignClockStateV2? sampled=null)
    {
        if(!BerryFieldOwnsTime002) { _berryTimeDeferred002=true; return false; }
        if(!IsCampaign || Events?.ClockState is not {} clock || !clock.Configured ||
            !_world.HasFlag("FLAG_SYS_CLOCK_SET") || BerryTimeDeferredMaps002.Contains(_world.CurrentMap)) return false;
        sampled??=clock.Capture002();
        WorldClock.Validate002(sampled);
        TimeUpdateBlockedReason002=null;
        int day=SourceDay002(sampled.AbsoluteSeconds);
        int previousDay=_world.GetVar("VAR_DAYS");
        if(previousDay is <0 or >65535)throw new InvalidDataException("The daily cursor must be a native u16.");
        ushort days=day>previousDay?checked((ushort)(day-previousDay)):(ushort)0;
        long elapsed=clock.ElapsedBerryMinutes002(sampled.AbsoluteSeconds);
        if(days==0&&elapsed<=0)return false;
        if(days>0&&GameState.DailyState002 is null)
        {
            TimeUpdateBlockedReason002="Daily update needs the historical Dewford/RNG owner, absent from this save. Time-dependent state was left unchanged.";
            return false;
        }
        if(days>0&&Party.Slots.Any(mon=>mon is not null&&mon.Pokerus is null))
        {
            TimeUpdateBlockedReason002="Daily update needs explicit party Pokerus bytes; unknown historical values were preserved.";
            return false;
        }
        if(days>0&&(GameState.Television002 is null||_world.HasFlag("FLAG_SYS_GAME_CLEAR")))
        {
            TimeUpdateBlockedReason002="Daily TV records are absent or outside the verified opening profile; no daily state or counters were discarded.";
            return false;
        }
        var random=GameState.Random;
        var daily=days>0?GameState.DailyState002!.Advance(days,ref random):GameState.DailyState002;
        uint lottery=0,mirage=0;
        Dictionary<string,int>? dailyVariables=null;
        var television=GameState.Television002;
        if(days>0)
        {
            int Read16(string symbol)
            {
                int value=_world.GetVar(symbol);
                return value is >=0 and <=65535?value:throw new InvalidDataException("Invalid daily source variable: "+symbol);
            }
            mirage=SourceDailyCalendarRules002.AdvanceLocal((uint)((Read16("VAR_MIRAGE_RND_H")<<16)|Read16("VAR_MIRAGE_RND_L")),days);
            // TV resolves WorldOfMasters, then NumberOne before the counters
            // reset. This opening profile has known-empty news/outbreaks.
            television=SourceTelevisionRules002.Daily(television!,SourceDailyCalendarRules002.NumberOneThresholds.Keys
                .Select(name=>checked((ushort)Read16(name))).ToArray(),SourceSteps002(),
                GameState.PlayerIdentity!.OriginalTrainerId,PlayerName);
            dailyVariables=new(StringComparer.Ordinal)
            {
                ["VAR_BIRCH_STATE"]=unchecked((ushort)(Read16("VAR_BIRCH_STATE")+days))%7,
                ["VAR_FRONTIER_MANIAC_FACILITY"]=unchecked((ushort)(Read16("VAR_FRONTIER_MANIAC_FACILITY")+days))%10,
                ["VAR_FRONTIER_GAMBLER_CHALLENGE"]=unchecked((ushort)(Read16("VAR_FRONTIER_GAMBLER_CHALLENGE")+days))%12,
                ["VAR_DAYS"]=day,["VAR_MIRAGE_RND_H"]=(ushort)(mirage>>16),["VAR_MIRAGE_RND_L"]=(ushort)mirage
            };
            foreach(string variable in SourceDailyCalendarRules002.NumberOneThresholds.Keys)
            { _=Read16(variable);dailyVariables.Add(variable,0); }
            lottery=SourceDailyCalendarRules002.AdvanceLocal(random.Next16(),days);
        }
        var next=elapsed>0?BerryGrowthRules002.AdvanceAll(_world.BerryPlots002,elapsed,ref random):_world.BerryPlots002;
        // All potentially failing calculation/validation precedes the commit.
        _world.RestoreBerryPlots002(next);
        if(days>0)
        {
            foreach(var pair in dailyVariables!)_world.SetVar(pair.Key,pair.Value);
            SetLottery002(lottery);
            foreach(string flag in SourceDailyCalendarRules002.DailyFlags)_world.ClearFlag(flag);
            for(int bit=0x920;bit<=0x95f;bit++)_world.ClearFlag("FLAG_NATIVE_BIT_"+bit);
            _world.SetFlag("FLAG_SYS_SHOAL_ITEM");
            for(int slot=0;slot<PartyState.MaxPartySize;slot++)
                if(Party.Slots[slot] is {} member)
                    Party.UpdateSlot(slot,mon=>mon with{Pokerus=SourceDailyCalendarRules002.AdvancePokerus(member.Pokerus!.Value,days)});
            GameState.DailyState002=daily;
            GameState.Television002=television;
        }
        GameState.Random=random;
        if(elapsed>0)clock.CommitBerryTime002(sampled.AbsoluteSeconds);
        return true;
    }
}
