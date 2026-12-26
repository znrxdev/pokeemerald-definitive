using Emerald.Battle;
using Emerald.Core;
using Emerald.World;
namespace Emerald.Application;

public enum EncounterActionKind { Move,Switch,ForcedSwitch,Item,Run,Interrupt,LearnMove,DeclineMove,SendCapturedToPc,SwapCapturedIntoParty }
public enum EncounterOutcome { Active,AwaitingForcedSwitch,Won,Lost,Escaped,OpponentEscaped,Captured,Interrupted,AwaitingMoveLearning,AwaitingCapturePlacement }
public sealed record EncounterAction(string Owner,long Revision,EncounterActionKind Kind,MoveId Move=default,int Slot=-1,ItemId Item=default,int MoveSlot=-1)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool ActivateForm { get; init; }
}
public sealed record EncounterActionResult(bool Accepted,string Reason,long Revision,EncounterOutcome Outcome,TurnResult? Turn=null,ActiveCaptureResult? Capture=null,EscapeAttempt? Escape=null)
{
    [System.Text.Json.Serialization.JsonPropertyName("Presentation006")]
    public CapturePresentation? Presentation { get; init; }
}
public sealed record UnavailableEncounterMove(string MemberName, MoveId Move);
public sealed record CapturePresentation(ItemId Ball, ActiveCaptureResult Result, SpeciesId Species,
    uint Personality, bool PreviouslyCaught)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    [System.Text.Json.Serialization.JsonPropertyName("ThrowOrigin002")]
    public CaptureThrowOrigin? ThrowOrigin {get;init;}
}
public sealed record CaptureThrowOrigin(int X,int Y,int PreparationTicks);

/// <summary>Application transaction boundary for ordinary wild singles. The same BattleState resolves every move/response.
/// It borrows the session's Party/Inventory/Pokedex and borrows Application's one SFC32 stream; rendering never advances it.</summary>
public sealed partial class EncounterBattleSession
{
    private readonly ApplicationGameState _state;
    private readonly ushort? _regionMapSection;
    private ref Sfc32Random _random=>ref _state.Random;
    private readonly bool _sourcePokerusExit;
    public PostBattlePokerusResult? PokerusExit {get;private set;}
    private readonly PartyPokemon _opponent;
    public uint OpponentPersonality=>_opponent.Personality;
    public bool? OpponentShiny=>PokemonAppearanceRules.IsShiny(_opponent);
    private readonly CaptureContext _captureContext;
    private readonly HashSet<int> _participants=[];
    private readonly Dictionary<int,MoveLearningSession> _learning=[];
    private bool _rewardsSettled;
    private PartyPokemon? _pendingCaught;
    internal Action? CaptureCommitProbe { get; set; }
    [System.Text.Json.Serialization.JsonPropertyName("FatalFailure006")]
    public string? FatalFailure { get; private set; }
    public bool CapturePlacementPending=>_pendingCaught is not null;
    public StorageSlot? CapturedBoxSlot {get;private set;}
    public int? CapturedPartySlot {get;private set;}
    public PartyPokemon? CaughtPokemon => _pendingCaught ?? (CapturedPartySlot is {} slot ? Party.Slots[slot] :
        CapturedBoxSlot is {} box?Storage.Get(box):null);
    private bool _captureNamed;
    public bool RenameCaptured(string owner, long revision, string? nickname)
    {
        if (owner != Id || revision != Revision || _captureNamed || CaughtPokemon is not {} caught ||
            Session.Phase != PartyBattlePhase.Captured || _learning.Count != 0) return false;
        if (nickname is not null) NicknameRules.Validate(nickname);
        if (_pendingCaught is not null) _pendingCaught = caught with { Nickname = nickname };
        else Party.UpdateSlot(CapturedPartySlot!.Value, member => member with { Nickname = nickname });
        _captureNamed = true; Revision++; return true;
    }
    public string Id {get;}
    public long Revision {get;private set;}
    public int EscapeAttempts {get;private set;}
    public PartyState Party {get;}
    public InventoryState Inventory {get;}
    internal ItemId? RegisteredKeyItem => _state.RegisteredKeyItem;
    public PokedexState Pokedex {get;}
    public PokemonStorageState Storage {get;}
    public PartyBattleSession Session {get;}
    public BattleState Battle=>Session.Battle;
    [System.Text.Json.Serialization.JsonPropertyName("Terrain002")]
    public CampaignBattleTerrain Terrain {get;}
    public bool CaptureAllowed {get;}
    public bool RunAllowed {get;}
    public bool BagAllowed { get; }
    public bool PartySwitchAllowed { get; }
    private readonly bool _firstBattle;
    private readonly bool _fleeOnLowPlayerHp;
    public bool CanChooseBattleForm => Outcome == EncounterOutcome.Active && _state.AvailableBattleForm(Battle) is not null;
    public Sfc32State RandomState=>_random.Capture();
    [System.Text.Json.Serialization.JsonPropertyName("EvolutionEntry105")]
    public IReadOnlyList<EvolutionEntry> EvolutionEntry { get; }
    public bool RewardsPending=>FatalFailure is null&&((!_rewardsSettled&&Session.Phase is PartyBattlePhase.Won or PartyBattlePhase.Captured)||_learning.Count>0||CapturePlacementPending);
    public string? ProgressionGap {get;private set;}
    public IReadOnlyList<UnavailableEncounterMove> UnavailableLevelUpMoves { get; private set; } = [];
    public int? PendingLearnerSlot=>_learning.Count==0?null:_learning.Keys.Min();
    public MoveId? PendingLearnedMove=>PendingLearnerSlot is {} slot?_learning[slot].PendingMove:null;
    public EncounterOutcome Outcome=>FatalFailure is not null?EncounterOutcome.Interrupted:_learning.Count>0?EncounterOutcome.AwaitingMoveLearning:CapturePlacementPending?EncounterOutcome.AwaitingCapturePlacement:Session.Phase switch
    {
        PartyBattlePhase.Active=>EncounterOutcome.Active,PartyBattlePhase.AwaitingForcedSwitch=>EncounterOutcome.AwaitingForcedSwitch,
        PartyBattlePhase.Won=>EncounterOutcome.Won,PartyBattlePhase.Lost=>EncounterOutcome.Lost,
        PartyBattlePhase.Escaped=>EncounterOutcome.Escaped,PartyBattlePhase.OpponentFled=>EncounterOutcome.OpponentEscaped,
        PartyBattlePhase.Captured=>EncounterOutcome.Captured,_=>EncounterOutcome.Interrupted
    };
    public EncounterBattleSession(string id,ApplicationGameState state,PartyPokemon opponent,CaptureContext context,
        bool captureAllowed=false,bool runAllowed=true,CampaignBattleTerrain terrain=CampaignBattleTerrain.Grass,
        ushort? regionMapSection=null, bool allowBag = true, bool allowPartySwitch = true,
        bool firstBattle = false, bool fleeOnLowPlayerHp = false)
    {
        if(!Enum.IsDefined(terrain))throw new ArgumentOutOfRangeException(nameof(terrain));
        Terrain=terrain;
        _regionMapSection=regionMapSection;
        _state=state;var party=state.Party;var inventory=state.Inventory;
        var services=state.CampaignServices;
        var pokedex=services?.Acquisition?.Pokedex??new PokedexState();bool sourcePokerusExit=false;
        if(captureAllowed && (services?.Acquisition?.Pokedex is not { Obtained:true } ||
            state.PlayerIdentity is null || opponent.Origin005 is null ||
            opponent.OriginalTrainerId != state.PlayerIdentity.OriginalTrainerId))
            throw new NotSupportedException("Capture requires known persistent Pokédex history, campaign PC and source acquisition data; nothing consumed.");
        if(string.IsNullOrWhiteSpace(id))throw new ArgumentException("Encounter identity is required.",nameof(id));
        if(sourcePokerusExit)
        {
            PostBattlePokerus.ValidateParty(party);
            if(captureAllowed&&!opponent.Pokerus.HasValue)throw new NotSupportedException("A capturable opponent requires an explicit persistent Pokerus byte.");
        }
        context.Validate();opponent.Validate();
        if(opponent.IsFainted)throw new ArgumentException("Encounter target is fainted.",nameof(opponent));
        Id=id;Party=party;Inventory=inventory;Pokedex=pokedex;Storage=services?.Storage??new();_opponent=opponent;_captureContext=context;
        EvolutionEntry = BattleEvolutionBatch.Capture(party);
        BagAllowed = allowBag;
        PartySwitchAllowed = allowPartySwitch;
        _firstBattle = firstBattle;
        _fleeOnLowPlayerHp = fleeOnLowPlayerHp;
        CaptureAllowed=captureAllowed && allowBag;RunAllowed=runAllowed;_sourcePokerusExit=sourcePokerusExit;
        Session=new(party,opponent.Pokemon,opponent.Moves.Select(m=>(MoveId)m.MoveId),deferVictoryRewards:true,
            criticalOptions: new(FirstBattle: firstBattle));
        Battle.SwitchOpponent(opponent);Session.ResolveEntryEvents(ref _random);Pokedex.RegisterSeen(opponent.Pokemon.Species);_participants.Add(party.ActiveSlot);
    }

    public PostBattlePokerusResult? CompleteNormalReturn()
    {
        if(!_sourcePokerusExit||Outcome==EncounterOutcome.Interrupted)return null;
        if(PokerusExit is not null)return PokerusExit;
        if(RewardsPending||Outcome is EncounterOutcome.Active or EncounterOutcome.AwaitingForcedSwitch or EncounterOutcome.AwaitingMoveLearning or EncounterOutcome.AwaitingCapturePlacement)
            throw new InvalidOperationException("Settle the encounter and all capture/progression ownership before returning.");
        PokerusExit=PostBattlePokerus.CompleteNormalBattle(Party,ref _random);Revision++;return PokerusExit;
    }

    public EncounterActionResult Submit(EncounterAction action)
    {
        EncounterActionResult Reject(string why)=>new(false,why,Revision,Outcome);
        if(action.Owner!=Id||action.Revision!=Revision)return Reject("Stale encounter owner or revision");
        if (action.ActivateForm && action.Kind != EncounterActionKind.Move)
            return Reject("Mega Evolution must be selected with a move.");
        if(Outcome==EncounterOutcome.AwaitingCapturePlacement)
        {
            if(!_rewardsSettled)return Reject("Capture progression must be resolved before placement");
            if(action.Kind is not(EncounterActionKind.SendCapturedToPc or EncounterActionKind.SwapCapturedIntoParty))return Reject("Choose where the caught Pokémon goes");
            if(!Storage.TryFindFree(out var destination))return Reject("The PC storage is full");
            var caught=_pendingCaught!;
            if (_state.OwnsPokemon(caught.Personality)) return Reject("Caught identity already exists");
            if(action.Kind==EncounterActionKind.SwapCapturedIntoParty)
            {
                if(!PokemonStorageRules.SwapIntoParty||action.Slot<0||action.Slot>=PartyState.MaxPartySize||Party.Slots[action.Slot] is not{} selected)return Reject("Select a party member to send to the PC");
                if(!PokemonStorageRules.CanSwapOut(selected))return Reject("A Pokémon knowing an HM cannot be sent to the PC here");
                if(Storage.Contains(selected.Personality))return Reject("Party identity is already stored");
                Storage.Deposit(destination,selected);Party.SetSlot(action.Slot,caught);CapturedPartySlot=action.Slot;
            }
            else {Storage.Deposit(destination,caught);CapturedBoxSlot=destination;}
            _pendingCaught=null;Revision++;return new(true,"Caught Pokémon placed",Revision,Outcome);
        }
        if(Outcome==EncounterOutcome.AwaitingMoveLearning)
        {
            if(action.Kind is not(EncounterActionKind.LearnMove or EncounterActionKind.DeclineMove))return Reject("Move learning must be resolved first");
            int slot=PendingLearnerSlot!.Value;var learning=_learning[slot];
            if(action.Kind==EncounterActionKind.LearnMove)
            {
                if(learning.PendingMove is not {} move||!MoveCatalog.TryGet(move,out _))return Reject("Pending learned move has no executable data yet");
                if(action.Slot is <0 or >3)return Reject("Select a replacement move slot");
                if(learning.Moves.Count==4&&!learning.CanReplace(action.Slot))return Reject("HM moves can't be forgotten.");
            }
            MoveLearningStatus status;
            if(slot==Party.ActiveSlot)
            {
                status=action.Kind==EncounterActionKind.DeclineMove?Battle.CancelMoveLearning():Battle.ResolveMoveLearning(action.Slot);
                Session.Snapshot();
            }
            else
            {
                status=action.Kind==EncounterActionKind.DeclineMove?learning.CancelPendingMove():learning.Resolve(action.Slot);
                Party.UpdateSlot(slot,member=>member with{Moves=MovePpPersistence.Learn(member.Moves,learning.Moves)});
            }
            if(status is MoveLearningStatus.Completed or MoveLearningStatus.Cancelled)_learning.Remove(slot);
            Revision++;return new(true,"Move learning updated",Revision,Outcome);
        }
        if(Outcome==EncounterOutcome.AwaitingForcedSwitch)
        {
            if(action.Kind!=EncounterActionKind.ForcedSwitch||!Party.IsSelectable(action.Slot)||action.Slot==Party.ActiveSlot)return Reject("Forced replacement is required");
            Session.ForceSwitch(action.Slot);Session.ResolveEntryEvents(ref _random);_participants.Add(action.Slot);Revision++;return new(true,"Forced replacement",Revision,Outcome);
        }
        if(Outcome!=EncounterOutcome.Active)return Reject("Encounter is terminal");
        if (Battle.RequiredMove(true) is not null && action.Kind is not(EncounterActionKind.Move or EncounterActionKind.Interrupt))
            return Reject("The current move must finish.");
        TurnResult? turn=null;ActiveCaptureResult? capture=null;EscapeAttempt? escape=null;string reason;
        CapturePresentation? presentation = null;
        switch(action.Kind)
        {
            case EncounterActionKind.Move:
                if(action.Move==MoveId.Struggle?!Battle.RequiresStruggle(true):!Battle.CanSelectMove(action.Move,true))
                    return Reject("Move is restricted or out of PP");
                var form = action.ActivateForm ? _state.AvailableBattleForm(Battle) : null;
                if (action.ActivateForm && form is null) return Reject("Mega Evolution is unavailable.");
                if (_fleeOnLowPlayerHp && (uint)Battle.PlayerHp * 100 / Battle.Player.CalculateStats().Hp
                    <= CampaignBattleRules.FleeThreshold)
                {
                    Session.OpponentFlee();
                    reason = Battle.LastMessage;
                    break;
                }
                // The first encounter draws its opponent move even with just one legal choice.
                // Commit the draw only if both submitted moves pass battle validation.
                var turnRandom = _random;
                MoveId? selectedMove = _firstBattle ? ChooseOpponentMove(ref turnRandom) : null;
                try { turn=Session.ResolveTurn(action.Move, ref turnRandom, selectedMove, form, reportRejectedAction:true); }
                catch (BattleFormTurnRejected ex) { return Reject(ex.Message); }
                catch (BattleMoveRejectedException ex) { return Reject(ex.Message); }
                _random = turnRandom;
                reason="Turn resolved";break;
            case EncounterActionKind.Switch:
                if (!PartySwitchAllowed) return Reject("Switching is not allowed in this battle.");
                if(action.Slot==Party.ActiveSlot||!Party.IsSelectable(action.Slot))return Reject("Illegal switch target");
                try { Battle.ValidateVoluntarySwitch(); }
                catch (InvalidOperationException ex) { return Reject(ex.Message); }
                turn=Session.SwitchActive(action.Slot,ref _random);_participants.Add(action.Slot);reason="Switched";break;
            case EncounterActionKind.Item:
                if (!BagAllowed) return Reject("The Bag is unavailable in this battle.");
                if(CaptureMechanics.IsActiveBall(action.Item))
                {
                    if(Inventory.Count(action.Item)==0)return Reject("Item is not in the owned inventory");
                    if(!CaptureAllowed)return Reject(_state.CampaignServices?.Acquisition?.Pokedex is null
                        ? "This legacy save has no recorded Pokédex history; capture cannot use an invented caught count."
                        : "Capture prohibited by encounter");
                    if (Battle.OpponentAirborne) return Reject("Cannot throw a ball! There's no Pokémon in sight!");
                    if(Party.Count>=PartyState.MaxPartySize&&!Storage.TryFindFree(out _))return Reject("Party and PC storage are full");
                    if(Party.Slots.Any(member=>member?.Personality==_opponent.Personality))return Reject("Encounter identity already exists");
                    if(Storage.Contains(_opponent.Personality))return Reject("Encounter identity already exists in PC storage");
                    if (_state.DayCare.Contains(_opponent.Personality)) return Reject("Encounter identity already exists in the Day Care");
                    if(Battle.OpponentHeldItem!=_opponent.HeldItem || Battle.Opponent.Species!=_opponent.Pokemon.Species ||
                        Battle.OpponentPp.Keys.Any(move=>!_opponent.Moves.Any(original=>original.MoveId==(int)move)))
                        return Reject("Capture after a changed wild item, form or copied moves requires its source restoration contract; nothing consumed.");
                    var context=_captureContext with{CaughtCount=Pokedex.Caught.Count,SpeciesAlreadyCaught=Pokedex.Caught.Contains(Battle.Opponent.Species)};
                    var prepared=Battle.PrepareCaptureTurn(action.Item,context,_random);
                    capture=prepared.Capture;
                    if(!capture.Value.Eligible)return Reject(capture.Value.Reason);
                    var captured=_opponent with{CurrentHp=Battle.OpponentHp,HeldItem=Battle.OpponentHeldItem,Status=Battle.OpponentPersistentStatus,
                        Moves=Battle.OpponentPp.Select(pair=>new MoveState((int)pair.Key,pair.Value,_opponent.Moves.First(m=>m.MoveId==(int)pair.Key).MaxPp)).ToArray(),
                        Origin005=_opponent.Origin005! with { BallId=checked((byte)action.Item) }};
                    captured.Validate();
                    bool previouslyCaught = Pokedex.Caught.Contains(captured.Pokemon.Species);
                    var beforeCapture=_state.CaptureBattleRollback();
                    try
                    {
                        if(!Inventory.TryRemove(action.Item,1))return Reject("Item became unavailable before confirmation");
                        CaptureCommitProbe?.Invoke();
                        turn=Session.CommitCaptureTurn(prepared,ref _random);
                        RecordCaptureAttemptTv(action.Item);
                        if(capture.Value.Success)
                        {
                            if(Party.Count<PartyState.MaxPartySize)CapturedPartySlot=Party.Add(captured);
                            else _pendingCaught=captured;
                            Pokedex.RegisterCaught(captured.Pokemon.Species);
                        }
                        presentation = new(action.Item, capture.Value, captured.Pokemon.Species,
                            captured.Personality, previouslyCaught);
                    }
                    catch(Exception ex) when(ex is NotSupportedException or InvalidOperationException or InvalidDataException or ArgumentException or KeyNotFoundException)
                    {
                        // The Battle object is no longer reusable after a failed commit.
                        // Restore shared owners in place, retire this encounter and expose
                        // the technical failure instead of keeping a partially mutated turn.
                        _state.RestoreBattleRollback(beforeCapture);_pendingCaught=null;CapturedPartySlot=null;
                        FatalFailure=ex.Message;Revision++;
                        return new(false,"Capture could not complete; item, party, PC, Pokédex and RNG were restored.",Revision,Outcome);
                    }
                    reason=capture.Value.Reason;
                }
                else
                {
                    var committed=BattleItemEffects.CommitPlayerItem(action.Item,action.Slot,action.MoveSlot,Party,Inventory,
                        Battle,()=>Battle.PrepareOpponentMove(),_regionMapSection);
                    if(!committed.Applied)return Reject(committed.Reason);
                    turn=Session.ResolveOpponentResponse(committed.OpponentMove!.Value,ref _random) with {PlayerItem=committed.Presentation};
                    reason=committed.Reason;
                }
                break;
            case EncounterActionKind.Run:
                if(!RunAllowed)return Reject("Escape prohibited by encounter");
                var pendingRandom = _random;
                escape = EscapeMechanics.Attempt(Battle, EscapeAttempts, true, ref pendingRandom);
                if (!escape.Value.ConsumedTurn)
                    return new(false, escape.Value.Reason, Revision, Outcome, Escape: escape);
                var opponentMove = Battle.PrepareOpponentMove();
                _random = pendingRandom;
                EscapeAttempts = escape.Value.Attempts;
                if(escape.Value.Success)Session.Escape();else turn=Session.ResolveOpponentResponse(opponentMove,ref _random);
                reason=escape.Value.Reason;break;
            case EncounterActionKind.Interrupt:
                Session.Interrupt();reason="Interrupted without rewards";break;
            default:return Reject("Action is not legal in this phase");
        }
        Session.Snapshot();SettleRewards();Revision++;return new(true,reason,Revision,Outcome,turn,capture,escape)
        { Presentation = presentation };
    }

    private MoveId ChooseOpponentMove(ref Sfc32Random random)
    {
        if (Battle.RequiredMove(false) is { } required) return required;
        var legal = Battle.OpponentPp.Keys.Where(move => Battle.CanSelectMove(move, false)).ToArray();
        if (legal.Length == 0) return MoveId.Struggle;
        return legal[(int)(((uint)legal.Length * random.Next16()) >> 16)];
    }

    private void SettleRewards()
    {
        if(_rewardsSettled||Session.Phase is not(PartyBattlePhase.Won or PartyBattlePhase.Captured))return;
        var planned = new List<(int Slot, PartyExperienceProgressionResult Result, LevelUpMove[] Learnset)>();
        var unavailable = new List<UnavailableEncounterMove>();
        try
        {
            foreach(int slot in SourceProgressionRules.Recipients(Party,_participants))
            {
                var member = Party.Slots[slot]!;
                var moves = SourceProgressionRules.Learnset(member.Pokemon.Species)
                    .ToLookup(move => BattleState.HasPrimaryHandler(move.Move));
                var executable = moves[true].ToArray();
                var preview = SourceProgressionRules.Preview(member, Battle.Opponent, executable,
                    sharedOnly: !_participants.Contains(slot));
                planned.Add((slot, preview, executable));
                string name = member.Nickname ?? SpeciesCatalog.Get(member.Pokemon.Species).Name;
                foreach (var move in moves[false].Where(move => move.Level > preview.OldLevel && move.Level <= preview.NewLevel
                    && !member.Moves.Any(known => known.MoveId == (int)move.Move)).DistinctBy(move => move.Move))
                    unavailable.Add(new(name, move.Move));
            }
        }
        catch(Exception exception) when(exception is NotSupportedException or KeyNotFoundException)
        {
            // Missing reward data invalidates the entire preview. The result is
            // still playable and the player sees why no reward was applied.
            ProgressionGap = exception.Message;
            _rewardsSettled = true;
            return;
        }
        foreach (var (slot, preview, learnset) in planned)
        {
            if(slot==Party.ActiveSlot)
            {
                Battle.AwardEffort(SourceProgressionRules.YieldFor(Battle.Opponent.Species,Party.Slots[slot]!),252);
                var owned = Party.Slots[slot]!.Pokemon;
                Battle.AwardExperience(preview.Member.Pokemon.Experience-owned.Experience,learnset);
                Session.Snapshot();
                if(Battle.MoveLearning is {Status:MoveLearningStatus.Pending or MoveLearningStatus.NeedsReplacement} active)_learning.Add(slot,active);
            }
            else
            {
                Party.UpdateSlot(slot,_=>preview.Member);
                if(preview.MoveLearning is {Status:MoveLearningStatus.Pending or MoveLearningStatus.NeedsReplacement} learning)_learning.Add(slot,learning);
            }
        }
        UnavailableLevelUpMoves = unavailable.AsReadOnly();
        _rewardsSettled=true;ProgressionGap=null;
    }
}
