#if DEBUG
using System.Security.Cryptography;
using System.Text.Json;
using Emerald.Application;
using Emerald.Core;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private int _repelProofStage002;
    private bool _repelProofRight002=true;
    private Sfc32State? _repelProofRandom002;

    private void DriveRepelProof002()
    {
        var events=_session.Events!;
        var menu=events.Menus001!;
        var snapshot=_session.Snapshot;
        int remaining=_session.WorldSnapshot.Vars.GetValueOrDefault("VAR_REPEL_STEP_COUNT");
        if(_route102ProofMode=="repel-read")
        {
            if(_session.SaveBlockedReason is null)
            {
                if(remaining is <=0 or >100 || _session.GameState.Inventory.Count(ItemId.Repel)!=0)
                    throw new InvalidOperationException("Loaded Repel state differs from the component checkpoint.");
                FinishRepelProof002();
            }
            return;
        }
        if(snapshot.Map!="MAP_LITTLEROOT_TOWN")throw new InvalidOperationException("Expected the legal town checkpoint.");
        if(_repelProofStage002==0)
        {
            if(_session.SaveBlockedReason is not null)return;
            if(snapshot.X!=10 || snapshot.Y!=11 || remaining!=0 ||
                _session.GameState.Inventory.Count(ItemId.Repel)!=0)
                throw new InvalidOperationException("The reviewed private seed changed.");
            // Explicit component fixture. Acquisition in Petalburg is still
            // pending. All subsequent actions go through normal product input.
            if(!_session.GameState.Inventory.TryAdd(ItemId.Repel,2))throw new InvalidOperationException("No room for the controlled field-item fixture.");
            _repelProofRandom002=_session.GameState.RandomState;
            TrainerProofKey(Key.Enter);
            _repelProofStage002=1;
            return;
        }
        if(menu.IsOpen)
        {
            Inject(null);
            if(_route102ProofFrames%12!=0)return;
            switch(_repelProofStage002)
            {
                case 1:
                    if(menu.Snapshot.Entries[menu.Snapshot.Selection]!="BAG"){TrainerProofKey(Key.Down);return;}
                    TrainerProofKey(Key.Z);
                    _repelProofStage002=2;
                    return;
                case 2:
                    if(menu.Page!="Bag")throw new InvalidOperationException("Expected original bag.");
                    if(menu.Snapshot.Items[menu.Snapshot.Selection].Id!=ItemId.Repel){TrainerProofKey(Key.Down);return;}
                    TrainerProofKey(Key.Z);
                    _repelProofStage002=3;
                    return;
                case 3:
                    if(menu.Page!="BagAction")throw new InvalidOperationException("Expected original USE context.");
                    TrainerProofKey(Key.Z);
                    _repelProofStage002=4;
                    return;
                case 4:
                    if(menu.Page!="Notice")return;
                    if(remaining!=100 || _session.GameState.Inventory.Count(ItemId.Repel)!=1 ||
                        !events.Sounds!.Requests.Any(cue=>cue.Identity=="SE_REPEL"))
                        throw new InvalidOperationException("Repel item task did not complete once.");
                    Capture("repel-source-bag");
                    TrainerProofKey(Key.Z);
                    _repelProofStage002=5;
                    return;
                case 5:
                    TrainerProofKey(Key.X);
                    _repelProofStage002=6;
                    return;
                case 6:
                    TrainerProofKey(Key.X);
                    _repelProofStage002=7;
                    return;
                default:throw new InvalidOperationException("Unexpected Repel component menu.");
            }
        }
        if(events.Choice is {} choice)
        {
            Inject(null);
            if(_route102ProofFrames%12==0)
            {
                if(!choice.Yes)TrainerProofKey(Key.Up);
                else TrainerProofKey(Key.Z);
            }
            return;
        }
        if(events.Snapshot.Dialogue is {} dialogue)
        {
            Inject(null);
            if(_route102ProofFrames%12!=0)return;
            if(_repelProofStage002==7 && dialogue.Text.Contains("wore off",StringComparison.Ordinal))
            {
                Capture("repel-source-expired");
                _repelProofStage002=8;
            }
            TrainerProofKey(Key.Z);
            return;
        }
        if(events.IsActive || events.RequiresNeutralInput || _session.Lifecycle?.InputLocked==true)
        {Inject(null);return;}
        if(snapshot.Phase!="Idle")return;
        if(_repelProofStage002==8)
        {
            Inject(null);
            if(remaining!=100 || _session.GameState.Inventory.Count(ItemId.Repel)!=0 ||
                _session.GameState.RandomState!=_repelProofRandom002)
                throw new InvalidOperationException("Source renewal did not preserve item ownership and RNG.");
            if(_session.SaveBlockedReason is not null)return;
            TrainerProofKey(Key.F5);
            FinishRepelProof002();
            return;
        }
        if(_repelProofStage002!=7)throw new InvalidOperationException("Unexpected Repel component stage.");
        if(snapshot.X==(_repelProofRight002?11:10))_repelProofRight002=!_repelProofRight002;
        Inject((_repelProofRight002?Facing.Right:Facing.Left).ToString());
    }

    private void FinishRepelProof002()
    {
        Directory.CreateDirectory(_evidence!);
        using var file=System.IO.File.Open(Path.Combine(_evidence!,"repel-result.json"),FileMode.CreateNew);
        JsonSerializer.Serialize(file,new
        {
            Status="PASS_CONTROLLED_FIELD_ITEM_RUNTIME",Mode=_route102ProofMode,
            Setup="Private copy of legal post-shoes save plus two explicitly injected Repel items for this component test. Acquisition not certified.",
            SaveSha256=Convert.ToHexString(SHA256.HashData(System.IO.File.ReadAllBytes(SaveFile))),
            Fingerprint=PersistentFingerprint(_session),_session.GameState.PlayerIdentity,_session.GameState.RandomState,
            _session.WorldSnapshot.Position,RemainingSteps=_session.WorldSnapshot.Vars.GetValueOrDefault("VAR_REPEL_STEP_COUNT"),
            Inventory=_session.GameState.Inventory.StackSnapshot008(),Sounds=_session.Events!.Sounds!.Requests,
            CappedFps=Engine.MaxFps,Process=System.Environment.ProcessId
        },new JsonSerializerOptions{WriteIndented=true});
        GD.Print("REPEL002 PASS "+_route102ProofMode);
        _finishing=true;GetTree().Quit();
    }
}
#endif
