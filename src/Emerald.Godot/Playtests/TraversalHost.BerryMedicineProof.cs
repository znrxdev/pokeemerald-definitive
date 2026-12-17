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
    private static readonly ItemId[] BagBerryProofItems=[ItemId.OranBerry,ItemId.SitrusBerry,ItemId.PechaBerry];
    private static readonly ItemId[] BattleBerryProofItems=[ItemId.PechaBerry,ItemId.OranBerry,ItemId.SitrusBerry];
    private int _bagBerryPhase,_bagBerryItem,_battleBerryRecorded;
    private bool _bagBerryAlternate;
    private string? _bagBerrySourceHash;
    private Sfc32State _bagBerryFieldRandom;
    private PartyPokemon? _bagBerryFieldBefore;
    private readonly List<object> _bagBerryReceipts=[];

    private void DriveBerryMedicineProof()
    {
        var events=_session.Events!;
        var menu=events.Menus!;
        bool press=_route102ProofFrames%12==0;
        Inject(null);
        if(_route102ProofMode=="berry-medicine-read")
        {
            if(_route102ProofFrames>=12 && _session.SaveBlockedReason is null)
                FinishBerryMedicineProof(read:true);
            return;
        }
        if(_bagBerryPhase==0)
        {
            if(_session.SaveBlockedReason is not null)return;
            _bagBerrySourceHash=ProfileProofSaveHash();
            foreach(var item in BagBerryProofItems)
                if(_session.GameState.Inventory.Count(item)!=0 || !_session.GameState.Inventory.TryAdd(item,2))
                    throw new InvalidOperationException("Unexpected controlled berry bag fixture.");
            PrepareBerryMedicineMember();
            _bagBerryFieldRandom=_session.GameState.RandomState;
            _bagBerryPhase=1;
        }
        if(_session.WildMenu is {} wild)
        {
            while(_battleBerryRecorded<Math.Min(3,wild.Results.Count))
            {
                var result=wild.Results[_battleBerryRecorded];
                var item=BattleBerryProofItems[_battleBerryRecorded];
                if(!result.Accepted || result.Turn?.PlayerItem is not {} use || use.Item!=item || !use.Active ||
                    use.StatusAfter!=PrimaryStatusCondition.None ||
                    use.HpAfter!=ExpectedBerryMedicineHp(item,use.HpBefore) ||
                    _session.GameState.Inventory.Count(item)!=0 ||
                    _session.Party.Active!.CurrentHp!=_session.WildBattle!.Battle.PlayerHp)
                    throw new InvalidOperationException("The source battle bag berry transaction diverged.");
                _bagBerryReceipts.Add(new{Context="Battle",Item=item,Use=use,Result=result,
                    Random=_session.GameState.RandomState,Member=_session.Party.Active});
                _battleBerryRecorded++;
            }
            if(_battleVisual.Busy)
            {
                if(_battleVisual.WaitingForConfirmation && press)TrainerProofKey(Key.Z);
                return;
            }
            if(!press)return;
            var battle=wild.Snapshot;
            if(_battleBerryRecorded==3)
            {
                TrainerProofKey(battle.Phase=="Actions" && battle.ActionSelection!=3
                    ?battle.ActionSelection<2?Key.Down:Key.Right:Key.Z);
                return;
            }
            switch(battle.Phase)
            {
                case "Actions":
                    TrainerProofKey(battle.ActionSelection==1?Key.Z:Key.Right);
                    break;
                case "Bag":
                    var bag=battle.BattleBag!;
                    if(bag.Pocket!=3){TrainerProofKey(Key.Right);return;}
                    if(bag.Page=="BattleBagAction")
                    {
                        if(!bag.Entries.SequenceEqual(new[]{"USE","CANCEL"}))
                            throw new InvalidOperationException("The native Battle bag omitted USE for a reviewed berry.");
                        string photo="berry-medicine-battle-"+BattleBerryProofItems[_battleBerryRecorded];
                        if(_berryProofFramesCaptured.Add(photo)){Capture(photo);return;}
                        TrainerProofKey(Key.Z);
                    }
                    else
                    {
                        int targetIndex=bag.Items.ToList().FindIndex(row=>row.Id==BattleBerryProofItems[_battleBerryRecorded]);
                        if(targetIndex<0)throw new InvalidOperationException("Expected berry missing from the owned bag.");
                        TrainerProofKey(bag.Selection==targetIndex?Key.Z:bag.Selection<targetIndex?Key.Down:Key.Up);
                    }
                    break;
                case "ItemTarget":TrainerProofKey(Key.Z);break;
                default:TrainerProofKey(Key.Z);break;
            }
            return;
        }
        if(_battleVisual.Busy)
        {
            if(_battleVisual.WaitingForConfirmation && press)TrainerProofKey(Key.Z);
            return;
        }
        if(_bagBerryPhase==4 && _battleBerryRecorded==3)
        {
            if(_session.SaveBlockedReason is not null)return;
            if(_session.LastWildResults.LastOrDefault()?.Outcome!=EncounterOutcome.Escaped)
                throw new InvalidOperationException("The medicine proof did not return through an actual escape.");
            TrainerProofKey(Key.F5);
            FinishBerryMedicineProof(read:false);
            return;
        }
        if(menu.IsOpen)
        {
            if(!press)return;
            var item=BagBerryProofItems[Math.Min(_bagBerryItem,2)];
            switch(menu.Page)
            {
                case "Pause":
                    if(_bagBerryPhase==3){TrainerProofKey(Key.X);return;}
                    TrainerProofKey(menu.Snapshot.Entries[menu.Snapshot.Selection]=="BAG"?Key.Z:Key.Down);
                    break;
                case "Bag":
                    if(_bagBerryItem==3){_bagBerryPhase=3;TrainerProofKey(Key.X);return;}
                    if(menu.Snapshot.Pocket!=3){TrainerProofKey(Key.Right);return;}
                    TrainerProofKey(menu.Snapshot.Items.ElementAtOrDefault(menu.Snapshot.Selection)?.Id==item?Key.Z:Key.Down);
                    break;
                case "BagAction":
                    _bagBerryFieldBefore=_session.Party.Active!;
                    string photo="berry-medicine-field-"+item;
                    if(_berryProofFramesCaptured.Add(photo)){Capture(photo);return;}
                    TrainerProofKey(Key.Z);
                    break;
                case "ItemTarget":TrainerProofKey(Key.Z);break;
                case "Notice":
                    var before=_bagBerryFieldBefore!;var after=_session.Party.Active!;
                    if(after.CurrentHp!=ExpectedBerryMedicineHp(item,before.CurrentHp) ||
                        after.Status!=(item==ItemId.PechaBerry?default:before.Status) ||
                        after.Personality!=before.Personality || after.OriginalTrainerId!=before.OriginalTrainerId ||
                        !after.Moves.SequenceEqual(before.Moves) || _session.GameState.Inventory.Count(item)!=1 ||
                        _session.GameState.RandomState!=_bagBerryFieldRandom)
                        throw new InvalidOperationException("Field berry medicine changed an unrelated owner.");
                    _bagBerryReceipts.Add(new{Context="Field",Item=item,Before=before,After=after,Random=_session.GameState.RandomState});
                    _bagBerryItem++;TrainerProofKey(Key.Z);
                    break;
                default:throw new InvalidOperationException("Unexpected source medicine UI: "+menu.Page);
            }
            return;
        }
        if(_bagBerryPhase<3)
        {
            if(press)TrainerProofKey(Key.Enter);
            return;
        }
        if(_bagBerryPhase==3)
        {
            if(_session.SaveBlockedReason is not null)return;
            PrepareBerryMedicineMember();
            _bagBerryPhase=4;
        }
        if(events.IsActive || events.RequiresNeutralInput || _session.WildRequiresNeutralInput ||
            _session.WarpSnapshot.InputLocked || _session.Lifecycle?.InputLocked==true)return;
        var view=_session.Snapshot;
        if(view.Map!="MAP_ROUTE101")throw new InvalidOperationException("The legal fixture origin should be Route 101.");
        int target=_bagBerryAlternate?15:14;
        if(view is {RemainingTicks:0,Y:12} && view.X==target)
        { _bagBerryAlternate=!_bagBerryAlternate;target=_bagBerryAlternate?15:14; }
        Inject(StoryReplay.Toward(_session,target,12)?.ToString());
    }

    private void PrepareBerryMedicineMember()
    {
        int slot=_session.Party.ActiveSlot;
        _session.Party.UpdateSlot(slot,member=>member with
        {
            CurrentHp=(ushort)(member.MaxHp-11),Status=new(PrimaryStatusCondition.Poison)
        });
    }

    private ushort ExpectedBerryMedicineHp(ItemId item,ushort hp)=>(ushort)Math.Min(_session.Party.Active!.MaxHp,
        hp+(item==ItemId.OranBerry?10:item==ItemId.SitrusBerry?Math.Max(1,_session.Party.Active.MaxHp/4):0));

    private void FinishBerryMedicineProof(bool read)
    {
        if(!read && BagBerryProofItems.Any(item=>_session.GameState.Inventory.Count(item)!=0))
            throw new InvalidOperationException("Berry counts did not commit exactly once per context.");
        Directory.CreateDirectory(_evidence!);
        using var file=File.Open(Path.Combine(_evidence!,"berry-medicine002-result.json"),FileMode.CreateNew);
        JsonSerializer.Serialize(file,new
        {
            Status="PASS_CONTROLLED_MEDICINE_COMPONENT",ReadOnly=read,CappedFps=Engine.MaxFps,
            Setup="Private legal C001 Continue plus two of each berry and two explicit HP/poison preparations; no acquisition claim.",
            SourceSHA256=_bagBerrySourceHash,SaveSHA256=ProfileProofSaveHash(),
            Fingerprint=PersistentFingerprint(_session),_session.GameState.PlayerIdentity,_session.GameState.RandomState,
            World=_session.WorldSnapshot.Position,Party=_session.Party.Snapshot(),
            Bag=_session.GameState.Inventory.StackSnapshot(),Receipts=_bagBerryReceipts,
            Encounters=_session.WildObservations,Result=_session.LastWildResults,
            Process=System.Environment.ProcessId,AutonomousGameplay="NOT_TESTED"
        },new JsonSerializerOptions{WriteIndented=true});
        _finishing=true;GD.Print("BERRY_MEDICINE002 PASS");GetTree().Quit();
    }
}
#endif
