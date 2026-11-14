using System.Security.Cryptography;
using System.Text.Json;
using Emerald.Battle;
using Emerald.Core;
using Emerald.World;

namespace Emerald.Application;

public enum WallyTutorialPhase002 { Idle,Saved,Borrowed,Opening,Actions,Moves,TurnPlayback,Recall,ChooseBag,OpenBag,Bag,Capture,Returning,Completed,Aborted,Experience }
public sealed record WallyTutorialPresentation002(long Revision,string Kind,CampaignBattleSnapshot? Before,
    CampaignBattleSnapshot? After,TurnResult? Turn=null,CapturePresentation006? Capture=null);
public sealed record WallyTutorialTrace002(string Kind,Sfc32State Before,Sfc32State After,MoveId? OpponentMove=null);

/// <summary>Source catch-tutorial controller over the shared Battle engine.
/// The NPC owns a temporary party/bag; the player's owners are never exchanged.
/// Only Application's existing STREAM1 advances. Every playback boundary must
/// be acknowledged before the source controller may commit its next action.</summary>
public sealed class WallyTutorialSession002(ApplicationGameState state,SourceSoundService? sounds=null)
{
    private ref Sfc32Random Random=>ref state.Random;
    private string? _owner,_resourceFingerprint;
    private long _revision,_lastTick=-1;
    private int _timer,_turns;
    private uint _experience002;
    private PartyPokemon? _zigzagoon,_ralts;
    private PartyState? _party;
    private PartyBattleSession? _session;
    private InventoryState? _inventory;
    private BattleBagMenu005? _bag;
    private readonly List<WallyTutorialTrace002> _trace=[];
    public string? Owner=>_owner;
    public WallyTutorialPhase002 Phase {get;private set;}
    public bool IsActive=>Phase is not(WallyTutorialPhase002.Idle or WallyTutorialPhase002.Aborted);
    public WallyTutorialPresentation002? PendingPresentation {get;private set;}
    public PartyState? TemporaryParty=>_party;
    public InventoryState? TemporaryInventory=>_inventory;
    public PartyPokemon? Ralts=>_ralts;
    public BattleState? Battle=>_session?.Battle;
    public PartyBattlePhase? Result002=>_session?.Phase;
    public IReadOnlyList<WallyTutorialTrace002> Trace=>_trace.AsReadOnly();
    public int TurnsResolved=>_turns;
    public string? ResourceFingerprint=>_resourceFingerprint;

    private string Fingerprint()=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new{
        Party=state.Party.Snapshot(),Bag=state.Inventory.CaptureCheckpoint104(),state.Wallet.Money,state.PlayerIdentity,
        Storage=state.CampaignServices005?.Storage.Snapshot(),Acquisition=state.CampaignServices005?.Acquisition006?.Capture()})));
    private void ValidateResources()
    {
        if(_resourceFingerprint is null||Fingerprint()!=_resourceFingerprint)
            throw new InvalidOperationException("Player resources changed while the source tutorial owned the scene.");
    }
    private void Require(string execution,WallyTutorialPhase002 expected)
    {
        if(_owner!=execution||Phase!=expected)throw new InvalidOperationException("Stale or out-of-order Wally tutorial operation.");
        ValidateResources();
    }
    public void SavePlayerParty(string execution)
    {
        if(string.IsNullOrWhiteSpace(execution)||IsActive||state.PlayerIdentity is null||state.IsPlayerIdentityInitializationPending||state.Party.Count==0)
            throw new InvalidOperationException("The source tutorial requires an existing player identity and party, with no other loan.");
        _owner=execution;_resourceFingerprint=Fingerprint();Phase=WallyTutorialPhase002.Saved;
        _trace.Clear();_turns=0;_lastTick=-1;_experience002=0;
    }
    public void LoadWallyZigzagoon(string execution)
    {
        Require(execution,WallyTutorialPhase002.Saved);
        var pending=Random;var before=pending.Capture();
        var generated=SourceProgressionRules067.CreateOrdinaryWild(SpeciesId.Zigzagoon,7,ref pending);
        var species=SpeciesCatalog.Get(SpeciesId.Zigzagoon);
        if(species.Abilities[1]!=82)throw new NotSupportedException("Unreviewed source Wally second ability.");
        var move=new MoveState((int)MoveId.Tackle,MoveCatalog.Get(MoveId.Tackle).Pp,MoveCatalog.Get(MoveId.Tackle).Pp);
        _zigzagoon=generated with{Pokemon=generated.Pokemon with{AbilityId=82},AbilitySlot105=1,
            Moves=[move],OriginalTrainerId=state.PlayerIdentity!.OriginalTrainerId};
        _party=new();_party.Add(_zigzagoon);_party.SelectActive(0);
        Random=pending;Phase=WallyTutorialPhase002.Borrowed;
        _trace.Add(new("CreateRandomMon:Zigzagoon7",before,state.RandomState));
    }
    public bool StartBattle(string execution)
    {
        if(_owner==execution&&Phase==WallyTutorialPhase002.Completed){ValidateResources();return true;}
        if(_owner==execution&&Phase is not(WallyTutorialPhase002.Borrowed or WallyTutorialPhase002.Saved or WallyTutorialPhase002.Idle or WallyTutorialPhase002.Aborted))return false;
        Require(execution,WallyTutorialPhase002.Borrowed);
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
        Phase=WallyTutorialPhase002.Opening;_revision++;
        PendingPresentation=new(_revision,"Opening",null,Snapshot);
        return false;
    }
    public CampaignBattleSnapshot? Snapshot
    {
        get
        {
            if(_session is null || Phase is WallyTutorialPhase002.Returning or WallyTutorialPhase002.Completed or WallyTutorialPhase002.Idle or WallyTutorialPhase002.Aborted)return null;
            var b=_session.Battle;
            string phase=Phase==WallyTutorialPhase002.Moves?"Moves":
                Phase is WallyTutorialPhase002.TurnPlayback or WallyTutorialPhase002.Recall or WallyTutorialPhase002.Capture or WallyTutorialPhase002.Experience?"Message":"Actions";
            string message=Phase switch{
                WallyTutorialPhase002.Recall=>SourceWallyPresentation002.Text("Throw"),
                WallyTutorialPhase002.Capture=>SourceWallyPresentation002.Text("Caught"),
                WallyTutorialPhase002.Experience=>$"ZIGZAGOON gained {_experience002} EXP. Points!",
                _=>"What will WALLY do?"};
            var moves=b.PlayerMoves.Select(m=>new CampaignMoveView(m,MoveCatalog.Get(m).Name,b.PlayerPp[m],MoveCatalog.Get(m).Pp){Type=MoveCatalog.Get(m).Type}).ToArray();
            return new(_owner!,_revision,phase,0,true,Phase==WallyTutorialPhase002.OpenBag||Phase==WallyTutorialPhase002.Bag?1:0,0,message,
                b.Player.Species,b.Opponent.Species,b.Player.Level,b.Opponent.Level,b.PlayerHp,b.Player.CalculateStats().Hp,b.OpponentHp,b.Opponent.CalculateStats().Hp,
                moves,Phase==WallyTutorialPhase002.Capture?"Captured":_session.Phase==PartyBattlePhase.Won?"Won":null,state.RandomState)
            { PlayerIdentity003=_zigzagoon!.Personality,OpponentIdentity003=_ralts!.Personality,
                // These freshly generated temporary NPC mons have a known zero
                // shinyModifier, although no player acquisition origin is attached.
                PlayerShiny002=PokemonAppearanceRules002.IsShiny(_zigzagoon.Personality,_zigzagoon.OriginalTrainerId!.Value,false),
                OpponentShiny002=PokemonAppearanceRules002.IsShiny(_ralts.Personality,_ralts.OriginalTrainerId!.Value,false),
                PlayerTrainerSymbol002="TRAINER_PIC_WALLY",CatchTutorial002=true,
                PlayerTrainerStanding002=Phase is WallyTutorialPhase002.Recall or WallyTutorialPhase002.ChooseBag or WallyTutorialPhase002.OpenBag or WallyTutorialPhase002.Bag or WallyTutorialPhase002.Capture,
                PlayerName="ZIGZAGOON",OpponentName="RALTS",PlayerStatus=b.PlayerPersistentStatus.Condition,OpponentStatus=b.OpponentPersistentStatus.Condition,
                PlayerGender=BattleCardData001.Gender(_zigzagoon.Personality,SpeciesCatalog.Get(SpeciesId.Zigzagoon).GenderRatio),
                OpponentGender=BattleDisplayGender001.Male,
                Bag005=Phase==WallyTutorialPhase002.Bag?_bag!.View(_inventory!) with{Avatar=PlayerAvatar.Brendan}:null };
        }
    }
    public void Tick(long tick)
    {
        if(tick<=_lastTick)return;_lastTick=tick;
        if(_owner is null||PendingPresentation is not null)return;
        if(Phase is not(WallyTutorialPhase002.Actions or WallyTutorialPhase002.Moves or WallyTutorialPhase002.ChooseBag or WallyTutorialPhase002.OpenBag or WallyTutorialPhase002.Bag))return;
        ValidateResources();
        if(Phase==WallyTutorialPhase002.Bag){AdvanceBag();return;}
        if(--_timer!=0)return;
        if(Phase==WallyTutorialPhase002.Actions)
        {
            if(_turns==2)
            {
                var before=Snapshot;Phase=WallyTutorialPhase002.Recall;_revision++;
                PendingPresentation=new(_revision,"Recall",before,Snapshot);return;
            }
            SelectSound();Phase=WallyTutorialPhase002.Moves;_timer=80;_revision++;return;
        }
        if(Phase==WallyTutorialPhase002.Moves){SelectSound();ResolveTurn();return;}
        if(Phase==WallyTutorialPhase002.ChooseBag){SelectSound();Phase=WallyTutorialPhase002.OpenBag;_timer=64;_revision++;return;}
        SelectSound();_inventory=InventoryState.CreateSourcePockets133();
        if(!_inventory.TryAdd(ItemId.Potion,1)||!_inventory.TryAdd(ItemId.PokeBall,1))throw new InvalidOperationException("Source tutorial bag could not be prepared.");
        _bag=new();Phase=WallyTutorialPhase002.Bag;_timer=0;_revision++;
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
        Random=pending;_turns++;Phase=WallyTutorialPhase002.TurnPlayback;_revision++;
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
        var capture=new CapturePresentation006(ItemId.PokeBall,result,SpeciesId.Ralts,_ralts!.Personality,false)
            {ThrowOrigin002=new(64,91,SourceWallyPresentation002.ThrowReleaseTick)};
        _session!.Capture();Phase=WallyTutorialPhase002.Capture;_revision++;
        _trace.Add(new("TutorialCapture",random,state.RandomState));
        PendingPresentation=new(_revision,"Capture",before,Snapshot,Capture:capture);
    }
    public bool AcknowledgePresentation(string execution,long revision)
    {
        if(_owner!=execution||PendingPresentation is not{} pending||pending.Revision!=revision)return false;
        ValidateResources();PendingPresentation=null;
        if(Phase==WallyTutorialPhase002.TurnPlayback && _session?.Phase==PartyBattlePhase.Won)
        {
            var recipient=_party!.Active!;
            _experience002=SourceProgressionRules067.Experience(_ralts!.Pokemon,recipient.Pokemon);
            _session.Battle.AwardEffort(SourceProgressionRules067.YieldFor(_ralts.Pokemon.Species,recipient),252);
            _party.UpdateSlot(_party.ActiveSlot,member=>member with{Pokemon=member.Pokemon with{EVs=_session.Battle.Player.EVs}});
            // Cmd_getexp awards EVs to the borrowed party and emits its EXP
            // text, but Wally's CONTROLLER_EXPUPDATE is BtlController_Empty:
            // no stored EXP, level-up, player acquisition or ordinary rewards.
            _trace.Add(new("TutorialExpUpdate:ControllerEmpty",state.RandomState,state.RandomState));
            Phase=WallyTutorialPhase002.Experience;_revision++;
            PendingPresentation=new(_revision,"Experience",pending.After,Snapshot);return true;
        }
        if(Phase is WallyTutorialPhase002.Capture or WallyTutorialPhase002.Experience)
        {
            Phase=WallyTutorialPhase002.Returning;_revision++;
            PendingPresentation=new(_revision,"Return",pending.After,null);return true;
        }
        if(Phase==WallyTutorialPhase002.Returning){Phase=WallyTutorialPhase002.Completed;return true;}
        if(Phase==WallyTutorialPhase002.Recall){Phase=WallyTutorialPhase002.ChooseBag;_timer=64;_revision++;return true;}
        Phase=WallyTutorialPhase002.Actions;_timer=64;_revision++;return true;
    }
    public void LoadPlayerParty(string execution)
    {
        Require(execution,WallyTutorialPhase002.Completed);
        // Existing party/bag owners were preserved, so no destructive swap or
        // invented historical acquisition needs to be undone here.
        _owner=null;_session=null;_party=null;_inventory=null;_bag=null;
        Phase=WallyTutorialPhase002.Idle;_resourceFingerprint=null;
    }
    public void Cancel(string execution)
    {
        if(_owner!=execution)return;
        ValidateResources();_owner=null;PendingPresentation=null;_session=null;_party=null;_inventory=null;_bag=null;
        Phase=WallyTutorialPhase002.Aborted;_resourceFingerprint=null;
    }
}
