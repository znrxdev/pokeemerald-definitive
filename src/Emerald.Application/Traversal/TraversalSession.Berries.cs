using Emerald.Core;
using Emerald.World;
using MapPosition=Emerald.World.MapPosition;

namespace Emerald.Application;

public sealed record BerryPlotView(string Map,string LocalId,int PlotId,ushort X,ushort Y,BerryTreeState Tree)
{
    public BerryVisualState Visual {get;init;}=new(Tree.Berry,Tree.Stage,0,Tree.Stage!=BerryStage.Empty,false,null);
}

public sealed partial class TraversalSession
{
    private MapPosition? _berryCameraFocus;
    private string? _berryVisualMap;
    private readonly Dictionary<int,BerryPlotAnimation> _berryAnimations=[];
    public IReadOnlyList<BerryPlotView> ActiveBerryPlots()
    {
        var plots=_world.Maps.Find(_world.CurrentMap)!.Objects.Where(o=>o.BerryPlotId.HasValue);
        var views=new List<BerryPlotView>();
        foreach(var plot in plots)
        {
            if(_objects.Find(plot.LocalId) is not {IsInvisible:false} actor) continue;
            int id=plot.BerryPlotId!.Value;
            var view=new BerryPlotView(_world.CurrentMap,plot.LocalId,id,actor.X,actor.Y,_world.BerryPlot(id));
            if(_berryVisualMap==view.Map && _berryAnimations.TryGetValue(id,out var animation))
                view=view with{Visual=animation.Snapshot};
            views.Add(view);
        }
        return views;
    }
    private bool IsBerrySparkling(int plotId)=>_berryVisualMap==_world.CurrentMap &&
        _berryAnimations.TryGetValue(plotId,out var animation) && animation.Snapshot.Sparkling;
    private void MarkBerryPicked(int plotId)
    {
        if(_berryVisualMap==_world.CurrentMap && _berryAnimations.TryGetValue(plotId,out var animation))
            animation.JustPicked();
    }
    private void TickBerryVisuals()
    {
        if(!IsCampaign || Events?.WallyTutorial?.IsActive==true || Events?.TrainerBattles?.Phase==TrainerCampaignPhase.Active) return;
        if(_berryVisualMap!=_world.CurrentMap)
        {
            _berryVisualMap=_world.CurrentMap;
            _berryAnimations.Clear();
        }
        foreach(var plot in ActiveBerryPlots())
        {
            if(_berryAnimations.TryGetValue(plot.PlotId,out var animation)) animation.Tick(plot.Tree);
            else _berryAnimations.Add(plot.PlotId,new(plot.Tree));
        }
    }
    private void ObserveBerryCamera()
    {
        if(!IsCampaign || _berryCameraFocus==_world.Position) return;
        _berryCameraFocus=_world.Position;
        foreach(var plot in ActiveBerryPlots())
            if(plot.Tree.StopGrowth && Math.Abs(plot.X-_world.Position.X)<=7 && Math.Abs(plot.Y-_world.Position.Y)<=4)
                _world.SetBerryPlot(plot.PlotId,BerryGrowthRules.Seen(plot.Tree));
    }
    private int _berryFieldFrames;
    private bool _berryTimeDeferred;
    private bool BerryFieldOwnsTime=>Events?.IsActive!=true && !WildOwnsInput && !RecoveryOwnsInput && Truck?.Snapshot.InputLocked!=true;
    private void TickBerryTime()
    {
        // Battle borrows Application's stream. Do not interleave field yield
        // draws with committed combat actions or scripted temporary owners.
        if(!IsCampaign || !BerryFieldOwnsTime) return;
        if(_berryTimeDeferred || ++_berryFieldFrames>=8192)
        { _berryFieldFrames=0; _berryTimeDeferred=false; ProcessBerryTime(); }
        if(_remaining==0) ObserveBerryCamera();
    }
    // field_specials.c InPokemonCenter uses this exact list, not an indoor
    // suffix heuristic (the League and communication rooms are included).
    private static readonly HashSet<string> BerryTimeDeferredMaps=new(StringComparer.Ordinal)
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
    internal bool ProcessBerryTime(CampaignClockSnapshot? sampled=null, bool fromFieldEvent = false)
    {
        if(!BerryFieldOwnsTime && !(fromFieldEvent && !WildOwnsInput && !RecoveryOwnsInput && Truck?.Snapshot.InputLocked != true)) { _berryTimeDeferred=true; return false; }
        if(!IsCampaign || Events?.ClockState is not {} clock || !clock.Configured ||
            !_world.HasFlag("FLAG_SYS_CLOCK_SET") || BerryTimeDeferredMaps.Contains(_world.CurrentMap)) return false;
        sampled??=clock.Capture();
        WorldClock.Validate(sampled);
        TimeUpdateBlockedReason=null;
        int day=SourceDay(sampled.AbsoluteSeconds);
        int previousDay=_world.GetVar("VAR_DAYS");
        if(previousDay is <0 or >65535)throw new InvalidDataException("The daily cursor must be a native u16.");
        ushort days=day>previousDay?checked((ushort)(day-previousDay)):(ushort)0;
        long elapsed=clock.ElapsedBerryMinutes(sampled.AbsoluteSeconds);
        if(days==0&&elapsed<=0)return false;
        if(days>0&&GameState.DailyState is null)
        {
            TimeUpdateBlockedReason="Daily update needs the historical Dewford/RNG owner, absent from this save. Time-dependent state was left unchanged.";
            return false;
        }
        if(days>0&&Party.Slots.Any(mon=>mon is not null&&mon.Pokerus is null))
        {
            TimeUpdateBlockedReason="Daily update needs explicit party Pokerus bytes; unknown historical values were preserved.";
            return false;
        }
        if(days>0&&(GameState.Television is null||_world.HasFlag("FLAG_SYS_GAME_CLEAR")))
        {
            TimeUpdateBlockedReason="Daily TV records are absent or outside the verified opening profile; no daily state or counters were discarded.";
            return false;
        }
        var random=GameState.Random;
        var daily=days>0?GameState.DailyState!.Advance(days,ref random):GameState.DailyState;
        uint lottery=0,mirage=0;
        Dictionary<string,int>? dailyVariables=null;
        var television=GameState.Television;
        if(days>0)
        {
            int Read16(string symbol)
            {
                int value=_world.GetVar(symbol);
                return value is >=0 and <=65535?value:throw new InvalidDataException("Invalid daily source variable: "+symbol);
            }
            mirage=DailyCalendarRules.AdvanceLocal((uint)((Read16("VAR_MIRAGE_RND_H")<<16)|Read16("VAR_MIRAGE_RND_L")),days);
            // TV resolves WorldOfMasters, then NumberOne before the counters
            // reset. This opening profile has known-empty news/outbreaks.
            television=TelevisionRules.Daily(television!,DailyCalendarRules.NumberOneThresholds.Keys
                .Select(name=>checked((ushort)Read16(name))).ToArray(),SourceSteps(),
                GameState.PlayerIdentity!.OriginalTrainerId,PlayerName);
            dailyVariables=new(StringComparer.Ordinal)
            {
                ["VAR_BIRCH_STATE"]=unchecked((ushort)(Read16("VAR_BIRCH_STATE")+days))%7,
                ["VAR_FRONTIER_MANIAC_FACILITY"]=unchecked((ushort)(Read16("VAR_FRONTIER_MANIAC_FACILITY")+days))%10,
                ["VAR_FRONTIER_GAMBLER_CHALLENGE"]=unchecked((ushort)(Read16("VAR_FRONTIER_GAMBLER_CHALLENGE")+days))%12,
                ["VAR_DAYS"]=day,["VAR_MIRAGE_RND_H"]=(ushort)(mirage>>16),["VAR_MIRAGE_RND_L"]=(ushort)mirage
            };
            foreach(string variable in DailyCalendarRules.NumberOneThresholds.Keys)
            { _=Read16(variable);dailyVariables.Add(variable,0); }
            lottery=DailyCalendarRules.AdvanceLocal(random.Next16(),days);
        }
        var next=elapsed>0?BerryGrowthRules.AdvanceAll(_world.BerryPlots,elapsed,ref random):_world.BerryPlots;
        // All potentially failing calculation/validation precedes the commit.
        _world.RestoreBerryPlots(next);
        if(days>0)
        {
            foreach(var pair in dailyVariables!)_world.SetVar(pair.Key,pair.Value);
            SetLottery(lottery);
            foreach(string flag in DailyCalendarRules.DailyFlags)_world.ClearFlag(flag);
            for(int bit=0x920;bit<=0x95f;bit++)_world.ClearFlag("FLAG_NATIVE_BIT_"+bit);
            _world.SetFlag("FLAG_SYS_SHOAL_ITEM");
            for(int slot=0;slot<PartyState.MaxPartySize;slot++)
                if(Party.Slots[slot] is {} member)
                    Party.UpdateSlot(slot,mon=>mon with{Pokerus=PokerusRules.AdvanceDays(member.Pokerus!.Value,days)});
            GameState.DailyState=daily;
            GameState.Television=television;
        }
        GameState.Random=random;
        if(elapsed>0)clock.CommitBerryTime(sampled.AbsoluteSeconds);
        return true;
    }
}
