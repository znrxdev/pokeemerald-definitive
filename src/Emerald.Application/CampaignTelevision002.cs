using Emerald.Core;

namespace Emerald.Application;

public sealed partial class ApplicationGameState
{
    public TelevisionState? Television {get;internal set;}
    public string? TelevisionRestriction {get;internal set;}
    internal void QuitSourceShop(IReadOnlyList<TvPurchase> purchases,string map,string name,bool champion)
    {
        if(Television is null)
        {
            TelevisionRestriction="Historical TV records are unknown; no show history or RNG was invented.";
            return;
        }
        if(champion)throw new NotSupportedException("Post-Champion news require their own source TV contract.");
        var random=Random;
        var next=TelevisionRules.QuitShop(Television,purchases,map,
            TelevisionRules.ShopSection(map),PlayerIdentity!.OriginalTrainerId,name,ref random);
        Television=next;Random=random;TelevisionRestriction=null;
    }
}

public sealed partial class TraversalSession
{
    internal const string TelevisionSteps="GAME_STAT_GAME_STAT_STEPS";
    internal void InitializeTelevisionWorld()
    {
        if(!IsCampaign||!_world.IsFreshNewGame||GameState.Television is null)
            throw new InvalidOperationException("TV world data requires a known NewGame boundary.");
        _world.SetVar(TelevisionSteps,0);
    }
    private uint SourceSteps()
    {
        if(!_world.Vars.TryGetValue(TelevisionSteps,out int steps)||steps is <0 or >0xFFFFFF)
            throw new InvalidDataException("TV needs its explicit native step statistic.");
        return (uint)steps;
    }
    private void RecordTelevisionStep()
    {
        if(GameState.Television is not null)
            _world.SetVar(TelevisionSteps,(int)Math.Min(SourceSteps()+1,0xFFFFFFu));
    }
    private void RecordWildTelevisionStart()
    {
        if(GameState.Television is null)return;
        int count=_world.GetVar("VAR_DAILY_WILDS");
        if(count is <0 or >65535)throw new InvalidDataException("Invalid native daily wild counter.");
        _world.SetVar("VAR_DAILY_WILDS",unchecked((ushort)(count+1)));
    }
    private void FinishWildTelevision()
    {
        if(WildBattle is not {} battle||battle.FatalFailure is not null)return;
        if(_world.HasFlag("FLAG_SYS_GAME_CLEAR"))
            throw new NotSupportedException("Post-Champion capture news/outbreaks are not represented by the opening TV contract.");
        if(GameState.Television is null){battle.CompleteTelevision(0,0,PlayerName);return;}
        ushort? region = LandWildEncounter.FindRegionMapSection(_world.CurrentMap)
            ?? CampaignSummaryMetadata.Instance.LocationId(Catalogue.Find(_world.CurrentMap));
        battle.CompleteTelevision(SourceSteps(), region is <= byte.MaxValue ? (byte)region.Value : null, PlayerName);
    }
}

public sealed partial class EncounterBattleSession
{
    private readonly Dictionary<ItemId,byte> _televisionAttempts=[];
    private bool _televisionSettled;
    private void RecordCaptureAttemptTv(ItemId ball)=>_televisionAttempts[ball]=
        (byte)Math.Min(255,_televisionAttempts.GetValueOrDefault(ball)+1);
    internal void CompleteTelevision(uint steps,byte? location,string name)
    {
        if(_televisionSettled||FatalFailure is not null||Outcome==EncounterOutcome.Interrupted)return;
        if(RewardsPending||Outcome is EncounterOutcome.Active or EncounterOutcome.AwaitingForcedSwitch)
            throw new InvalidOperationException("TV needs a settled encounter and its real capture placement.");
        if(_state.Television is not {} tv)
        {
            _state.TelevisionRestriction="Historical TV records are unknown; capture did not invent previous records.";
            _televisionSettled=true;return;
        }
        var caught=Outcome==EncounterOutcome.Captured?CaughtPokemon:null;
        if(Outcome==EncounterOutcome.Captured&&caught is null)
            throw new InvalidOperationException("TV cannot publish a missing caught Pokémon.");
        if (location is null)
        {
            _state.TelevisionRestriction = "This map has no television region. Battle rewards remain recorded.";
            _televisionSettled = true;
            return;
        }
        ushort attempts=checked((ushort)_televisionAttempts.Values.Sum(n=>(int)n));
        ushort species=checked((ushort)Battle.Opponent.Species);
        var next=TelevisionRules.EndBattle(tv,(ushort)Session.ActivePokemon.Pokemon.Species,species,
            caught is null?null:(ushort)caught.Pokemon.Species,caught?.Nickname,SpeciesCatalog.Get((SpeciesId)species).Name,
            caught?.Origin005?.BallId??0,attempts,Outcome switch{EncounterOutcome.Won=>(byte)1,
                EncounterOutcome.OpponentEscaped=>(byte)6,_=>(byte)0},location.Value,steps,
            _state.PlayerIdentity!.OriginalTrainerId,name);
        _state.Television=next;_state.TelevisionRestriction=null;_televisionSettled=true;
    }
}
