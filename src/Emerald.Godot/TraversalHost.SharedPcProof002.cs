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
    private int _sharedPcStage002,_sharedPcOperation002;
    private bool _sharedPcInitialized002,_sharedPcHealRequested002,_sharedPcCloseStorage002;
    private uint _sharedPcFirst002,_sharedPcSecond002;
    private readonly List<object> _sharedPcReceipts002=[];
    private readonly HashSet<string> _sharedPcCaptures002=[];
    private readonly Dictionary<uint,string> _sharedPcIdentities002=[];
    private readonly HashSet<string> _sharedPcEscapes002=[];

    private static string PcIdentity002(PartyPokemon mon)=>JsonSerializer.Serialize(new{
        mon.Personality,mon.Pokemon.Species,mon.Pokemon.Nature,mon.Pokemon.IVs,mon.Pokemon.AbilityId,
        mon.OriginalTrainerId,mon.Origin005,mon.Nickname,mon.HeldItem,mon.Pokerus});
    private object SharedPcOwners002()=>new{
        Party=_session.Party.Snapshot(),Inventory=_session.GameState.Inventory.CaptureCheckpoint104() with{
            SourceStacks008=_session.GameState.Inventory.StackSnapshot008().ToArray()},
        _session.GameState.PlayerIdentity,_session.GameState.Wallet.Money,
        PcItems=_session.GameState.PcItems001.Snapshot(),
        Storage=_session.GameState.CampaignServices005!.Storage.Snapshot(),
        Acquisition=_session.GameState.CampaignServices005.Acquisition006!.Capture()};

    private void DriveSharedPcProof002()
    {
        var events=_session.Events!;var view=_session.Snapshot;var owner=_session.GameState.CampaignServices005!;
        if(_route102ProofMode=="shared-pc-read")
        {if(_session.SaveBlockedReason is null)FinishSharedPcProof002();return;}
        if(!_sharedPcInitialized002)
        {
            var party=_session.Party.Slots.OfType<PartyPokemon>().ToArray();
            if(party.Length!=2 || owner.Storage.Count!=0 || owner.Acquisition006?.Pokedex is null)
                throw new InvalidDataException("Shared PC proof needs the intact legal two-mon capture/history save.");
            _sharedPcFirst002=party[0].Personality;_sharedPcSecond002=party[1].Personality;
            foreach(var mon in party)_sharedPcIdentities002.Add(mon.Personality,PcIdentity002(mon));
            _sharedPcInitialized002=true;
        }
        foreach(var mon in _session.Party.Slots.OfType<PartyPokemon>().Concat(owner.Storage.Snapshot().Members.Select(s=>s.Member)))
            if(!_sharedPcIdentities002.TryGetValue(mon.Personality,out var expected)||PcIdentity002(mon)!=expected)
                throw new InvalidDataException("A PC operation or journey altered a mon's identity/origin/item.");
        if(_battleVisual003.Sample.Snapshot is {} shown&&
            (shown.PlayerHp>shown.PlayerMaxHp||shown.OpponentHp>shown.OpponentMaxHp))
            throw new InvalidDataException("A presentation sample mixed HP from different battle participants.");
        if(_session.WildMenu?.Snapshot is {Outcome:"Escaped"} escaped)
        {
            if(_battleVisual003.Pending.Any(clip=>clip.Kind is BattleVisualKind003.Move or BattleVisualKind003.Hp or BattleVisualKind003.Faint))
                throw new InvalidDataException("Successful RUN replayed an attack from another battle owner.");
            _sharedPcEscapes002.Add(escaped.ExecutionId);
        }
        if(_route102ProofFrames%300==0)
            GD.Print($"SHARED_PC002_PROGRESS stage={_sharedPcStage002} op={_sharedPcOperation002} {view.Map} {view.X},{view.Y} menu={events.Menus001?.Page} event={events.Snapshot.EventId}");
        if(_battleVisual003.Busy)
        {Inject(null);if(_battleVisual003.WaitingForConfirmation)TrainerProofKey(Key.Z);return;}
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
        if(events.Menus001 is {IsOpen:true} menu)
        {
            Inject(null);
            if(_route102ProofFrames%8==0&&_servicesOverlay001?.PcScreenBusy005!=true&&_pcConfirmAfterMosaic005 is null)
                DriveSharedPcMenu002(menu);
            return;
        }
        if(events.Snapshot.Dialogue is {} dialogue)
        {
            Inject(null);if(_sharedPcCaptures002.Add(dialogue.MessageId)&&dialogue.MessageId.Contains("RunningShoes",StringComparison.Ordinal))
                Capture("shared-pc-shoes-"+dialogue.MessageId);
            if(_route102ProofFrames%8==0&&events.CanConfirmDialogue)TrainerProofKey(Key.Z);return;
        }
        if(events.Choice is {} choice)
        {Inject(null);if(_route102ProofFrames%8==0)TrainerProofKey(choice.Yes?Key.Z:Key.Up);return;}
        if(events.IsActive||events.RequiresNeutralInput||_session.Lifecycle?.InputLocked==true||
            _session.WarpSnapshot.InputLocked||_session.WarpSnapshot.RequiresNeutralInput||_session.RecoveryOwnsInput||_session.WildRequiresNeutralInput)
        {Inject(null);return;}
        if(view.Phase!="Idle")return;

        if(_sharedPcStage002==0)
        {
            if(_session.WorldSnapshot.Flags.Contains("FLAG_SYS_B_DASH"))
            {_sharedPcStage002=1;RecordSharedPc002("source-shoes");return;}
            Facing? direction=view.Map switch{
                "MAP_ROUTE101"=>view.Y==_session.Catalogue.Find(view.Map)!.Height-1?Facing.Down:
                    StoryReplay066.Toward(_session,11,_session.Catalogue.Find(view.Map)!.Height-1),
                "MAP_LITTLEROOT_TOWN"=>StoryReplay066.Toward(_session,11,9),
                "MAP_LITTLEROOT_TOWN_PROFESSOR_BIRCHS_LAB"=>StoryReplay066.Toward(_session,6,12),
                _=>throw new InvalidOperationException("Unexpected starting shoes path: "+view.Map)};
            Inject(direction?.ToString());return;
        }
        bool petalburg=_sharedPcStage002 is 3 or 4;
        string center=petalburg?"MAP_PETALBURG_CITY_POKEMON_CENTER_1F":"MAP_OLDALE_TOWN_POKEMON_CENTER_1F";
        if(_sharedPcStage002==5&&view.Map==center)
        {_sharedPcStage002=6;_sharedPcOperation002=0;return;}
        if(_sharedPcStage002 is 1 or 3)
        {
            if(view.Map==center && _sharedPcHealRequested002)
            {
                if(_session.Party.Slots.OfType<PartyPokemon>().Any(p=>p.CurrentHp!=p.Pokemon.CalculateStats().Hp))
                    throw new InvalidDataException("The shared center did not heal the party.");
                _sharedPcStage002++;_sharedPcOperation002=0;_sharedPcHealRequested002=false;
                RecordSharedPc002(petalburg?"petalburg-healed-party-and-box":"oldale-healed");return;
            }
            if(view.Map==center&&view is {X:7,Y:4})
            {
                if(view.Facing!=Facing.Up){Inject(Facing.Up.ToString());return;}
                Inject(null);_sharedPcHealRequested002=true;TrainerProofKey(Key.Z);return;
            }
        }
        if(_sharedPcStage002 is 2 or 4 or 6)
        {
            int length=_sharedPcStage002==2?2:_sharedPcStage002==4?3:1;
            if(_sharedPcOperation002>=length)
            {
                if(_sharedPcStage002==6)
                {
                    Inject(null);if(_session.SaveBlockedReason is not null)return;
                    TrainerProofKey(Key.F5);FinishSharedPcProof002();return;
                }
                _sharedPcStage002++;_sharedPcOperation002=0;RecordSharedPc002("pc-visit-complete");return;
            }
            if(view.Map==center&&view is {X:10,Y:2})
            {
                if(view.Facing!=Facing.Up){Inject(Facing.Up.ToString());return;}
                Inject(null);TrainerProofKey(Key.Z);return;
            }
        }
        Facing? move;
        if(view.Map==center)
            move=StoryReplay066.Toward(_session,_sharedPcStage002 is 1 or 3?7:10,_sharedPcStage002 is 1 or 3?4:2);
        else if(view.Map.EndsWith("POKEMON_CENTER_1F",StringComparison.Ordinal))move=StoryReplay066.Toward(_session,7,8);
        else move=view.Map switch{
            "MAP_LITTLEROOT_TOWN"=>view is{X:11,Y:0}?Facing.Up:StoryReplay066.Toward(_session,11,0),
            "MAP_ROUTE101"=>view is{X:10,Y:0}?Facing.Up:StoryReplay066.Toward(_session,10,0),
            "MAP_OLDALE_TOWN"=>petalburg?(view is{X:0,Y:10}?Facing.Left:StoryReplay066.Toward(_session,0,10)):
                StoryReplay066.Toward(_session,6,16),
            "MAP_ROUTE102"=>petalburg?(view is{X:0,Y:6}?Facing.Left:StoryReplay066.Toward(_session,0,6)):
                view.X==_session.Catalogue.Find(view.Map)!.Width-1&&view.Y==10?Facing.Right:
                    StoryReplay066.Toward(_session,_session.Catalogue.Find(view.Map)!.Width-1,10),
            "MAP_PETALBURG_CITY"=>petalburg?StoryReplay066.Toward(_session,20,16):
                view is{X:29,Y:16}?Facing.Right:StoryReplay066.Toward(_session,29,16),
            _=>throw new InvalidOperationException("Unexpected shared PC route: "+view.Map)};
        Inject(move?.ToString());
    }

    private (string Action,uint Identity) SharedPcOperation002()=>_sharedPcStage002 switch{
        2=>_sharedPcOperation002==0?("store",_sharedPcSecond002):("last",_sharedPcFirst002),
        4=>_sharedPcOperation002 switch{0=>("withdraw",_sharedPcSecond002),1=>("store",_sharedPcFirst002),_=>("last",_sharedPcSecond002)},
        6=>("withdraw",_sharedPcFirst002),_=>throw new InvalidOperationException("PC opened outside its directed visit.")};

    private void DriveSharedPcMenu002(CampaignMenuSession001 menu)
    {
        var v=menu.Snapshot;int length=_sharedPcStage002==2?2:_sharedPcStage002==4?3:1;
        if(v.Page=="StorageMenu"&&_sharedPcCloseStorage002)_sharedPcCloseStorage002=false;
        if(_sharedPcOperation002>=length||_sharedPcCloseStorage002)
        {
            if(v.Storage?.ExitPrompt is {} prompt)
            {
                bool yes=!prompt.ContinueQuestion;
                TrainerProofKey(prompt.Yes==yes?Key.Z:yes?Key.Up:Key.Down);
            }
            else TrainerProofKey(Key.X);
            return;
        }
        var op=SharedPcOperation002();var storage=_session.GameState.CampaignServices005!.Storage;
        bool inParty=_session.Party.Slots.Any(p=>p?.Personality==op.Identity);
        if((op.Action=="store"&&!inParty&&storage.Contains(op.Identity))||(op.Action=="withdraw"&&inParty))
        {
            string photo="shared-pc-"+_sharedPcStage002+"-"+_sharedPcOperation002;
            if(_sharedPcCaptures002.Add(photo)){Capture(photo);return;}
            RecordSharedPc002(op.Action+":"+op.Identity);
            _sharedPcOperation002++;_sharedPcCloseStorage002=true;return;
        }
        if(v.Page=="PCMain"){TrainerProofKey(v.Selection==0?Key.Z:Key.Up);return;}
        if(v.Page=="StorageMenu")
        {int option=op.Action=="withdraw"?2:1;TrainerProofKey(v.Selection==option?Key.Z:Key.Down);return;}
        if(v.Page=="PcNotice"&&op.Action=="last")
        {
            if(_session.Party.Count!=1||v.SourcePcMessage!=SourcePcUi005.Text("gText_JustOnePkmn").Replace("{PAUSE_UNTIL_PRESS}",""))
                throw new InvalidDataException("Expected the original last-party-member restriction.");
            string photo="shared-pc-last-"+_sharedPcStage002;
            if(_sharedPcCaptures002.Add(photo)){Capture(photo);return;}
            RecordSharedPc002("source-last-party-block");
            _sharedPcOperation002++;_sharedPcCloseStorage002=true;TrainerProofKey(Key.Z);return;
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
    private void RecordSharedPc002(string step)=>_sharedPcReceipts002.Add(new{
        Step=step,Stage=_sharedPcStage002,Operation=_sharedPcOperation002,World=_session.WorldSnapshot.Position,
        Owners=SharedPcOwners002(),Random=_session.GameState.RandomState});
    private void FinishSharedPcProof002()
    {
        var owner=_session.GameState.CampaignServices005!;
        if(_session.Party.Count!=2||owner.Storage.Count!=0||_session.Snapshot.Map!="MAP_OLDALE_TOWN_POKEMON_CENTER_1F"||
            !_session.WorldSnapshot.Flags.Contains("FLAG_SYS_B_DASH")||_session.SaveBlockedReason is not null)
            throw new InvalidDataException("The shared PC journey has not settled.");
        using var output=System.IO.File.Open(Path.Combine(_evidence!,"shared-pc-result002.json"),FileMode.CreateNew);
        JsonSerializer.Serialize(output,new{Status="PASS_DIRECTED_LEGAL_PC_CROSS_CITY",Mode=_route102ProofMode,
            PrivatePartyPositionFlagsRngInjected=false,AutonomousGameplay="NOT_TESTED",
            Process=System.Environment.ProcessId,CappedFps=Engine.MaxFps,SaveSha256=Convert.ToHexString(SHA256.HashData(System.IO.File.ReadAllBytes(SaveFile))),
            Fingerprint=PersistentFingerprint(_session),Owners=SharedPcOwners002(),_session.GameState.RandomState,
            World=_session.WorldSnapshot,Steps=_sharedPcReceipts002,EscapesWithoutUnrelatedTurns=_sharedPcEscapes002.Count},new JsonSerializerOptions{WriteIndented=true});
        Capture("shared-pc-final");GD.Print("SHARED_PC002 PASS");FinishPokedexProcess002();
    }
}
#endif
