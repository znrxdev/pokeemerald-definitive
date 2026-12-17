#if DEBUG
using System.Security.Cryptography;
using System.Text.Json;
using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private int _sharedPcStage,_sharedPcOperation;
    private bool _sharedPcInitialized,_sharedPcHealRequested,_sharedPcCloseStorage;
    private uint _sharedPcFirst,_sharedPcSecond;
    private readonly List<object> _sharedPcReceipts=[];
    private readonly HashSet<string> _sharedPcCaptures=[];
    private readonly Dictionary<uint,string> _sharedPcIdentities=[];
    private readonly HashSet<string> _sharedPcEscapes=[];

    private static string PcIdentity(PartyPokemon mon)=>JsonSerializer.Serialize(new{
        mon.Personality,mon.Pokemon.Species,mon.Pokemon.Nature,mon.Pokemon.IVs,mon.Pokemon.AbilityId,
        mon.OriginalTrainerId,mon.Origin005,mon.Nickname,mon.HeldItem,mon.Pokerus});
    private object SharedPcOwners()=>new{
        Party=_session.Party.Snapshot(),Inventory=_session.GameState.Inventory.CaptureCheckpoint() with{
            SourceStacks008=_session.GameState.Inventory.StackSnapshot().ToArray()},
        _session.GameState.PlayerIdentity,_session.GameState.Wallet.Money,
        PcItems=_session.GameState.PcItems.Snapshot(),
        Storage=_session.GameState.CampaignServices!.Storage.Snapshot(),
        Acquisition=_session.GameState.CampaignServices.Acquisition!.Capture()};

    private void DriveSharedPcProof()
    {
        var events=_session.Events!;var view=_session.Snapshot;var owner=_session.GameState.CampaignServices!;
        if(_route102ProofMode=="shared-pc-read")
        {if(_session.SaveBlockedReason is null)FinishSharedPcProof();return;}
        if(!_sharedPcInitialized)
        {
            var party=_session.Party.Slots.OfType<PartyPokemon>().ToArray();
            if(party.Length!=2 || owner.Storage.Count!=0 || owner.Acquisition?.Pokedex is null)
                throw new InvalidDataException("Shared PC proof needs the intact legal two-mon capture/history save.");
            _sharedPcFirst=party[0].Personality;_sharedPcSecond=party[1].Personality;
            foreach(var mon in party)_sharedPcIdentities.Add(mon.Personality,PcIdentity(mon));
            _sharedPcInitialized=true;
        }
        foreach(var mon in _session.Party.Slots.OfType<PartyPokemon>().Concat(owner.Storage.Snapshot().Members.Select(s=>s.Member)))
            if(!_sharedPcIdentities.TryGetValue(mon.Personality,out var expected)||PcIdentity(mon)!=expected)
                throw new InvalidDataException("A PC operation or journey altered a mon's identity/origin/item.");
        if(_battleVisual.Sample.Snapshot is {} shown&&
            (shown.PlayerHp>shown.PlayerMaxHp||shown.OpponentHp>shown.OpponentMaxHp))
            throw new InvalidDataException("A presentation sample mixed HP from different battle participants.");
        if(_session.WildMenu?.Snapshot is {Outcome:"Escaped"} escaped)
        {
            if(_battleVisual.Pending.Any(clip=>clip.Kind is BattleVisualKind.Move or BattleVisualKind.Hp or BattleVisualKind.Faint))
                throw new InvalidDataException("Successful RUN replayed an attack from another battle owner.");
            _sharedPcEscapes.Add(escaped.ExecutionId);
        }
        if(_route102ProofFrames%300==0)
            GD.Print($"SHARED_PC002_PROGRESS stage={_sharedPcStage} op={_sharedPcOperation} {view.Map} {view.X},{view.Y} menu={events.Menus?.Page} event={events.Snapshot.EventId}");
        if(_battleVisual.Busy)
        {Inject(null);if(_battleVisual.WaitingForConfirmation)TrainerProofKey(Key.Z);return;}
        if(_trainerMenu?.Snapshot is {} trainer)
        {
            Inject(null);if(_route102ProofFrames%8!=0)return;
            if(trainer.Phase=="ProgressionGap")throw new InvalidOperationException(trainer.Message);
            if(trainer.Phase=="Moves"&&trainer.MoveSelection!=0)TrainerProofKey(Key.Up);
            else TrainerProofKey(Key.Z);
            return;
        }
        if(_session.WildMenu is {} wild)
        {
            Inject(null);if(_route102ProofFrames%8!=0)return;
            var b=wild.Snapshot;
            TrainerProofKey(b.Phase=="Actions"&&b.ActionSelection!=3
                ?b.ActionSelection<2?Key.Down:Key.Right:Key.Z);
            return;
        }
        if(events.Menus is {IsOpen:true} menu)
        {
            Inject(null);
            if(_route102ProofFrames%8==0&&_servicesOverlay?.PcScreenBusy!=true&&_pcConfirmAfterMosaic is null)
                DriveSharedPcMenu(menu);
            return;
        }
        if(events.Snapshot.Dialogue is {} dialogue)
        {
            Inject(null);if(_sharedPcCaptures.Add(dialogue.MessageId)&&dialogue.MessageId.Contains("RunningShoes",StringComparison.Ordinal))
                Capture("shared-pc-shoes-"+dialogue.MessageId);
            if(_route102ProofFrames%8==0&&events.CanConfirmDialogue)TrainerProofKey(Key.Z);return;
        }
        if(events.Choice is {} choice)
        {Inject(null);if(_route102ProofFrames%8==0)TrainerProofKey(choice.Yes?Key.Z:Key.Up);return;}
        if(events.IsActive||events.RequiresNeutralInput||_session.Lifecycle?.InputLocked==true||
            _session.WarpSnapshot.InputLocked||_session.WarpSnapshot.RequiresNeutralInput||_session.RecoveryOwnsInput||_session.WildRequiresNeutralInput)
        {Inject(null);return;}
        if(view.Phase!="Idle")return;

        if(_sharedPcStage==0)
        {
            if(_session.WorldSnapshot.Flags.Contains("FLAG_SYS_B_DASH"))
            {_sharedPcStage=1;RecordSharedPc("source-shoes");return;}
            Facing? direction=view.Map switch{
                "MAP_ROUTE101"=>view.Y==_session.Catalogue.Find(view.Map)!.Height-1?Facing.Down:
                    StoryReplay.Toward(_session,11,_session.Catalogue.Find(view.Map)!.Height-1),
                "MAP_LITTLEROOT_TOWN"=>StoryReplay.Toward(_session,11,9),
                "MAP_LITTLEROOT_TOWN_PROFESSOR_BIRCHS_LAB"=>StoryReplay.Toward(_session,6,12),
                _=>throw new InvalidOperationException("Unexpected starting shoes path: "+view.Map)};
            Inject(direction?.ToString());return;
        }
        bool petalburg=_sharedPcStage is 3 or 4;
        string center=petalburg?"MAP_PETALBURG_CITY_POKEMON_CENTER_1F":"MAP_OLDALE_TOWN_POKEMON_CENTER_1F";
        if(_sharedPcStage==5&&view.Map==center)
        {_sharedPcStage=6;_sharedPcOperation=0;return;}
        if(_sharedPcStage is 1 or 3)
        {
            if(view.Map==center && _sharedPcHealRequested)
            {
                if(_session.Party.Slots.OfType<PartyPokemon>().Any(p=>p.CurrentHp!=p.Pokemon.CalculateStats().Hp))
                    throw new InvalidDataException("The shared center did not heal the party.");
                _sharedPcStage++;_sharedPcOperation=0;_sharedPcHealRequested=false;
                RecordSharedPc(petalburg?"petalburg-healed-party-and-box":"oldale-healed");return;
            }
            if(view.Map==center&&view is {X:7,Y:4})
            {
                if(view.Facing!=Facing.Up){Inject(Facing.Up.ToString());return;}
                Inject(null);_sharedPcHealRequested=true;TrainerProofKey(Key.Z);return;
            }
        }
        if(_sharedPcStage is 2 or 4 or 6)
        {
            int length=_sharedPcStage==2?2:_sharedPcStage==4?3:1;
            if(_sharedPcOperation>=length)
            {
                if(_sharedPcStage==6)
                {
                    Inject(null);if(_session.SaveBlockedReason is not null)return;
                    TrainerProofKey(Key.F5);FinishSharedPcProof();return;
                }
                _sharedPcStage++;_sharedPcOperation=0;RecordSharedPc("pc-visit-complete");return;
            }
            if(view.Map==center&&view is {X:10,Y:2})
            {
                if(view.Facing!=Facing.Up){Inject(Facing.Up.ToString());return;}
                Inject(null);TrainerProofKey(Key.Z);return;
            }
        }
        Facing? move;
        if(view.Map==center)
            move=StoryReplay.Toward(_session,_sharedPcStage is 1 or 3?7:10,_sharedPcStage is 1 or 3?4:2);
        else if(view.Map.EndsWith("POKEMON_CENTER_1F",StringComparison.Ordinal))move=StoryReplay.Toward(_session,7,8);
        else move=view.Map switch{
            "MAP_LITTLEROOT_TOWN"=>view is{X:11,Y:0}?Facing.Up:StoryReplay.Toward(_session,11,0),
            "MAP_ROUTE101"=>view is{X:10,Y:0}?Facing.Up:StoryReplay.Toward(_session,10,0),
            "MAP_OLDALE_TOWN"=>petalburg?(view is{X:0,Y:10}?Facing.Left:StoryReplay.Toward(_session,0,10)):
                StoryReplay.Toward(_session,6,16),
            "MAP_ROUTE102"=>petalburg?(view is{X:0,Y:6}?Facing.Left:StoryReplay.Toward(_session,0,6)):
                view.X==_session.Catalogue.Find(view.Map)!.Width-1&&view.Y==10?Facing.Right:
                    StoryReplay.Toward(_session,_session.Catalogue.Find(view.Map)!.Width-1,10),
            "MAP_PETALBURG_CITY"=>petalburg?StoryReplay.Toward(_session,20,16):
                view is{X:29,Y:16}?Facing.Right:StoryReplay.Toward(_session,29,16),
            _=>throw new InvalidOperationException("Unexpected shared PC route: "+view.Map)};
        Inject(move?.ToString());
    }

    private (string Action,uint Identity) SharedPcOperation()=>_sharedPcStage switch{
        2=>_sharedPcOperation==0?("store",_sharedPcSecond):("last",_sharedPcFirst),
        4=>_sharedPcOperation switch{0=>("withdraw",_sharedPcSecond),1=>("store",_sharedPcFirst),_=>("last",_sharedPcSecond)},
        6=>("withdraw",_sharedPcFirst),_=>throw new InvalidOperationException("PC opened outside its directed visit.")};

    private void DriveSharedPcMenu(CampaignMenuSession menu)
    {
        var v=menu.Snapshot;int length=_sharedPcStage==2?2:_sharedPcStage==4?3:1;
        if(v.Page=="StorageMenu"&&_sharedPcCloseStorage)_sharedPcCloseStorage=false;
        if(_sharedPcOperation>=length||_sharedPcCloseStorage)
        {
            if(v.Storage?.ExitPrompt is {} prompt)
            {
                bool yes=!prompt.ContinueQuestion;
                TrainerProofKey(prompt.Yes==yes?Key.Z:yes?Key.Up:Key.Down);
            }
            else TrainerProofKey(Key.X);
            return;
        }
        var op=SharedPcOperation();var storage=_session.GameState.CampaignServices!.Storage;
        bool inParty=_session.Party.Slots.Any(p=>p?.Personality==op.Identity);
        if((op.Action=="store"&&!inParty&&storage.Contains(op.Identity))||(op.Action=="withdraw"&&inParty))
        {
            string photo="shared-pc-"+_sharedPcStage+"-"+_sharedPcOperation;
            if(_sharedPcCaptures.Add(photo)){Capture(photo);return;}
            RecordSharedPc(op.Action+":"+op.Identity);
            _sharedPcOperation++;_sharedPcCloseStorage=true;return;
        }
        if(v.Page=="PCMain"){TrainerProofKey(v.Selection==0?Key.Z:Key.Up);return;}
        if(v.Page=="StorageMenu")
        {int option=op.Action=="withdraw"?2:1;TrainerProofKey(v.Selection==option?Key.Z:Key.Down);return;}
        if(v.Page=="PcNotice"&&op.Action=="last")
        {
            if(_session.Party.Count!=1||v.SourcePcMessage!=SourcePcUi.Text("gText_JustOnePkmn").Replace("{PAUSE_UNTIL_PRESS}",""))
                throw new InvalidDataException("Expected the original last-party-member restriction.");
            string photo="shared-pc-last-"+_sharedPcStage;
            if(_sharedPcCaptures.Add(photo)){Capture(photo);return;}
            RecordSharedPc("source-last-party-block");
            _sharedPcOperation++;_sharedPcCloseStorage=true;TrainerProofKey(Key.Z);return;
        }
        if(v.Storage is not {} box)throw new InvalidOperationException("Unexpected original PC page "+v.Page);
        if(box.Withdrawal is not null||box.BoxScroll is not null)return;
        if(box.Notice is not null){TrainerProofKey(Key.Z);return;}
        if(box.BoxOptions?.Chooser is {} chooser){TrainerProofKey(chooser.Index==0?Key.Z:Key.Left);return;}
        bool deposit=op.Action is "store" or "last";
        if(box.Actions.Count>0)
        {string action=deposit?"STORE":"WITHDRAW";TrainerProofKey(box.Actions[box.ActionSelection]==action?Key.Z:Key.Down);return;}
        int slot=deposit?Array.FindIndex(_session.Party.Slots.ToArray(),p=>p?.Personality==op.Identity):
            storage.Snapshot().Members.Single(p=>p.Member.Personality==op.Identity).Slot.Position;
        if(deposit&&box.Area!="Party"||!deposit&&box.Area!="Box")
            throw new InvalidDataException("The original PC mode did not select its source pane.");
        if(box.Position==slot)TrainerProofKey(Key.Z);
        else if(box.Area=="Party")TrainerProofKey(Key.Down);
        else TrainerProofKey(box.Position%6!=slot%6?Key.Right:Key.Down);
    }
    private void RecordSharedPc(string step)=>_sharedPcReceipts.Add(new{
        Step=step,Stage=_sharedPcStage,Operation=_sharedPcOperation,World=_session.WorldSnapshot.Position,
        Owners=SharedPcOwners(),Random=_session.GameState.RandomState});
    private void FinishSharedPcProof()
    {
        var owner=_session.GameState.CampaignServices!;
        if(_session.Party.Count!=2||owner.Storage.Count!=0||_session.Snapshot.Map!="MAP_OLDALE_TOWN_POKEMON_CENTER_1F"||
            !_session.WorldSnapshot.Flags.Contains("FLAG_SYS_B_DASH")||_session.SaveBlockedReason is not null)
            throw new InvalidDataException("The shared PC journey has not settled.");
        using var output=System.IO.File.Open(Path.Combine(_evidence!,"shared-pc-result002.json"),FileMode.CreateNew);
        JsonSerializer.Serialize(output,new{Status="PASS_DIRECTED_LEGAL_PC_CROSS_CITY",Mode=_route102ProofMode,
            PrivatePartyPositionFlagsRngInjected=false,AutonomousGameplay="NOT_TESTED",
            Process=System.Environment.ProcessId,CappedFps=Engine.MaxFps,SaveSha256=Convert.ToHexString(SHA256.HashData(System.IO.File.ReadAllBytes(SaveFile))),
            Fingerprint=PersistentFingerprint(_session),Owners=SharedPcOwners(),_session.GameState.RandomState,
            World=_session.WorldSnapshot,Steps=_sharedPcReceipts,EscapesWithoutUnrelatedTurns=_sharedPcEscapes.Count},new JsonSerializerOptions{WriteIndented=true});
        Capture("shared-pc-final");GD.Print("SHARED_PC002 PASS");FinishPokedexProcess();
    }
}
#endif
