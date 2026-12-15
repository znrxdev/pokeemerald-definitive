using System.Security.Cryptography;
using System.Text.Json;
using Emerald.Battle;
using Emerald.Core;
using Emerald.World;

namespace Emerald.Application;

public enum WallyTutorialPhase { Idle,Saved,Borrowed,Opening,Actions,Moves,TurnPlayback,Recall,ChooseBag,OpenBag,Bag,Capture,Returning,Completed,Aborted,Experience }
public sealed record WallyTutorialPresentation(long Revision,string Kind,CampaignBattleSnapshot? Before,
    CampaignBattleSnapshot? After,TurnResult? Turn=null,CapturePresentation? Capture=null);
public sealed record WallyTutorialTrace(string Kind,Sfc32State Before,Sfc32State After,MoveId? OpponentMove=null);

/// <summary>Source catch-tutorial controller over the shared Battle engine.
/// The NPC owns a temporary party/bag; the player's owners are never exchanged.
/// Only Application's existing STREAM1 advances. Every playback boundary must
/// be acknowledged before the source controller may commit its next action.</summary>
public sealed class WallyTutorialSession(ApplicationGameState state,SourceSoundService? sounds=null)
{
    private ref Sfc32Random Random=>ref state.Random;
    private string? _owner,_resourceFingerprint;
    private long _revision,_lastTick=-1;
    private int _timer,_turns;
    private uint _experience;
    private PartyPokemon? _zigzagoon,_ralts;
    private PartyState? _party;
    private PartyBattleSession? _session;
    private InventoryState? _inventory;
    private BattleBagMenu? _bag;
    private readonly List<WallyTutorialTrace> _trace=[];
    public string? Owner=>_owner;
    public WallyTutorialPhase Phase {get;private set;}
    public bool IsActive=>Phase is not(WallyTutorialPhase.Idle or WallyTutorialPhase.Aborted);
    public WallyTutorialPresentation? PendingPresentation {get;private set;}
    public PartyState? TemporaryParty=>_party;
    public InventoryState? TemporaryInventory=>_inventory;
    public PartyPokemon? Ralts=>_ralts;
    public BattleState? Battle=>_session?.Battle;
    public PartyBattlePhase? Result=>_session?.Phase;
    public IReadOnlyList<WallyTutorialTrace> Trace=>_trace.AsReadOnly();
    public int TurnsResolved=>_turns;
    public string? ResourceFingerprint=>_resourceFingerprint;

    private string Fingerprint()=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new{
        Party=state.Party.Snapshot(),Bag=state.Inventory.CaptureCheckpoint(),state.Wallet.Money,state.PlayerIdentity,
        Storage=state.CampaignServices?.Storage.Snapshot(),Acquisition=state.CampaignServices?.Acquisition?.Capture()})));
    private void ValidateResources()
    {
        if(_resourceFingerprint is null||Fingerprint()!=_resourceFingerprint)
            throw new InvalidOperationException("Player resources changed while the source tutorial owned the scene.");
    }
    private void Require(string execution,WallyTutorialPhase expected)
    {
        if(_owner!=execution||Phase!=expected)throw new InvalidOperationException("Stale or out-of-order Wally tutorial operation.");
        ValidateResources();
    }
    public void SavePlayerParty(string execution)
    {
        if(string.IsNullOrWhiteSpace(execution)||IsActive||state.PlayerIdentity is null||state.IsPlayerIdentityInitializationPending||state.Party.Count==0)
            throw new InvalidOperationException("The source tutorial requires an existing player identity and party, with no other loan.");
        _owner=execution;_resourceFingerprint=Fingerprint();Phase=WallyTutorialPhase.Saved;
        _trace.Clear();_turns=0;_lastTick=-1;_experience=0;
    }
    public void LoadWallyZigzagoon(string execution)
    {
        Require(execution,WallyTutorialPhase.Saved);
        var pending=Random;var before=pending.Capture();
        var generated=SourceProgressionRules067.CreateOrdinaryWild(SpeciesId.Zigzagoon,7,ref pending);
        var species=SpeciesCatalog.Get(SpeciesId.Zigzagoon);
        if(species.Abilities[1]!=82)throw new NotSupportedException("Unreviewed source Wally second ability.");
        var move=new MoveState((int)MoveId.Tackle,MoveCatalog.Get(MoveId.Tackle).Pp,MoveCatalog.Get(MoveId.Tackle).Pp);
        _zigzagoon=generated with{Pokemon=generated.Pokemon with{AbilityId=82},AbilitySlot105=1,
            Moves=[move],OriginalTrainerId=state.PlayerIdentity!.OriginalTrainerId};
        _party=new();_party.Add(_zigzagoon);_party.SelectActive(0);
        Random=pending;Phase=WallyTutorialPhase.Borrowed;
        _trace.Add(new("CreateRandomMon:Zigzagoon7",before,state.RandomState));
    }
    public bool StartBattle(string execution)
    {
        if(_owner==execution&&Phase==WallyTutorialPhase.Completed){ValidateResources();return true;}
        if(_owner==execution&&Phase is not(WallyTutorialPhase.Borrowed or WallyTutorialPhase.Saved or WallyTutorialPhase.Idle or WallyTutorialPhase.Aborted))return false;
        Require(execution,WallyTutorialPhase.Borrowed);
        var pending=Random;var before=pending.Capture();
        var opponent=SourceProgressionRules067.CreateMaleRandom002(SpeciesId.Ralts,5,ref pending)
            with{OriginalTrainerId=state.PlayerIdentity!.OriginalTrainerId};
        var battle=new PartyBattleSession(_party!,opponent.Pokemon,opponent.Moves.Select(m=>(MoveId)m.MoveId),
            deferVictoryRewards:true,criticalOptions:new(CatchTutorial:true));
        battle.Battle.SwitchOpponent(opponent);
        var created=pending.Capture();
        battle.ResolveEntryEvents067(ref pending);
        var entered=pending.Capture();
        battle.Battle.PrepareInitialActionOrder002(ref pending);
        _ralts=opponent;_session=battle;Random=pending;
        _trace.Add(new("CreateMaleMon:Ralts5",before,created));
        _trace.Add(new("Entry",created,entered));
        _trace.Add(new("InitialActionOrder",entered,state.RandomState));
        Phase=WallyTutorialPhase.Opening;_revision++;
        PendingPresentation=new(_revision,"Opening",null,Snapshot);
        return false;
    }
    public CampaignBattleSnapshot? Snapshot
    {
        get
        {
            if(_session is null || Phase is WallyTutorialPhase.Returning or WallyTutorialPhase.Completed or WallyTutorialPhase.Idle or WallyTutorialPhase.Aborted)return null;
            var b=_session.Battle;
            string phase=Phase==WallyTutorialPhase.Moves?"Moves":
                Phase is WallyTutorialPhase.TurnPlayback or WallyTutorialPhase.Recall or WallyTutorialPhase.Capture or WallyTutorialPhase.Experience?"Message":"Actions";
            string message=Phase switch{
                WallyTutorialPhase.Recall=>SourceWallyPresentation.Text("Throw"),
                WallyTutorialPhase.Capture=>SourceWallyPresentation.Text("Caught"),
                WallyTutorialPhase.Experience=>$"ZIGZAGOON gained {_experience} EXP. Points!",
                _=>"What will WALLY do?"};
            var moves=b.PlayerMoves.Select(m=>new CampaignMoveView(m,MoveCatalog.Get(m).Name,b.PlayerPp[m],MoveCatalog.Get(m).Pp){Type=MoveCatalog.Get(m).Type}).ToArray();
            return new(_owner!,_revision,phase,0,true,Phase==WallyTutorialPhase.OpenBag||Phase==WallyTutorialPhase.Bag?1:0,0,message,
                b.Player.Species,b.Opponent.Species,b.Player.Level,b.Opponent.Level,b.PlayerHp,b.Player.CalculateStats().Hp,b.OpponentHp,b.Opponent.CalculateStats().Hp,
                moves,Phase==WallyTutorialPhase.Capture?"Captured":_session.Phase==PartyBattlePhase.Won?"Won":null,state.RandomState)
            { PlayerIdentity=_zigzagoon!.Personality,OpponentIdentity=_ralts!.Personality,
                // These freshly generated temporary NPC mons have a known zero
                // shinyModifier, although no player acquisition origin is attached.
                PlayerShiny=PokemonAppearanceRules.IsShiny(_zigzagoon.Personality,_zigzagoon.OriginalTrainerId!.Value,false),
                OpponentShiny=PokemonAppearanceRules.IsShiny(_ralts.Personality,_ralts.OriginalTrainerId!.Value,false),
                PlayerTrainerSymbol="TRAINER_PIC_WALLY",CatchTutorial=true,
                PlayerTrainerStanding=Phase is WallyTutorialPhase.Recall or WallyTutorialPhase.ChooseBag or WallyTutorialPhase.OpenBag or WallyTutorialPhase.Bag or WallyTutorialPhase.Capture,
                PlayerName="ZIGZAGOON",OpponentName="RALTS",PlayerStatus=b.PlayerPersistentStatus.Condition,OpponentStatus=b.OpponentPersistentStatus.Condition,
                PlayerGender=BattleCardData.Gender(_zigzagoon.Personality,SpeciesCatalog.Get(SpeciesId.Zigzagoon).GenderRatio),
                OpponentGender=BattleDisplayGender.Male,
                BattleBag=Phase==WallyTutorialPhase.Bag?_bag!.View(_inventory!) with{Avatar=PlayerAvatar.Brendan}:null };
        }
    }
    public void Tick(long tick)
    {
        if(tick<=_lastTick)return;_lastTick=tick;
        if(_owner is null||PendingPresentation is not null)return;
        if(Phase is not(WallyTutorialPhase.Actions or WallyTutorialPhase.Moves or WallyTutorialPhase.ChooseBag or WallyTutorialPhase.OpenBag or WallyTutorialPhase.Bag))return;
        ValidateResources();
        if(Phase==WallyTutorialPhase.Bag){AdvanceBag();return;}
        if(--_timer!=0)return;
        if(Phase==WallyTutorialPhase.Actions)
        {
            if(_turns==2)
            {
                var before=Snapshot;Phase=WallyTutorialPhase.Recall;_revision++;
                PendingPresentation=new(_revision,"Recall",before,Snapshot);return;
            }
            SelectSound();Phase=WallyTutorialPhase.Moves;_timer=80;_revision++;return;
        }
        if(Phase==WallyTutorialPhase.Moves){SelectSound();ResolveTurn();return;}
        if(Phase==WallyTutorialPhase.ChooseBag){SelectSound();Phase=WallyTutorialPhase.OpenBag;_timer=64;_revision++;return;}
        SelectSound();_inventory=InventoryState.CreateSourcePockets();
        if(!_inventory.TryAdd(ItemId.Potion,1)||!_inventory.TryAdd(ItemId.PokeBall,1))throw new InvalidOperationException("Source tutorial bag could not be prepared.");
        _bag=new();Phase=WallyTutorialPhase.Bag;_timer=0;_revision++;
    }
    private void SelectSound()=>sounds?.Play(_owner!,"SE_SELECT");
    private void ResolveTurn()
    {
        var before=Snapshot!;var randomBefore=state.RandomState;var pending=Random;
        int slot;do{slot=pending.Next16()&3;}while(slot>=_ralts!.Moves.Count);
        var selected=(MoveId)_ralts.Moves[slot].MoveId;
        var turn=_session!.ResolveTurn(MoveId.Tackle,ref pending,selected);
        if(_session.Phase is not(PartyBattlePhase.Active or PartyBattlePhase.Won))
            throw new NotSupportedException("The source tutorial ended before its scripted throw; no player resources were modified.");
        Random=pending;_turns++;Phase=WallyTutorialPhase.TurnPlayback;_revision++;
        _trace.Add(new("Tackle"+_turns,randomBefore,state.RandomState,selected));
        PendingPresentation=new(_revision,"Turn",before,Snapshot,turn);
    }
    private void AdvanceBag()
    {
        _timer++;
        if(_timer==102){SelectSound();_bag!.Handle(_inventory!,CampaignBattleCommand.Right);_revision++;}
        if(_timer==204){SelectSound();_bag!.Handle(_inventory!,CampaignBattleCommand.Confirm);_revision++;}
        if(_timer!=306)return;
        var selected=_bag!.Handle(_inventory!,CampaignBattleCommand.Confirm);
        if(selected.Used!=ItemId.PokeBall || !_inventory!.TryRemove(ItemId.PokeBall,1))throw new InvalidOperationException("Source tutorial ball selection is inconsistent.");
        var before=Snapshot;var random=state.RandomState;
        // Cmd_handleballthrow's CATCH_TUTORIAL branch bypasses ordinary odds,
        // gives exactly BALL_3_SHAKES_SUCCESS, and never gives the mon to player.
        var result=new ActiveCaptureResult(true,true,4,0,0,false,false,random,random,"Source BATTLE_TYPE_CATCH_TUTORIAL: BALL_3_SHAKES_SUCCESS");
        var capture=new CapturePresentation(ItemId.PokeBall,result,SpeciesId.Ralts,_ralts!.Personality,false)
            {ThrowOrigin=new(64,91,SourceWallyPresentation.ThrowReleaseTick)};
        _session!.Capture();Phase=WallyTutorialPhase.Capture;_revision++;
        _trace.Add(new("TutorialCapture",random,state.RandomState));
        PendingPresentation=new(_revision,"Capture",before,Snapshot,Capture:capture);
    }
    public bool AcknowledgePresentation(string execution,long revision)
    {
        if(_owner!=execution||PendingPresentation is not{} pending||pending.Revision!=revision)return false;
        ValidateResources();PendingPresentation=null;
        if(Phase==WallyTutorialPhase.TurnPlayback && _session?.Phase==PartyBattlePhase.Won)
        {
            var recipient=_party!.Active!;
            _experience=SourceProgressionRules067.Experience(_ralts!.Pokemon,recipient.Pokemon);
            _session.Battle.AwardEffort(SourceProgressionRules067.YieldFor(_ralts.Pokemon.Species,recipient),252);
            _party.UpdateSlot(_party.ActiveSlot,member=>member with{Pokemon=member.Pokemon with{EVs=_session.Battle.Player.EVs}});
            // Cmd_getexp awards EVs to the borrowed party and emits its EXP
            // text, but Wally's CONTROLLER_EXPUPDATE is BtlController_Empty:
            // no stored EXP, level-up, player acquisition or ordinary rewards.
            _trace.Add(new("TutorialExpUpdate:ControllerEmpty",state.RandomState,state.RandomState));
            Phase=WallyTutorialPhase.Experience;_revision++;
            PendingPresentation=new(_revision,"Experience",pending.After,Snapshot);return true;
        }
        if(Phase is WallyTutorialPhase.Capture or WallyTutorialPhase.Experience)
        {
            Phase=WallyTutorialPhase.Returning;_revision++;
            PendingPresentation=new(_revision,"Return",pending.After,null);return true;
        }
        if(Phase==WallyTutorialPhase.Returning){Phase=WallyTutorialPhase.Completed;return true;}
        if(Phase==WallyTutorialPhase.Recall){Phase=WallyTutorialPhase.ChooseBag;_timer=64;_revision++;return true;}
        Phase=WallyTutorialPhase.Actions;_timer=64;_revision++;return true;
    }
    public void LoadPlayerParty(string execution)
    {
        Require(execution,WallyTutorialPhase.Completed);
        // Existing party/bag owners were preserved, so no destructive swap or
        // invented historical acquisition needs to be undone here.
        _owner=null;_session=null;_party=null;_inventory=null;_bag=null;
        Phase=WallyTutorialPhase.Idle;_resourceFingerprint=null;
    }
    public void Cancel(string execution)
    {
        if(_owner!=execution)return;
        ValidateResources();_owner=null;PendingPresentation=null;_session=null;_party=null;_inventory=null;_bag=null;
        Phase=WallyTutorialPhase.Aborted;_resourceFingerprint=null;
    }
}
