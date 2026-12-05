using Emerald.Core;

namespace Emerald.Application;

public sealed partial class ApplicationGameState
{
    public TelevisionState002? Television002 {get;internal set;}
    public string? TelevisionRestriction002 {get;internal set;}
    internal void QuitSourceShop002(IReadOnlyList<TvPurchase002> purchases,string map,string name,bool champion)
    {
        if(Television002 is null)
        {
            TelevisionRestriction002="Historical TV records are unknown; no show history or RNG was invented.";
            return;
        }
        if(champion)throw new NotSupportedException("Post-Champion news require their own source TV contract.");
        var random=Random;
        var next=SourceTelevisionRules002.QuitShop(Television002,purchases,map,
            SourceTelevisionRules002.ShopSection(map),PlayerIdentity!.OriginalTrainerId,name,ref random);
        Television002=next;Random=random;TelevisionRestriction002=null;
    }
}

public sealed partial class TraversalSession
{
    internal const string TelevisionSteps002="GAME_STAT_GAME_STAT_STEPS";
    internal void InitializeTelevisionWorld002()
    {
        if(!IsCampaign||!_world.IsFreshNewGame||GameState.Television002 is null)
            throw new InvalidOperationException("TV world data requires a known NewGame boundary.");
        _world.SetVar(TelevisionSteps002,0);
    }
    private uint SourceSteps002()
    {
        if(!_world.Vars.TryGetValue(TelevisionSteps002,out int steps)||steps is <0 or >0xFFFFFF)
            throw new InvalidDataException("TV needs its explicit native step statistic.");
        return (uint)steps;
    }
    private void RecordTelevisionStep002()
    {
        if(GameState.Television002 is not null)
            _world.SetVar(TelevisionSteps002,(int)Math.Min(SourceSteps002()+1,0xFFFFFFu));
    }
    private void RecordWildTelevisionStart002()
    {
        if(GameState.Television002 is null)return;
        int count=_world.GetVar("VAR_DAILY_WILDS");
        if(count is <0 or >65535)throw new InvalidDataException("Invalid native daily wild counter.");
        _world.SetVar("VAR_DAILY_WILDS",unchecked((ushort)(count+1)));
    }
    private void FinishWildTelevision002()
    {
        if(WildBattle is not {} battle||battle.FatalFailure006 is not null)return;
        if(_world.HasFlag("FLAG_SYS_GAME_CLEAR"))
            throw new NotSupportedException("Post-Champion capture news/outbreaks are not represented by the opening TV contract.");
        if(GameState.Television002 is null){battle.CompleteTelevision002(0,0,PlayerName);return;}
        ushort? region = LandWildEncounter067.FindRegionMapSection(_world.CurrentMap)
            ?? CampaignSummaryMetadata005.Instance.LocationId(Catalogue.Find(_world.CurrentMap));
        battle.CompleteTelevision002(SourceSteps002(), region is <= byte.MaxValue ? (byte)region.Value : null, PlayerName);
    }
}

public sealed partial class EncounterBattleSession067
{
    private readonly Dictionary<ItemId,byte> _televisionAttempts002=[];
    private bool _televisionSettled002;
    private void RecordCaptureAttemptTv002(ItemId ball)=>_televisionAttempts002[ball]=
        (byte)Math.Min(255,_televisionAttempts002.GetValueOrDefault(ball)+1);
    internal void CompleteTelevision002(uint steps,byte? location,string name)
    {
        if(_televisionSettled002||FatalFailure006 is not null||Outcome==EncounterOutcome.Interrupted)return;
        if(RewardsPending||Outcome is EncounterOutcome.Active or EncounterOutcome.AwaitingForcedSwitch)
            throw new InvalidOperationException("TV needs a settled encounter and its real capture placement.");
        if(_state.Television002 is not {} tv)
        {
            _state.TelevisionRestriction002="Historical TV records are unknown; capture did not invent previous records.";
            _televisionSettled002=true;return;
        }
        var caught=Outcome==EncounterOutcome.Captured?CaughtPokemon006:null;
        if(Outcome==EncounterOutcome.Captured&&caught is null)
            throw new InvalidOperationException("TV cannot publish a missing caught Pokémon.");
        if (location is null)
        {
            _state.TelevisionRestriction002 = "This map has no television region. Battle rewards remain recorded.";
            _televisionSettled002 = true;
            return;
        }
        ushort attempts=checked((ushort)_televisionAttempts002.Values.Sum(n=>(int)n));
        ushort species=checked((ushort)Battle.Opponent.Species);
        var next=SourceTelevisionRules002.EndBattle(tv,(ushort)Session.ActivePokemon.Pokemon.Species,species,
            caught is null?null:(ushort)caught.Pokemon.Species,caught?.Nickname,SpeciesCatalog.Get((SpeciesId)species).Name,
            caught?.Origin005?.BallId??0,attempts,Outcome switch{EncounterOutcome.Won=>(byte)1,
                EncounterOutcome.OpponentEscaped=>(byte)6,_=>(byte)0},location.Value,steps,
            _state.PlayerIdentity!.OriginalTrainerId,name);
        _state.Television002=next;_state.TelevisionRestriction002=null;_televisionSettled002=true;
    }
}
