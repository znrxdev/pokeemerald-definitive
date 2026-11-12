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
    private int _petalburgProofStage002,_petalburgShopStage002,_petalburgBagStage002;
    private bool _petalburgHealRequested002,_petalburgShopCaptured002;
    private uint _petalburgPurchaseMoney002;
    private ushort _petalburgPurchaseCount002;
    private Sfc32State _petalburgPurchaseRandom002;

    private void DrivePetalburgProof002()
    {
        var events=_session.Events!;
        var menu=events.Menus001!;
        var view=_session.Snapshot;
        if(_route102ProofFrames%600==0)GD.Print($"PETALBURG002_PROGRESS {view.Map} {view.X},{view.Y} stage={_petalburgProofStage002} shop={_petalburgShopStage002} {_session.SaveBlockedReason}");
        if(_route102ProofMode=="petalburg-read")
        {if(_session.SaveBlockedReason is null)FinishPetalburgProof002();return;}
        if(_battleVisual003.Busy)
        {Inject(null);if(_battleVisual003.WaitingForConfirmation)TrainerProofKey(Key.Z);return;}
        if(_trainerMenu?.Snapshot is {} trainer)
        {
            Inject(null);if(_route102ProofFrames%8!=0)return;
            if(trainer.Phase=="ProgressionGap")throw new InvalidOperationException(trainer.Message);
            if(trainer.Phase=="Moves")
            {
                int desired=Enumerable.Range(0,trainer.Moves.Count).OrderByDescending(i=>
                {
                    var data=MoveCatalog.Get(trainer.Moves[i].Id);
                    return trainer.Moves[i].Pp==0 || data.Category==MoveCategory.Status?0:
                        data.Power*TypeEffectiveness.Multiplier(data.Type,SpeciesCatalog.Get(trainer.Opponent!.Value).Types);
                }).First();
                if(trainer.MoveSelection!=desired)
                {
                    var command=BattleMenuGrid001.Toward(trainer.MoveSelection,desired);
                    TrainerProofKey(command switch
                    {
                        CampaignBattleCommand.Up=>Key.Up,CampaignBattleCommand.Down=>Key.Down,
                        CampaignBattleCommand.Left=>Key.Left,CampaignBattleCommand.Right=>Key.Right,
                        _=>throw new InvalidOperationException("The move cursor already reached its target.")
                    });return;
                }
            }
            TrainerProofKey(Key.Z);return;
        }
        if(_session.WildMenu is {} wild)
        {
            Inject(null);if(_route102ProofFrames%8!=0)return;
            var battle=wild.Snapshot;
            Key key=battle.Phase=="Actions"&&battle.ActionSelection!=3
                ?battle.ActionSelection<2?Key.Down:Key.Right:Key.Z;
            TrainerProofKey(key);return;
        }
        if(menu.IsOpen)
        {
            Inject(null);if(_route102ProofFrames%12!=0)return;
            if(_petalburgProofStage002==2){DrivePetalburgShop002(menu);return;}
            if(_petalburgProofStage002==3){DrivePurchasedRepel002(menu);return;}
            throw new InvalidOperationException("Unexpected source menu in Petalburg visit.");
        }
        if(events.Choice is {} choice)
        {
            Inject(null);
            if(_route102ProofFrames%8==0)
            {
                if(!choice.Yes)TrainerProofKey(Key.Up);
                else
                {
                    if(events.Snapshot.EventId?.EndsWith("_EventScript_Nurse",StringComparison.Ordinal)==true)
                        _petalburgHealRequested002=true;
                    TrainerProofKey(Key.Z);
                }
            }
            return;
        }
        if(events.Snapshot.Dialogue is not null)
        {Inject(null);if(_route102ProofFrames%8==0)TrainerProofKey(Key.Z);return;}
        if(events.IsActive || events.RequiresNeutralInput || _session.Lifecycle?.InputLocked==true ||
            _session.WarpSnapshot.InputLocked || _session.WarpSnapshot.RequiresNeutralInput || _session.RecoveryOwnsInput || _session.WildRequiresNeutralInput)
        {Inject(null);return;}
        if(view.Phase!="Idle")return;
        if(_petalburgProofStage002==0 && view.Map=="MAP_PETALBURG_CITY_POKEMON_CENTER_1F" && _petalburgHealRequested002)
        {
            if(_session.Respawn!="HEAL_LOCATION_PETALBURG_CITY" || _session.Party.Slots.OfType<PartyPokemon>().Any(p=>p.CurrentHp!=p.MaxHp || p.Moves.Any(m=>m.CurrentPp!=m.MaxPp)))
                throw new InvalidOperationException("The shared Petalburg nurse did not complete healing.");
            Capture("petalburg-source-healed");_petalburgProofStage002=1;return;
        }
        if(_petalburgProofStage002==1 && view.Map=="MAP_PETALBURG_CITY")_petalburgProofStage002=2;
        if(_petalburgProofStage002==2 && _petalburgShopStage002==8)
        {TrainerProofKey(Key.Enter);_petalburgProofStage002=3;return;}
        if(_petalburgProofStage002==3 && _petalburgBagStage002==7)
        {
            Inject(null);if(_session.SaveBlockedReason is not null)return;
            if(OS.GetCmdlineUserArgs().Contains("--continue-wally002"))
            {
                TrainerProofKey(Key.F5);
                using var snapshot=System.IO.File.Open(Path.Combine(_evidence!,"legal-services-before-wally-save.json"),FileMode.CreateNew);
                snapshot.Write(System.IO.File.ReadAllBytes(SaveFile));
                GD.Print("PETALBURG002_LEGAL_SERVICES_CONTINUING_WALLY");
                _route102ProofMode="wally";
                return;
            }
            TrainerProofKey(Key.F5);FinishPetalburgProof002();return;
        }
        bool center=_petalburgProofStage002<=1;
        if(center && view.Map=="MAP_PETALBURG_CITY_POKEMON_CENTER_1F" && _petalburgProofStage002==0 && view is{X:7,Y:4})
        {InteractPetalburgProof002(Facing.Up);return;}
        if(!center && view.Map=="MAP_PETALBURG_CITY_MART" && view is{X:1,Y:5})
        {InteractPetalburgProof002(Facing.Up);return;}
        Facing? direction=view.Map switch
        {
            "MAP_LITTLEROOT_TOWN"=>view is{X:11,Y:0}?Facing.Up:StoryReplay066.Toward(_session,11,0),
            "MAP_ROUTE101"=>view is{X:10,Y:0}?Facing.Up:StoryReplay066.Toward(_session,10,0),
            "MAP_OLDALE_TOWN"=>view is{X:0,Y:10}?Facing.Left:StoryReplay066.Toward(_session,0,10),
            "MAP_ROUTE102"=>view is{X:0,Y:6}?Facing.Left:StoryReplay066.Toward(_session,0,6),
            "MAP_PETALBURG_CITY"=>StoryReplay066.Toward(_session,center?20:25,center?16:12),
            "MAP_PETALBURG_CITY_POKEMON_CENTER_1F"=>StoryReplay066.Toward(_session,7,_petalburgProofStage002==0?4:8),
            "MAP_PETALBURG_CITY_MART"=>StoryReplay066.Toward(_session,1,5),
            _=>throw new InvalidOperationException("Unexpected Petalburg visit map "+view.Map)
        };
        Inject(direction?.ToString());
    }

    private void InteractPetalburgProof002(Facing facing)
    {
        if(_session.Snapshot.Facing!=facing){Inject(facing.ToString());return;}
        Inject(null);if(_route102ProofFrames%8==0)TrainerProofKey(Key.Z);
    }

    private void DrivePetalburgShop002(CampaignMenuSession001 menu, ItemId item = ItemId.Repel, uint price = 400)
    {
        switch(_petalburgShopStage002)
        {
            case 0:
                if(menu.Page!="Mart")throw new InvalidOperationException("Expected shared source clerk.");
                TrainerProofKey(Key.Z);_petalburgShopStage002=1;break;
            case 1:
                if(menu.Page!="Buy")throw new InvalidOperationException("Expected Petalburg stock.");
                if(!_petalburgShopCaptured002){Capture("petalburg-source-stock");_petalburgShopCaptured002=true;return;}
                if(menu.Snapshot.Commerce!.Stock[menu.Snapshot.Selection].Item!=item){TrainerProofKey(Key.Down);return;}
                _petalburgPurchaseMoney002=_session.GameState.Wallet.Money;
                _petalburgPurchaseCount002=_session.GameState.Inventory.Count(item);
                _petalburgPurchaseRandom002=_session.GameState.RandomState;
                TrainerProofKey(Key.Z);_petalburgShopStage002=2;break;
            case 2:TrainerProofKey(Key.Z);_petalburgShopStage002=3;break;
            case 3:
                if(menu.Page!="Confirm")throw new InvalidOperationException("Expected purchase confirmation.");
                TrainerProofKey(Key.Z);_petalburgShopStage002=4;break;
            case 4:
                if(menu.Page!="Notice" || _session.GameState.Wallet.Money!=_petalburgPurchaseMoney002-price ||
                    _session.GameState.Inventory.Count(item)!=_petalburgPurchaseCount002+1 ||
                    _session.GameState.RandomState!=_petalburgPurchaseRandom002)
                    throw new InvalidOperationException("The shared purchase did not preserve source price, quantity and RNG.");
                TrainerProofKey(Key.Z);_petalburgShopStage002=5;break;
            case 5:TrainerProofKey(Key.X);_petalburgShopStage002=6;break;
            case 6:TrainerProofKey(Key.Z);_petalburgShopStage002=7;break;
            case 7:TrainerProofKey(Key.X);_petalburgShopStage002=8;break;
        }
    }

    private void DrivePurchasedRepel002(CampaignMenuSession001 menu)
    {
        switch(_petalburgBagStage002)
        {
            case 0:
                if(menu.Snapshot.Entries[menu.Snapshot.Selection]!="BAG"){TrainerProofKey(Key.Down);return;}
                TrainerProofKey(Key.Z);_petalburgBagStage002=1;break;
            case 1:
                if(menu.Page!="Bag")throw new InvalidOperationException("Expected shared source bag.");
                if(menu.Snapshot.Pocket!=0){TrainerProofKey(Key.Right);return;}
                if(menu.Snapshot.Selection>=menu.Snapshot.Items.Count || menu.Snapshot.Items[menu.Snapshot.Selection].Id!=ItemId.Repel)
                {TrainerProofKey(Key.Down);return;}
                TrainerProofKey(Key.Z);_petalburgBagStage002=2;break;
            case 2:TrainerProofKey(Key.Z);_petalburgBagStage002=3;break;
            case 3:
                if(menu.Page!="Notice")return;
                if(_session.WorldSnapshot.Vars.GetValueOrDefault("VAR_REPEL_STEP_COUNT")!=100 ||
                    _session.GameState.Inventory.Count(ItemId.Repel)!=_petalburgPurchaseCount002)
                    throw new InvalidOperationException("The purchased source Repel did not run its field task.");
                Capture("petalburg-purchased-repel");_petalburgBagStage002=4;break;
            case 4:TrainerProofKey(Key.Z);_petalburgBagStage002=5;break;
            case 5:TrainerProofKey(Key.X);_petalburgBagStage002=6;break;
            case 6:TrainerProofKey(Key.X);_petalburgBagStage002=7;break;
        }
    }

    private void FinishPetalburgProof002()
    {
        if(_session.Snapshot.Map!="MAP_PETALBURG_CITY_MART" || _session.Respawn!="HEAL_LOCATION_PETALBURG_CITY" ||
            !_session.WorldSnapshot.Flags.Contains("FLAG_VISITED_PETALBURG_CITY"))throw new InvalidOperationException("Missing actual Petalburg visit.");
        Directory.CreateDirectory(_evidence!);
        using var file=System.IO.File.Open(Path.Combine(_evidence!,"petalburg-result.json"),FileMode.CreateNew);
        JsonSerializer.Serialize(file,new{Status="PASS_DIRECTED_NORMAL_CONTINUE_AND_PETALBURG_SERVICES",Mode=_route102ProofMode,
            Setup="Private copy of verified legal Calvin victory. No injected party, position, flags, items, RNG or battle results.",
            SaveSha256=Convert.ToHexString(SHA256.HashData(System.IO.File.ReadAllBytes(SaveFile))),
            Fingerprint=PersistentFingerprint(_session),_session.GameState.PlayerIdentity,_session.GameState.RandomState,
            _session.WorldSnapshot.Position,_session.Respawn,Inventory=_session.GameState.Inventory.StackSnapshot008(),
            RemainingRepel=_session.WorldSnapshot.Vars.GetValueOrDefault("VAR_REPEL_STEP_COUNT"),
            Money=_session.GameState.Wallet.Money,Party=_session.CaptureGameSave().Party,CappedFps=Engine.MaxFps,Process=System.Environment.ProcessId},
            new JsonSerializerOptions{WriteIndented=true});
        _finishing=true;GD.Print("PETALBURG002 PASS "+_route102ProofMode);GetTree().Quit();
    }
}
#endif
