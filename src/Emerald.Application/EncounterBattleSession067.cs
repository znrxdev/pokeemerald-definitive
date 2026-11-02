using Emerald.Battle;
using Emerald.Core;
using Emerald.World;
namespace Emerald.Application;

public enum EncounterActionKind { Move,Switch,ForcedSwitch,Item,Run,Interrupt,LearnMove,DeclineMove,SendCapturedToPc,SwapCapturedIntoParty }
public enum EncounterOutcome { Active,AwaitingForcedSwitch,Won,Lost,Escaped,OpponentEscaped,Captured,Interrupted,AwaitingMoveLearning,AwaitingCapturePlacement }
public sealed record EncounterAction(string Owner,long Revision,EncounterActionKind Kind,MoveId Move=default,int Slot=-1,ItemId Item=default,int MoveSlot=-1);
public sealed record EncounterActionResult(bool Accepted,string Reason,long Revision,EncounterOutcome Outcome,TurnResult? Turn=null,ActiveCaptureResult? Capture=null,EscapeAttempt? Escape=null);

/// <summary>Application transaction boundary for ordinary wild singles. The same BattleState resolves every move/response.
/// It borrows the session's Party/Inventory/Pokedex and borrows Application's one SFC32 stream; rendering never advances it.</summary>
public sealed class EncounterBattleSession067
{
    private readonly ApplicationGameState _state;
    private ref Sfc32Random _random=>ref _state.Random;
    private readonly bool _sourcePokerusExit123;
    public PokerusExitResult122? PokerusExit {get;private set;}
    private readonly PartyPokemon _opponent;
    public uint OpponentPersonality=>_opponent.Personality;
    private readonly CaptureContext _captureContext;
    private readonly HashSet<int> _participants=[];
    private readonly Dictionary<int,MoveLearningSession> _learning=[];
    private bool _rewardsSettled;
    private PartyPokemon? _pendingCaught;
    public bool CapturePlacementPending=>_pendingCaught is not null;
    public StorageSlot067? CapturedBoxSlot {get;private set;}
    public int? CapturedPartySlot {get;private set;}
    public string Id {get;}
    public long Revision {get;private set;}
    public int EscapeAttempts {get;private set;}
    public PartyState Party {get;}
    public InventoryState Inventory {get;}
    public PokedexState Pokedex {get;}
    public PokemonStorageState067 Storage {get;}
    public PartyBattleSession Session {get;}
    public BattleState Battle=>Session.Battle;
    public bool CaptureAllowed {get;}
    public bool RunAllowed {get;}
    public Sfc32State RandomState=>_random.Capture();
    public bool RewardsPending=>(!_rewardsSettled&&Session.Phase is PartyBattlePhase.Won or PartyBattlePhase.Captured)||_learning.Count>0||CapturePlacementPending;
    public string? ProgressionGap {get;private set;}
    public int? PendingLearnerSlot=>_learning.Count==0?null:_learning.Keys.Min();
    public MoveId? PendingLearnedMove=>PendingLearnerSlot is {} slot?_learning[slot].PendingMove:null;
    public EncounterOutcome Outcome=>_learning.Count>0?EncounterOutcome.AwaitingMoveLearning:CapturePlacementPending?EncounterOutcome.AwaitingCapturePlacement:Session.Phase switch
    {
        PartyBattlePhase.Active=>EncounterOutcome.Active,PartyBattlePhase.AwaitingForcedSwitch=>EncounterOutcome.AwaitingForcedSwitch,
        PartyBattlePhase.Won=>EncounterOutcome.Won,PartyBattlePhase.Lost=>EncounterOutcome.Lost,
        PartyBattlePhase.Escaped=>EncounterOutcome.Escaped,PartyBattlePhase.OpponentFled=>EncounterOutcome.OpponentEscaped,
        PartyBattlePhase.Captured=>EncounterOutcome.Captured,_=>EncounterOutcome.Interrupted
    };
    public EncounterBattleSession067(string id,ApplicationGameState state,PartyPokemon opponent,CaptureContext context,bool captureAllowed=false,bool runAllowed=true)
    {
        _state=state;var party=state.Party;var inventory=state.Inventory;var pokedex=new PokedexState();bool sourcePokerusExit123=false;
        if(captureAllowed)throw new NotSupportedException("Campaign capture awaits legal balls and persistent Pokedex/PC integration; no object or RNG is consumed.");
        if(string.IsNullOrWhiteSpace(id))throw new ArgumentException("Encounter identity is required.",nameof(id));
        if(sourcePokerusExit123)
        {
            PokerusExit122.ValidateParty(party);
            if(captureAllowed&&!opponent.Pokerus.HasValue)throw new NotSupportedException("A capturable opponent requires an explicit persistent Pokerus byte.");
        }
        context.Validate();opponent.Validate();
        if(opponent.IsFainted)throw new ArgumentException("Encounter target is fainted.",nameof(opponent));
        Id=id;Party=party;Inventory=inventory;Pokedex=pokedex;Storage=new();_opponent=opponent;_captureContext=context;
        CaptureAllowed=captureAllowed;RunAllowed=runAllowed;_sourcePokerusExit123=sourcePokerusExit123;
        Session=new(party,opponent.Pokemon,opponent.Moves.Select(m=>(MoveId)m.MoveId),deferVictoryRewards:true);
        Battle.SwitchOpponent(opponent);Session.ResolveEntryEvents067(ref _random);Pokedex.RegisterSeen(opponent.Pokemon.Species);_participants.Add(party.ActiveSlot);
    }

    public PokerusExitResult122? CompleteNormalReturn123()
    {
        if(!_sourcePokerusExit123||Outcome==EncounterOutcome.Interrupted)return null;
        if(PokerusExit is not null)return PokerusExit;
        if(RewardsPending||Outcome is EncounterOutcome.Active or EncounterOutcome.AwaitingForcedSwitch or EncounterOutcome.AwaitingMoveLearning or EncounterOutcome.AwaitingCapturePlacement)
            throw new InvalidOperationException("Settle the encounter and all capture/progression ownership before returning.");
        PokerusExit=PokerusExit122.CompleteNormalBattle(Party,ref _random);Revision++;return PokerusExit;
    }

    public EncounterActionResult Submit(EncounterAction action)
    {
        EncounterActionResult Reject(string why)=>new(false,why,Revision,Outcome);
        if(action.Owner!=Id||action.Revision!=Revision)return Reject("Stale encounter owner or revision");
        if(Outcome==EncounterOutcome.AwaitingCapturePlacement)
        {
            if(!_rewardsSettled)return Reject("Capture progression must be resolved before placement");
            if(action.Kind is not(EncounterActionKind.SendCapturedToPc or EncounterActionKind.SwapCapturedIntoParty))return Reject("Choose where the caught Pokémon goes");
            if(!Storage.TryFindFree(out var destination))return Reject("The PC storage is full");
            var caught=_pendingCaught!;
            if(Storage.Contains(caught.Personality)||Party.Slots.Any(m=>m?.Personality==caught.Personality))return Reject("Caught identity already exists");
            if(action.Kind==EncounterActionKind.SwapCapturedIntoParty)
            {
                if(!SourceStorageRules067.SwapIntoParty||action.Slot<0||action.Slot>=PartyState.MaxPartySize||Party.Slots[action.Slot] is not{} selected)return Reject("Select a party member to send to the PC");
                if(!SourceStorageRules067.CanSwapOut(selected))return Reject("A Pokémon knowing an HM cannot be sent to the PC here");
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
            Session.ForceSwitch(action.Slot);Session.ResolveEntryEvents067(ref _random);_participants.Add(action.Slot);Revision++;return new(true,"Forced replacement",Revision,Outcome);
        }
        if(Outcome!=EncounterOutcome.Active)return Reject("Encounter is terminal");
        TurnResult? turn=null;ActiveCaptureResult? capture=null;EscapeAttempt? escape=null;string reason;
        switch(action.Kind)
        {
            case EncounterActionKind.Move:
                if(action.Move==MoveId.Struggle?!Battle.RequiresStruggle(true):!Battle.CanSelectMove(action.Move,true))
                    return Reject("Move is restricted or out of PP");
                // Battle validates both selected moves before RNG or battle mutation.
                turn=Session.ResolveTurn(action.Move,ref _random);reason="Turn resolved";break;
            case EncounterActionKind.Switch:
                if(action.Slot==Party.ActiveSlot||!Party.IsSelectable(action.Slot))return Reject("Illegal switch target");
                turn=Session.SwitchActive(action.Slot,ref _random);_participants.Add(action.Slot);reason="Switched";break;
            case EncounterActionKind.Item:
                if(action.Item is ItemId.PokeBall or ItemId.GreatBall or ItemId.UltraBall or ItemId.MasterBall)
                {
                    if(Inventory.Count(action.Item)==0)return Reject("Item is not in the owned inventory");
                    if(!CaptureAllowed)return Reject("Capture prohibited by encounter");
                    if(Party.Count>=PartyState.MaxPartySize&&!Storage.TryFindFree(out _))return Reject("Party and PC storage are full");
                    if(Party.Slots.Any(member=>member?.Personality==_opponent.Personality))return Reject("Encounter identity already exists");
                    if(Storage.Contains(_opponent.Personality))return Reject("Encounter identity already exists in PC storage");
                    var context=_captureContext with{CaughtCount=Pokedex.Caught.Count,SpeciesAlreadyCaught=Pokedex.Caught.Contains(Battle.Opponent.Species)};
                    var prepared=Battle.PrepareCaptureTurn(action.Item,context,_random);
                    capture=prepared.Capture;
                    if(!capture.Value.Eligible)return Reject(capture.Value.Reason);
                    var captured=_opponent with{Pokemon=Battle.Opponent,CurrentHp=Battle.OpponentHp,HeldItem=Battle.OpponentHeldItem,Status=Battle.OpponentPersistentStatus,
                        Moves=Battle.OpponentPp.Select(pair=>new MoveState((int)pair.Key,pair.Value,_opponent.Moves.First(m=>m.MoveId==(int)pair.Key).MaxPp)).ToArray()};
                    captured.Validate();
                    if(!Inventory.TryRemove(action.Item,1))return Reject("Item became unavailable before confirmation");
                    turn=Session.CommitCaptureTurn(prepared,ref _random);
                    if(capture.Value.Success)
                    {
                        if(Party.Count<PartyState.MaxPartySize)CapturedPartySlot=Party.Add(captured);
                        else _pendingCaught=captured;
                        Pokedex.RegisterCaught(captured.Pokemon.Species);
                    }
                    reason=capture.Value.Reason;
                }
                else
                {
                    var committed=BattleItemEffects.CommitPlayerItem(action.Item,action.Slot,action.MoveSlot,Party,Inventory,Battle,()=>Battle.PrepareOpponentMove());
                    if(!committed.Applied)return Reject(committed.Reason);
                    turn=Session.ResolveOpponentResponse(committed.OpponentMove!.Value,ref _random);reason=committed.Reason;
                }
                break;
            case EncounterActionKind.Run:
                if(!RunAllowed)return Reject("Escape prohibited by encounter");
                var opponentMove=Battle.PrepareOpponentMove();
                escape=EscapeMechanics.Attempt(Battle,EscapeAttempts,true,ref _random);EscapeAttempts=escape.Value.Attempts;
                if(escape.Value.Success)Session.Escape();else turn=Session.ResolveOpponentResponse(opponentMove,ref _random);
                reason=escape.Value.Reason;break;
            case EncounterActionKind.Interrupt:
                Session.Interrupt();reason="Interrupted without rewards";break;
            default:return Reject("Action is not legal in this phase");
        }
        Session.Snapshot();SettleRewards();Revision++;return new(true,reason,Revision,Outcome,turn,capture,escape);
    }

    private void SettleRewards()
    {
        if(_rewardsSettled||Session.Phase is not(PartyBattlePhase.Won or PartyBattlePhase.Captured))return;
        var planned=new Dictionary<int,PartyExperienceProgressionResult>();
        try
        {
            foreach(int slot in _participants.Order())
                if(Party.Slots[slot] is {IsFainted:false} member)planned.Add(slot,SourceProgressionRules067.Preview(member,Battle.Opponent));
        }
        catch(Exception exception) when(exception is NotSupportedException or KeyNotFoundException)
        {
            // Translate an unavailable source move into a recoverable progression gate.
            // No EV/EXP mutation has occurred; keep the exact gap visible to UI and reports.
            ProgressionGap=exception.Message;return;
        }
        foreach(var pair in planned)
        {
            int slot=pair.Key;var preview=pair.Value;
            if(slot==Party.ActiveSlot)
            {
                Battle.AwardEffort(SourceProgressionRules067.YieldFor(Battle.Opponent.Species,Party.Slots[slot]!),252);
                Battle.AwardExperience(SourceProgressionRules067.Experience(Battle.Opponent,Battle.Player),SourceProgressionRules067.Learnset(Battle.Player.Species));
                Session.Snapshot();
                if(Battle.MoveLearning is {Status:MoveLearningStatus.Pending or MoveLearningStatus.NeedsReplacement} active)_learning.Add(slot,active);
            }
            else
            {
                Party.UpdateSlot(slot,_=>preview.Member);
                if(preview.MoveLearning is {Status:MoveLearningStatus.Pending or MoveLearningStatus.NeedsReplacement} learning)_learning.Add(slot,learning);
            }
        }
        _rewardsSettled=true;ProgressionGap=null;
    }
}
