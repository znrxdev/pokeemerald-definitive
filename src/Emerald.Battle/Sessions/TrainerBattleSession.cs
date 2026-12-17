using Emerald.Core;

namespace Emerald.Battle;

public enum TrainerBattlePhase : byte { Active, AwaitingForcedPlayerSwitch, AwaitingMoveLearning, Won, Lost, AwaitingSimultaneousReplacement, Draw, AwaitingProgression }
public sealed record TrainerExperienceAward(int TrainerSlot,int PlayerSlot,uint Experience);
public sealed record TrainerItemTurn(bool Accepted,string Reason,TurnResult? Turn=null);

/// <summary>
/// Deterministic bounded trainer action policy used by the current migration
/// fixture. It is intentionally not presented as complete Expansion AI.
/// </summary>
public interface ITrainerActionPolicy
{
    MoveId SelectMove(BattleState battle);
}

public sealed class FirstAvailableDamagingMovePolicy : ITrainerActionPolicy
{
    public MoveId SelectMove(BattleState battle)
        => battle.RequiresStruggle(false)?MoveId.Struggle:battle.OpponentPp.Where(pair=>battle.CanSelectMove(pair.Key,false))
            .OrderBy(pair=>MoveCatalog.Get(pair.Key).Category==MoveCategory.Status).First().Key;
}

/// <summary>Owns distinct player/trainer parties while reusing the existing BattleState VM.</summary>
public sealed partial class TrainerBattleSession
{
    private readonly ITrainerActionPolicy _actionPolicy;
    private readonly HashSet<int> _rewardedTrainerSlots = [];
    private readonly HashSet<int> _participatingPlayerSlots = [];
    private readonly HashSet<int> _sentOutTrainerSlots=[];
    public IReadOnlyCollection<int> SentOutTrainerSlots=>Array.AsReadOnly(_sentOutTrainerSlots.Order().ToArray());
    private readonly Dictionary<int, MoveLearningSession> _pendingInactiveMoveLearning = [];

    public TrainerBattleSession(PartyState playerParty, string trainerSymbol, ITrainerActionPolicy? actionPolicy = null,
        IEnumerable<LevelUpMove>? playerLevelUpLearnset = null)
        :this(playerParty,trainerSymbol,TrainerPartyFactory.Create(TrainerCatalog.Get(trainerSymbol)),actionPolicy,playerLevelUpLearnset,"Legacy bounded factory; source identity generation not certified"){}

    /// <summary>Controlled Rick projection; supplied local RNG is not a certified native CRC/OTID seed.</summary>
    public TrainerBattleSession(PartyState playerParty,TrainerPartyProjection projection,ITrainerActionPolicy actionPolicy,
        IEnumerable<LevelUpMove>? playerLevelUpLearnset=null)
        :this(playerParty,"TRAINER_RICK",ProjectedParty("TRAINER_RICK",projection,allowUntaggedFixture:true),actionPolicy,playerLevelUpLearnset,projection.Scope){}

    /// <summary>Explicit projected party boundary for source-backed campaign providers; no fallback generation.</summary>
    public TrainerBattleSession(PartyState playerParty,string trainerSymbol,TrainerPartyProjection projection,ITrainerActionPolicy actionPolicy,
        IEnumerable<LevelUpMove>? playerLevelUpLearnset=null)
        :this(playerParty,trainerSymbol,ProjectedParty(trainerSymbol,projection),actionPolicy,playerLevelUpLearnset,projection.Scope){}

    private static PartyState ProjectedParty(string trainerSymbol,TrainerPartyProjection projection,bool allowUntaggedFixture=false)
    {
        if(projection.SourceTrainerSymbol!=trainerSymbol&&!(allowUntaggedFixture&&projection.SourceTrainerSymbol is null))throw new InvalidDataException("Projected source party belongs to another trainer.");
        return projection.Party;
    }

    private TrainerBattleSession(PartyState playerParty,string trainerSymbol,PartyState trainerParty,ITrainerActionPolicy? actionPolicy,
        IEnumerable<LevelUpMove>? playerLevelUpLearnset,string scope)
        : this(playerParty, TrainerCatalog.Get(trainerSymbol), trainerParty, actionPolicy, playerLevelUpLearnset, scope) {}

    public TrainerBattleSession(PartyState playerParty, ValidatedTrainerMetadata definition, PartyState trainerParty,
        ITrainerActionPolicy actionPolicy)
        : this(playerParty, definition, trainerParty, actionPolicy, null, "Authored native singles party") {}

    private TrainerBattleSession(PartyState playerParty, ValidatedTrainerMetadata definition, PartyState trainerParty,
        ITrainerActionPolicy? actionPolicy, IEnumerable<LevelUpMove>? playerLevelUpLearnset, string scope)
    {
        PlayerParty = playerParty ?? throw new ArgumentNullException(nameof(playerParty));
        if (PlayerParty.Active is null) throw new ArgumentException("A trainer battle needs an active player Pokémon.", nameof(playerParty));
        Definition = definition;
        if(ReferenceEquals(playerParty,trainerParty)||trainerParty.Active is null||trainerParty.Active.IsFainted)throw new ArgumentException("Distinct usable trainer party required.",nameof(trainerParty));
        TrainerParty = trainerParty;PartyGenerationScope=scope;
        _actionPolicy = actionPolicy ?? new SourceBackedTrainerActionPolicy();
        var player = PlayerParty.Active;
        var trainer = TrainerParty.Active!;
        PlayerLevelUpLearnset = playerLevelUpLearnset?.ToArray();
        Battle = new BattleState(player.Pokemon, trainer.Pokemon, ToMoveIds(player.Moves), ToMoveIds(trainer.Moves), PlayerLevelUpLearnset, deferVictoryRewards: true);
        Battle.ReserveAvailable=playerSide=>(playerSide?PlayerParty:TrainerParty).UsableSlots(includeActive:false).Count>0;
        Battle.SwitchPlayer(player);
        Battle.SwitchOpponent(trainer);
        BeginTrainerMatchup();
    }

    public ValidatedTrainerMetadata Definition { get; }
    public string PartyGenerationScope {get;}
    public PartyState PlayerParty { get; }
    public PartyState TrainerParty { get; }
    public BattleState Battle { get; }
    public TrainerBattlePhase Phase { get; private set; } = TrainerBattlePhase.Active;
    public TurnResult? LastResolvedTurn {get;private set;}
    public TrainerAiDecision? LastTrainerDecision { get; private set; }
    public TrainerSwitchDecision? LastTrainerSwitch {get;private set;}
    public IReadOnlyList<string> ItemTrace => _itemTrace.AsReadOnly();
    public IReadOnlyList<LevelUpMove>? PlayerLevelUpLearnset { get; }
    public int PlayerActiveSlot => PlayerParty.ActiveSlot;
    public int TrainerActiveSlot => TrainerParty.ActiveSlot;
    public bool TrainerHasReserve => TrainerParty.UsableSlots(includeActive: false).Count > 0;
    public IReadOnlyDictionary<int, uint> ExperienceAwardedByTrainerSlot => _experienceAwardedByTrainerSlot;
    public IReadOnlyList<TrainerExperienceAward> ExperienceAwards=>_experienceAwards.AsReadOnly();
    private readonly List<TrainerExperienceAward> _experienceAwards=[];
    public string? ProgressionGap {get;private set;}
    private readonly Dictionary<int, uint> _experienceAwardedByTrainerSlot = [];
    private readonly List<string> _itemTrace = [];
    public IReadOnlyDictionary<int, MoveLearningStatus> PendingInactiveMoveLearning
        => _pendingInactiveMoveLearning.ToDictionary(pair => pair.Key, pair => pair.Value.Status);
    public bool HasPendingMoveLearning
        => Battle.MoveLearning is { Status: not MoveLearningStatus.Completed and not MoveLearningStatus.Cancelled }
           || _pendingInactiveMoveLearning.Values.Any(learning => learning.Status is not MoveLearningStatus.Completed and not MoveLearningStatus.Cancelled);

    public TurnResult ResolveTurn(MoveId playerMove,Sfc32Random random)=>ResolveTurn(playerMove,ref random);
    public bool CanChooseBattleForm(BattleFormRule rule) => Phase == TrainerBattlePhase.Active &&
        Battle.CanActivateBattleForm(0, rule) && SelectTrainerSwitch() is null;

    public TurnResult ResolveTurn(MoveId playerMove,ref Sfc32Random random,BattleFormRule? playerForm = null,
        bool reportRejectedAction = false)
    {
        EnsureActive();
        if(SelectTrainerSwitch() is{} slot)
        {
            if (playerForm is not null)
                throw new BattleFormTurnRejected("Form activation against a voluntary trainer switch requires a reviewed action pair.");
            return ResolveTrainerSwitch(slot,playerMove,ref random,reportRejectedAction);
        }
        var actionRandom=random;var intent=SelectOpponentIntent(ref actionRandom);
        var result = Battle.ResolveTurn(playerMove, ref actionRandom, intent.Move, playerForm, reportRejectedAction);
        random=actionRandom;
        LastTrainerDecision=intent.Decision;LastTrainerSwitch=null;LastResolvedTurn=result;
        CompleteTurn(result);
        return result;
    }

    public TrainerItemTurn UsePlayerItem(InventoryState inventory,ItemId item,int slot,int moveSlot,ref Sfc32Random random,
        ushort? regionMapSection=null)
    {
        EnsureActive();TrainerAiDecision? decision=null;var actionRandom=random;
        if(SelectTrainerSwitch() is not null)throw new NotSupportedException("Trainer switch combined with player item requires a reviewed action pair; no command committed.");
        var committed=BattleItemEffects.CommitPlayerItem(item,slot,moveSlot,PlayerParty,inventory,Battle,()=>
        {
            var intent=SelectOpponentIntent(ref actionRandom);decision=intent.Decision;
            return Battle.PrepareOpponentMove(intent.Move);
        },regionMapSection);
        if(!committed.Applied)return new(false,committed.Reason);
        LastTrainerDecision=decision;
        var turn=Battle.ResolveOpponentResponse(committed.OpponentMove!.Value,ref actionRandom) with {PlayerItem=committed.Presentation};
        random=actionRandom;LastResolvedTurn=turn;CompleteTurn(turn);
        return new(true,committed.Reason,turn);
    }

    private (MoveId Move,TrainerAiDecision? Decision) SelectOpponentIntent(ref Sfc32Random random)
    {
        if(Battle.HasPendingEntryEffects)throw new NotSupportedException("Resolve the pending trainer entry boundary before selecting an opponent action; no command committed.");
        if (Battle.RequiredMove(false) is { } locked) return (locked,null);
        if(_actionPolicy is SourceBackedTrainerActionPolicy source)
        {
            var decision=source.SelectForTurn(Battle, ref random);
            return (decision.Move??throw new InvalidOperationException("Trainer has no usable move."),decision);
        }
        return (_actionPolicy.SelectMove(Battle),null);
    }

    private void CompleteTurn(TurnResult result)
        =>ReconcileBoundary(result.Status);

    private readonly List<EntryPhase> _entryHistory=[];
    public IReadOnlyList<EntryPhase> EntryHistory=>_entryHistory.AsReadOnly();
    /// <summary>Confirmed entry/replacement controller phase, not a synthetic turn.
    /// Reuses BattleState callbacks and the same post-boundary party/progression owner.</summary>
    public IReadOnlyList<EntryPhase> PrepareEntryEvents(ref Sfc32Random random)
    {
        var entries=new List<EntryPhase>();
        while(Phase==TrainerBattlePhase.Active&&Battle.RequiresEntryEvents)
        {
            var phase=Battle.ResolveEntryEvents(ref random)!;entries.Add(phase);_entryHistory.Add(phase);
            ReconcileBoundary(Battle.Status);
        }
        return entries.AsReadOnly();
    }
    private void ReconcileBoundary(BattleStatus status)
    {
        SynchronizePlayer();
        SynchronizeTrainer();
        ApplyHeldItemEffects();
        if (status == BattleStatus.Won)
        {
            var defeatedSlot = TrainerParty.ActiveSlot;
            var defeated = TrainerParty.Active!.Pokemon;
            if(AwardDefeatedTrainerExperience(defeatedSlot, defeated))ResumeAfterProgressionIfReady();
        }
        else if (status == BattleStatus.Lost)
        {
            Phase = PlayerParty.UsableSlots(includeActive: false).Count > 0
                ? TrainerBattlePhase.AwaitingForcedPlayerSwitch
                : TrainerBattlePhase.Lost;
        }
        else if(status==BattleStatus.Draw)
        {
            bool playerAlive=PlayerParty.UsableSlots().Count>0,trainerAlive=TrainerParty.UsableSlots().Count>0;
            if(!playerAlive){Phase=trainerAlive?TrainerBattlePhase.Lost:TrainerBattlePhase.Draw;return;}
            if(AwardDefeatedTrainerExperience(TrainerParty.ActiveSlot,TrainerParty.Active!.Pokemon))ResumeAfterProgressionIfReady();
        }
    }

    private int _hpItemCursor;
    private void ApplyHeldItemEffects()
    {
        while(_hpItemCursor<Battle.HpItemEvents.Count)
        {
            var item=Battle.HpItemEvents[_hpItemCursor++];
            if(item.Actor==1)_itemTrace.Add($"{item.Item}:slot={TrainerParty.ActiveSlot}:recovered={item.HpAfter-item.HpBefore}");
        }
    }

    public TurnResult SwitchPlayer(int slot,Sfc32Random random)=>SwitchPlayer(slot,ref random);
    public TurnResult SwitchPlayer(int slot,ref Sfc32Random random)
    {
        EnsureActive();
        if (slot == PlayerParty.ActiveSlot || !PlayerParty.IsSelectable(slot))
            throw new InvalidOperationException("The selected player switch target is not legal.");
        Battle.ValidateVoluntarySwitch();
        if(SelectTrainerSwitch() is not null)throw new NotSupportedException("Two voluntary switches require a reviewed simultaneous boundary; no command committed.");
        // Select against the still-active player; validate the incoming context
        // before changing identity, HP/PP, party slot or the response RNG.
        var actionRandom=random;var intent=SelectOpponentIntent(ref actionRandom);
        var opponentMove=Battle.PrepareOpponentMove(intent.Move,incomingPlayer:PlayerParty.Slots[slot]!);
        var pursuit = Battle.BeginPursuitSwitch(opponentMove, player: false, ref actionRandom);
        if (Battle.Status == BattleStatus.AwaitingAction)
        {
            Battle.ApplySwitchOut();
            SynchronizePlayer();
            Battle.SwitchPlayer(PlayerParty.Slots[slot]!);
            PlayerParty.SelectActive(slot);
            _participatingPlayerSlots.Add(slot);
        }
        var result = pursuit is { } interception
            ? Battle.FinishPursuitSwitch(interception, player: false, ref actionRandom)
            : Battle.ResolveOpponentResponse(opponentMove, ref actionRandom);
        random=actionRandom;
        LastTrainerDecision=intent.Decision;LastResolvedTurn=result;
        CompleteTurn(result);
        return result;
    }

    public void ForceSwitchPlayer(int slot)
    {
        if (Phase is not(TrainerBattlePhase.AwaitingForcedPlayerSwitch or TrainerBattlePhase.AwaitingSimultaneousReplacement)) throw new InvalidOperationException("A forced player replacement is not pending.");
        if (slot == PlayerParty.ActiveSlot || !PlayerParty.IsSelectable(slot)) throw new InvalidOperationException("The forced player switch target is not legal.");
        if(Phase==TrainerBattlePhase.AwaitingSimultaneousReplacement)
        {
            int trainerSlot=TrainerParty.UsableSlots(includeActive:false).First();
            Battle.ReplaceBothFainted(PlayerParty.Slots[slot]!,TrainerParty.Slots[trainerSlot]!);
            PlayerParty.SelectActive(slot);TrainerParty.SelectActive(trainerSlot);
            BeginTrainerMatchup();
            Phase = TrainerBattlePhase.Active;
            return;
        }
        Battle.SwitchPlayer(PlayerParty.Slots[slot]!, forced: true);
        PlayerParty.SelectActive(slot);
        _participatingPlayerSlots.Add(slot);
        Phase = TrainerBattlePhase.Active;
    }

    /// <summary>Resolves the active Pokémon's pending level-up decision before the trainer can continue.</summary>
    public MoveLearningStatus ResolveMoveLearning(int? replacementSlot = null)
    {
        if (Phase != TrainerBattlePhase.AwaitingMoveLearning || Battle.MoveLearning is null)
            throw new InvalidOperationException("No active move-learning decision is pending.");
        var status = Battle.ResolveMoveLearning(replacementSlot);
        SynchronizePlayer();
        ResumeAfterProgressionIfReady();
        return status;
    }

    /// <summary>Declines the active Pokémon's pending move and resumes only when all rewards are settled.</summary>
    public MoveLearningStatus CancelMoveLearning()
    {
        if (Phase != TrainerBattlePhase.AwaitingMoveLearning || Battle.MoveLearning is null)
            throw new InvalidOperationException("No active move-learning decision is pending.");
        var status = Battle.CancelMoveLearning();
        SynchronizePlayer();
        ResumeAfterProgressionIfReady();
        return status;
    }

    public (PartyStateSnapshot Player, PartyStateSnapshot Trainer) Snapshot()
    {
        SynchronizePlayer();
        SynchronizeTrainer();
        return (PlayerParty.Snapshot(), TrainerParty.Snapshot());
    }

    /// <summary>Resolves a pending inactive-recipient move decision without switching battle slots.</summary>
    public MoveLearningStatus ResolveInactiveMoveLearning(int slot, int? replacementSlot = null)
    {
        var learning = InactiveLearning(slot);
        return FinishInactiveDecision(slot, learning, learning.Resolve(replacementSlot));
    }

    /// <summary>Declines one inactive participant's pending move without losing prior PP.</summary>
    public MoveLearningStatus CancelInactiveMoveLearning(int slot)
    {
        var learning = InactiveLearning(slot);
        return FinishInactiveDecision(slot, learning, learning.CancelPendingMove());
    }

    private MoveLearningSession InactiveLearning(int slot) =>
        _pendingInactiveMoveLearning.TryGetValue(slot, out var learning) ? learning :
            throw new InvalidOperationException($"No inactive move-learning decision is pending for party slot {slot}.");

    private MoveLearningStatus FinishInactiveDecision(int slot, MoveLearningSession learning, MoveLearningStatus status)
    {
        if (status == MoveLearningStatus.Completed)
        {
            PlayerParty.UpdateSlot(slot, member => member with { Moves = PreserveMovePp(member.Moves, learning.Moves) });
            _pendingInactiveMoveLearning.Remove(slot);
            ResumeAfterProgressionIfReady();
        }
        return status;
    }

    private void SynchronizePlayer()
    {
        var slot = PlayerParty.ActiveSlot;
        if (slot < 0) return;
        PlayerParty.UpdateSlot(slot, member => member with
        {
            Pokemon = Battle.OwnedPlayer,
            CurrentHp = Battle.PlayerHp,
            HeldItem = Battle.PlayerHeldItem,
            Moves = MovePpPersistence.Update(member.Moves,Battle.PlayerPp,Battle.PlayerMoves),
            Status = Battle.PlayerPersistentStatus,
        });
    }

    private void SynchronizeTrainer()
    {
        var slot = TrainerParty.ActiveSlot;
        if (slot < 0) return;
        TrainerParty.UpdateSlot(slot, member => member with
        {
            Pokemon = Battle.OwnedOpponent,
            CurrentHp = Battle.OpponentHp,
            HeldItem = Battle.OpponentHeldItem,
            Moves = MovePpPersistence.Update(member.Moves,Battle.OpponentPp),
            Status = Battle.OpponentPersistentStatus,
        });
    }

    private bool AwardDefeatedTrainerExperience(int trainerSlot, PersistentPokemon defeated)
    {
        if (_rewardedTrainerSlots.Contains(trainerSlot)) return true;
        var planned=new Dictionary<int,PartyExperienceProgressionResult>();
        try
        {
            foreach(int slot in SourceProgressionRules.Recipients(PlayerParty,_participatingPlayerSlots))
                planned.Add(slot,SourceProgressionRules.Preview(PlayerParty.Slots[slot]!,defeated,PlayerLevelUpLearnset,
                    sharedOnly:!_participatingPlayerSlots.Contains(slot)));
        }
        catch(Exception ex)when(ex is NotSupportedException or KeyNotFoundException)
        {
            // Damage/PP of the committed turn stand; rewards are a separate atomic
            // boundary. No participant receives partial EXP/EV or a narrative win.
            ProgressionGap=ex.Message;Phase=TrainerBattlePhase.AwaitingProgression;return false;
        }
        uint total=0;
        foreach(var pair in planned)
        {
            int slot=pair.Key;var preview=pair.Value;var before=PlayerParty.Slots[slot]!;
            uint reward=preview.Member.Pokemon.Experience-before.Pokemon.Experience;
            if(slot==PlayerParty.ActiveSlot)
            {
                Battle.AwardEffort(SourceProgressionRules.YieldFor(defeated.Species,before),252);
                Battle.AwardExperience(reward,PlayerLevelUpLearnset??SourceProgressionRules.Learnset(before.Pokemon.Species));SynchronizePlayer();
            }
            else
            {
                PlayerParty.SetSlot(slot,preview.Member);
                if(preview.MoveLearning is{Status:not MoveLearningStatus.Completed and not MoveLearningStatus.Cancelled} learning)_pendingInactiveMoveLearning[slot]=learning;
            }
            _experienceAwards.Add(new(trainerSlot,slot,reward));total=checked(total+reward);
        }
        _rewardedTrainerSlots.Add(trainerSlot);_experienceAwardedByTrainerSlot[trainerSlot]=total;ProgressionGap=null;
        if (HasPendingMoveLearning) Phase = TrainerBattlePhase.AwaitingMoveLearning;
        return true;
    }

    // Each opposing slot starts a new participation window, even on a simultaneous replacement.
    private void BeginTrainerMatchup()
    {
        _sentOutTrainerSlots.Add(TrainerParty.ActiveSlot);
        _participatingPlayerSlots.Clear();
        _participatingPlayerSlots.Add(PlayerParty.ActiveSlot);
    }

    private void ResumeAfterProgressionIfReady()
    {
        if (HasPendingMoveLearning)
        {
            Phase = TrainerBattlePhase.AwaitingMoveLearning;
            return;
        }
        if(Battle.Status==BattleStatus.Draw)
        {
            Phase=TrainerParty.UsableSlots().Count>0?TrainerBattlePhase.AwaitingSimultaneousReplacement:TrainerBattlePhase.Won;
            return;
        }
        var reserve = TrainerParty.UsableSlots(includeActive: false).FirstOrDefault(-1);
        if (reserve >= 0)
        {
            Battle.SwitchOpponent(TrainerParty.Slots[reserve]!, forced: true);
            TrainerParty.SelectActive(reserve);
            BeginTrainerMatchup();
            Phase = TrainerBattlePhase.Active;
            return;
        }
        SynchronizePlayer();
        Phase = TrainerBattlePhase.Won;
    }

    private static IReadOnlyList<MoveState> PreserveMovePp(IEnumerable<MoveState> existing, IEnumerable<MoveId> moves)
    {
        var existingByMove = existing.ToDictionary(move => (MoveId)move.MoveId);
        return moves.Select(move => existingByMove.TryGetValue(move, out var state)
            ? state
            : new MoveState((int)move, MoveCatalog.Get(move).Pp, MoveCatalog.Get(move).Pp)).ToArray();
    }

    private void EnsureActive()
    {
        if (Phase != TrainerBattlePhase.Active) throw new InvalidOperationException("Trainer battle is not accepting a normal action.");
    }

    private static IReadOnlyList<MoveId> ToMoveIds(IEnumerable<MoveState> moves)
        => moves.Select(move => (MoveId)move.MoveId).ToArray();
}
