#if DEBUG
using System.Text.Json;
using Emerald.Application;
using Emerald.Core;
using Godot;

public partial class TraversalHost
{
    private static readonly ItemId[] FieldProofItems=[ItemId.EscapeRope,ItemId.XAttack,ItemId.XDefense,ItemId.XSpeed];
    private int _fieldProofStage,_fieldProofItem;
    private Sfc32State _fieldProofRandom;

    private void DriveFieldItemsProof()
    {
        var menu=_session.Events!.Menus!;
        if(_fieldProofStage==0)
        {
            if(_session.SaveBlockedReason is not null)return;
            foreach(var fixture in FieldProofItems)
                if(_session.GameState.Inventory.Count(fixture)!=0 || !_session.GameState.Inventory.TryAdd(fixture,1))
                    throw new InvalidOperationException("Controlled field item setup changed.");
            _fieldProofRandom=_session.GameState.RandomState;
            TrainerProofKey(Key.Enter);_fieldProofStage=1;return;
        }
        Inject(null);
        if(_route102ProofFrames%12!=0)return;
        if(_fieldProofStage==7)
        {
            if(menu.IsOpen || _session.SaveBlockedReason is not null)return;
            if(_session.GameState.RandomState!=_fieldProofRandom ||
                FieldProofItems.Any(item=>_session.GameState.Inventory.Count(item)!=1))
                throw new InvalidOperationException("A rejected field use changed items or RNG.");
            Directory.CreateDirectory(_evidence!);
            using var file=System.IO.File.Open(Path.Combine(_evidence!,"field-items-result.json"),FileMode.CreateNew);
            JsonSerializer.Serialize(file,new{Status="PASS_CONTROLLED_FIELD_ITEM_RUNTIME",Setup="Private legal Continue plus four explicit item fixtures; acquisition not certified.",
                Items=FieldProofItems,_session.GameState.RandomState,_session.GameState.PlayerIdentity,
                _session.WorldSnapshot.Position,CappedFps=Engine.MaxFps},new JsonSerializerOptions{WriteIndented=true});
            _finishing=true;GD.Print("FIELD_ITEMS002 PASS");GetTree().Quit();return;
        }
        var item=FieldProofItems[Math.Min(_fieldProofItem,FieldProofItems.Length-1)];
        switch(_fieldProofStage)
        {
            case 1:
                if(menu.Snapshot.Entries[menu.Snapshot.Selection]!="BAG"){TrainerProofKey(Key.Down);return;}
                TrainerProofKey(Key.Z);_fieldProofStage=2;break;
            case 2:
                if(menu.Page!="Bag")throw new InvalidOperationException("Expected source bag.");
                if(menu.Snapshot.Pocket!=(item==ItemId.EscapeRope?4:0)){TrainerProofKey(Key.Left);return;}
                if(menu.Snapshot.Selection>=menu.Snapshot.Items.Count || menu.Snapshot.Items[menu.Snapshot.Selection].Id!=item)
                {TrainerProofKey(Key.Down);return;}
                TrainerProofKey(Key.Z);_fieldProofStage=3;break;
            case 3:
                if(menu.Page!="BagAction")throw new InvalidOperationException("Expected source item context.");
                TrainerProofKey(Key.Z);_fieldProofStage=4;break;
            case 4:
                if(menu.Page!="Notice" || menu.Snapshot.FullFieldNotice is null)
                    throw new InvalidOperationException("Field item opened the wrong UI.");
                if(!menu.Snapshot.Details[0].EndsWith("everything!",StringComparison.Ordinal))return;
                if(menu.Snapshot.Details[0].Split('\n').Length!=2)throw new InvalidOperationException("Source message escaped its two-line window.");
                Capture("field-item-"+item);
                _fieldProofStage=9;break; // Capture completes after the next rendered frame.
            case 9:
                TrainerProofKey(Key.Z);_fieldProofItem++;
                _fieldProofStage=_fieldProofItem<FieldProofItems.Length?2:5;break;
            case 5:TrainerProofKey(Key.X);_fieldProofStage=6;break;
            case 6:TrainerProofKey(Key.X);_fieldProofStage=7;break;
        }
    }
}
#endif
