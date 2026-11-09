#if DEBUG
using System.Security.Cryptography;
using System.Text.Json;
using Emerald.Application;
using Emerald.Core;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private int _martProofStage002;
    private ushort _martBeforePotion002;
    private uint _martBeforeMoney002;
    private Sfc32State? _martBeforeRandom002;

    private void DriveOldaleMartProof002()
    {
        var events=_session.Events!;
        var view=_session.Snapshot;
        var menus=events.Menus001!;
        if(_route102ProofMode=="mart-read")
        {
            if(_session.SaveBlockedReason is null)FinishOldaleMartProof002();
            return;
        }
        if(_battleVisual003.Busy)
        {
            Inject(null);
            if(_battleVisual003.WaitingForConfirmation)TrainerProofKey(Key.Z);
            return;
        }
        if(_session.WildMenu is {} wild)
        {
            Inject(null);
            if(_route102ProofFrames%8!=0)return;
            var action=wild.Snapshot;
            TrainerProofKey(action.Phase=="Actions" && action.ActionSelection!=3
                ? action.ActionSelection<2?Key.Down:Key.Right:Key.Z);
            return;
        }
        if(menus.IsOpen)
        {
            Inject(null);
            if(_route102ProofFrames%12!=0)return;
            switch(_martProofStage002)
            {
                case 0:
                    if(menus.Page!="Mart")throw new InvalidOperationException("Expected source clerk BUY/SELL/QUIT.");
                    TrainerProofKey(Key.Z);
                    Capture("oldale-source-stock");
                    _martProofStage002=1;
                    return;
                case 1:
                    if(menus.Page!="Buy")throw new InvalidOperationException("Expected source purchase list.");
                    if(menus.Snapshot.Commerce!.Stock[menus.Snapshot.Selection].Item!=ItemId.Potion)
                    {TrainerProofKey(Key.Down);return;}
                    _martBeforePotion002=_session.GameState.Inventory.Count(ItemId.Potion);
                    _martBeforeMoney002=_session.GameState.Wallet.Money;
                    _martBeforeRandom002=_session.GameState.RandomState;
                    TrainerProofKey(Key.Z);
                    _martProofStage002=2;
                    return;
                case 2:
                    if(menus.Page!="Quantity")throw new InvalidOperationException("Expected original quantity picker.");
                    TrainerProofKey(Key.Z);
                    _martProofStage002=3;
                    return;
                case 3:
                    if(menus.Page!="Confirm")throw new InvalidOperationException("Expected original purchase confirmation.");
                    Capture("oldale-source-confirm");
                    TrainerProofKey(Key.Z);
                    _martProofStage002=4;
                    return;
                case 4:
                    if(menus.Page!="Notice" || _session.GameState.Inventory.Count(ItemId.Potion)!=_martBeforePotion002+1 ||
                        _session.GameState.Wallet.Money!=_martBeforeMoney002-200 ||
                        _session.GameState.RandomState!=_martBeforeRandom002)
                        throw new InvalidOperationException("Source purchase did not preserve quantity, price or RNG.");
                    TrainerProofKey(Key.Z);
                    _martProofStage002=5;
                    return;
                case 5:
                    TrainerProofKey(Key.X);
                    _martProofStage002=6;
                    return;
                case 6:
                    TrainerProofKey(Key.Z);
                    _martProofStage002=7;
                    return;
                case 7:
                    TrainerProofKey(Key.X);
                    _martProofStage002=8;
                    return;
            }
        }
        if(events.Snapshot.Dialogue is not null)
        {
            Inject(null);
            if(_route102ProofFrames%8==0)TrainerProofKey(Key.Z);
            return;
        }
        if(events.IsActive || events.RequiresNeutralInput || _session.Lifecycle?.InputLocked==true ||
            _session.WarpSnapshot.InputLocked || _session.WarpSnapshot.RequiresNeutralInput)
        {Inject(null);return;}
        if(view.Phase!="Idle")return;
        if(_martProofStage002==8)
        {
            Inject(null);
            if(_session.SaveBlockedReason is not null)return;
            TrainerProofKey(Key.F5);
            FinishOldaleMartProof002();
            return;
        }
        if(view.Map=="MAP_OLDALE_TOWN_MART" && view.X==1 && view.Y==5)
        {
            if(view.Facing!=Facing.Up){Inject(Facing.Up.ToString());return;}
            Inject(null);
            if(_route102ProofFrames%8==0)TrainerProofKey(Key.Z);
            return;
        }
        Facing? direction=view.Map switch
        {
            "MAP_LITTLEROOT_TOWN"=>view is {X:11,Y:0}?Facing.Up:StoryReplay066.Toward(_session,11,0),
            "MAP_ROUTE101"=>view is {X:10,Y:0}?Facing.Up:StoryReplay066.Toward(_session,10,0),
            "MAP_OLDALE_TOWN"=>StoryReplay066.Toward(_session,14,6),
            "MAP_OLDALE_TOWN_MART"=>StoryReplay066.Toward(_session,1,5),
            _=>throw new InvalidOperationException("Unexpected source shop approach map "+view.Map)
        };
        Inject(direction?.ToString());
    }

    private void FinishOldaleMartProof002()
    {
        if(_session.Snapshot.Map!="MAP_OLDALE_TOWN_MART")throw new InvalidOperationException("Expected original Mart interior.");
        Directory.CreateDirectory(_evidence!);
        using var file=System.IO.File.Open(Path.Combine(_evidence!,"mart-result.json"),FileMode.CreateNew);
        JsonSerializer.Serialize(file,new
        {
            Status="PASS_DIRECTED_NORMAL_CONTINUE_AND_SOURCE_CLERK",Mode=_route102ProofMode,
            SaveSha256=Convert.ToHexString(SHA256.HashData(System.IO.File.ReadAllBytes(SaveFile))),
            Fingerprint=PersistentFingerprint(_session),_session.GameState.PlayerIdentity,_session.GameState.RandomState,
            _session.WorldSnapshot.Position,_session.GameState.Wallet.Money,
            Inventory=_session.GameState.Inventory.StackSnapshot008(),
            CappedFps=Engine.MaxFps,Process=System.Environment.ProcessId
        },new JsonSerializerOptions{WriteIndented=true});
        GD.Print("SOURCE_MART002 PASS "+_route102ProofMode);
        _finishing=true;
        GetTree().Quit();
    }
}
#endif
