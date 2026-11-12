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
    private static readonly ItemId[] BagBerryProofItems002=[ItemId.OranBerry,ItemId.SitrusBerry,ItemId.PechaBerry];
    private static readonly ItemId[] BattleBerryProofItems002=[ItemId.PechaBerry,ItemId.OranBerry,ItemId.SitrusBerry];
    private int _bagBerryPhase002,_bagBerryItem002,_battleBerryRecorded002;
    private bool _bagBerryAlternate002;
    private string? _bagBerrySourceHash002;
    private Sfc32State _bagBerryFieldRandom002;
    private PartyPokemon? _bagBerryFieldBefore002;
    private readonly List<object> _bagBerryReceipts002=[];

    private void DriveBerryMedicineProof002()
    {
        var events=_session.Events!;
        var menu=events.Menus001!;
        bool press=_route102ProofFrames%12==0;
        Inject(null);
        if(_route102ProofMode=="berry-medicine-read")
        {
            if(_route102ProofFrames>=12 && _session.SaveBlockedReason is null)
                FinishBerryMedicineProof002(read:true);
            return;
        }
        if(_bagBerryPhase002==0)
        {
            if(_session.SaveBlockedReason is not null)return;
            _bagBerrySourceHash002=ProfileProofSaveHash002();
            foreach(var item in BagBerryProofItems002)
                if(_session.GameState.Inventory.Count(item)!=0 || !_session.GameState.Inventory.TryAdd(item,2))
                    throw new InvalidOperationException("Unexpected controlled berry bag fixture.");
            PrepareBerryMedicineMember002();
            _bagBerryFieldRandom002=_session.GameState.RandomState;
            _bagBerryPhase002=1;
        }
        if(_session.WildMenu is {} wild)
        {
            while(_battleBerryRecorded002<Math.Min(3,wild.Results.Count))
            {
                var result=wild.Results[_battleBerryRecorded002];
                var item=BattleBerryProofItems002[_battleBerryRecorded002];
                if(!result.Accepted || result.Turn?.PlayerItem002 is not {} use || use.Item!=item || !use.Active ||
                    use.StatusAfter!=PrimaryStatusCondition.None ||
                    use.HpAfter!=ExpectedBerryMedicineHp002(item,use.HpBefore) ||
                    _session.GameState.Inventory.Count(item)!=0 ||
                    _session.Party.Active!.CurrentHp!=_session.WildBattle!.Battle.PlayerHp)
                    throw new InvalidOperationException("The source battle bag berry transaction diverged.");
                _bagBerryReceipts002.Add(new{Context="Battle",Item=item,Use=use,Result=result,
                    Random=_session.GameState.RandomState,Member=_session.Party.Active});
                _battleBerryRecorded002++;
            }
            if(_battleVisual003.Busy)
            {
                if(_battleVisual003.WaitingForConfirmation && press)TrainerProofKey(Key.Z);
                return;
            }
            if(!press)return;
            var battle=wild.Snapshot;
            if(_battleBerryRecorded002==3)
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
                    var bag=battle.Bag005!;
                    if(bag.Pocket!=3){TrainerProofKey(Key.Right);return;}
                    if(bag.Page=="BattleBagAction")
                    {
                        if(!bag.Entries.SequenceEqual(new[]{"USE","CANCEL"}))
                            throw new InvalidOperationException("The native Battle bag omitted USE for a reviewed berry.");
                        string photo="berry-medicine-battle-"+BattleBerryProofItems002[_battleBerryRecorded002];
                        if(_berryProofFramesCaptured002.Add(photo)){Capture(photo);return;}
                        TrainerProofKey(Key.Z);
                    }
                    else
                    {
                        int targetIndex=bag.Items.ToList().FindIndex(row=>row.Id==BattleBerryProofItems002[_battleBerryRecorded002]);
                        if(targetIndex<0)throw new InvalidOperationException("Expected berry missing from the owned bag.");
                        TrainerProofKey(bag.Selection==targetIndex?Key.Z:bag.Selection<targetIndex?Key.Down:Key.Up);
                    }
                    break;
                case "ItemTarget":TrainerProofKey(Key.Z);break;
                default:TrainerProofKey(Key.Z);break;
            }
            return;
        }
        if(_battleVisual003.Busy)
        {
            if(_battleVisual003.WaitingForConfirmation && press)TrainerProofKey(Key.Z);
            return;
        }
        if(_bagBerryPhase002==4 && _battleBerryRecorded002==3)
        {
            if(_session.SaveBlockedReason is not null)return;
            if(_session.LastWildResults.LastOrDefault()?.Outcome!=EncounterOutcome.Escaped)
                throw new InvalidOperationException("The medicine proof did not return through an actual escape.");
            TrainerProofKey(Key.F5);
            FinishBerryMedicineProof002(read:false);
            return;
        }
        if(menu.IsOpen)
        {
            if(!press)return;
            var item=BagBerryProofItems002[Math.Min(_bagBerryItem002,2)];
            switch(menu.Page)
            {
                case "Pause":
                    if(_bagBerryPhase002==3){TrainerProofKey(Key.X);return;}
                    TrainerProofKey(menu.Snapshot.Entries[menu.Snapshot.Selection]=="BAG"?Key.Z:Key.Down);
                    break;
                case "Bag":
                    if(_bagBerryItem002==3){_bagBerryPhase002=3;TrainerProofKey(Key.X);return;}
                    if(menu.Snapshot.Pocket!=3){TrainerProofKey(Key.Right);return;}
                    TrainerProofKey(menu.Snapshot.Items.ElementAtOrDefault(menu.Snapshot.Selection)?.Id==item?Key.Z:Key.Down);
                    break;
                case "BagAction":
                    _bagBerryFieldBefore002=_session.Party.Active!;
                    string photo="berry-medicine-field-"+item;
                    if(_berryProofFramesCaptured002.Add(photo)){Capture(photo);return;}
                    TrainerProofKey(Key.Z);
                    break;
                case "ItemTarget":TrainerProofKey(Key.Z);break;
                case "Notice":
                    var before=_bagBerryFieldBefore002!;var after=_session.Party.Active!;
                    if(after.CurrentHp!=ExpectedBerryMedicineHp002(item,before.CurrentHp) ||
                        after.Status!=(item==ItemId.PechaBerry?default:before.Status) ||
                        after.Personality!=before.Personality || after.OriginalTrainerId!=before.OriginalTrainerId ||
                        !after.Moves.SequenceEqual(before.Moves) || _session.GameState.Inventory.Count(item)!=1 ||
                        _session.GameState.RandomState!=_bagBerryFieldRandom002)
                        throw new InvalidOperationException("Field berry medicine changed an unrelated owner.");
                    _bagBerryReceipts002.Add(new{Context="Field",Item=item,Before=before,After=after,Random=_session.GameState.RandomState});
                    _bagBerryItem002++;TrainerProofKey(Key.Z);
                    break;
                default:throw new InvalidOperationException("Unexpected source medicine UI: "+menu.Page);
            }
            return;
        }
        if(_bagBerryPhase002<3)
        {
            if(press)TrainerProofKey(Key.Enter);
            return;
        }
        if(_bagBerryPhase002==3)
        {
            if(_session.SaveBlockedReason is not null)return;
            PrepareBerryMedicineMember002();
            _bagBerryPhase002=4;
        }
        if(events.IsActive || events.RequiresNeutralInput || _session.WildRequiresNeutralInput ||
            _session.WarpSnapshot.InputLocked || _session.Lifecycle?.InputLocked==true)return;
        var view=_session.Snapshot;
        if(view.Map!="MAP_ROUTE101")throw new InvalidOperationException("The legal fixture origin should be Route 101.");
        int target=_bagBerryAlternate002?15:14;
        if(view is {RemainingTicks:0,Y:12} && view.X==target)
        { _bagBerryAlternate002=!_bagBerryAlternate002;target=_bagBerryAlternate002?15:14; }
        Inject(StoryReplay066.Toward(_session,target,12)?.ToString());
    }

    private void PrepareBerryMedicineMember002()
    {
        int slot=_session.Party.ActiveSlot;
        _session.Party.UpdateSlot(slot,member=>member with
        {
            CurrentHp=(ushort)(member.MaxHp-11),Status=new(PrimaryStatusCondition.Poison)
        });
    }

    private ushort ExpectedBerryMedicineHp002(ItemId item,ushort hp)=>(ushort)Math.Min(_session.Party.Active!.MaxHp,
        hp+(item==ItemId.OranBerry?10:item==ItemId.SitrusBerry?Math.Max(1,_session.Party.Active.MaxHp/4):0));

    private void FinishBerryMedicineProof002(bool read)
    {
        if(!read && BagBerryProofItems002.Any(item=>_session.GameState.Inventory.Count(item)!=0))
            throw new InvalidOperationException("Berry counts did not commit exactly once per context.");
        Directory.CreateDirectory(_evidence!);
        using var file=File.Open(Path.Combine(_evidence!,"berry-medicine002-result.json"),FileMode.CreateNew);
        JsonSerializer.Serialize(file,new
        {
            Status="PASS_CONTROLLED_MEDICINE_COMPONENT",ReadOnly=read,CappedFps=Engine.MaxFps,
            Setup="Private legal C001 Continue plus two of each berry and two explicit HP/poison preparations; no acquisition claim.",
            SourceSHA256=_bagBerrySourceHash002,SaveSHA256=ProfileProofSaveHash002(),
            Fingerprint=PersistentFingerprint(_session),_session.GameState.PlayerIdentity,_session.GameState.RandomState,
            World=_session.WorldSnapshot.Position,Party=_session.Party.Snapshot(),
            Bag=_session.GameState.Inventory.StackSnapshot008(),Receipts=_bagBerryReceipts002,
            Encounters=_session.WildObservations,Result=_session.LastWildResults,
            Process=System.Environment.ProcessId,AutonomousGameplay="NOT_TESTED"
        },new JsonSerializerOptions{WriteIndented=true});
        _finishing=true;GD.Print("BERRY_MEDICINE002 PASS");GetTree().Quit();
    }
}
#endif
