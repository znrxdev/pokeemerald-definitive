#if DEBUG
using System.Security.Cryptography;
using System.Text.Json;
using Emerald.Application;
using Emerald.Core;
using Godot;

public partial class TraversalHost
{
    private int _keyProofStage003, _keyProofWaterings003;
    private string? _keyProofResources003;
    private Sfc32State _keyProofRng003;
    private readonly List<object> _keyProofReceipts003=[];
    private readonly List<KeyItemFieldTransitionView002> _keyProofFades003=[];
    private readonly HashSet<string> _keyProofPhotos003=[];
    private string? _keyProofWateringGraphic003;

    private void KeyProofPhoto003(string name)
    {
        if(_keyProofPhotos003.Add(name))Capture(name);
    }

    private void DriveKeyItemProof003()
    {
        Inject(null);
        var events=_session.Events!;
        var menu=events.Menus001!;
        bool press=_route102ProofFrames%10==0;
        if(_route102ProofMode=="key-item-read")
        {
            if(_route102ProofFrames>=12 && _session.SaveBlockedReason is null)FinishKeyItemProof003(true);
            return;
        }
        if(_keyProofStage003==0)
        {
            if(_session.SaveBlockedReason is not null)return;
            if(_session.Snapshot is {Map:"MAP_ROUTE102",X:24,Y:3})
            {Inject("Right");return;}
            if(_session.Snapshot is {Map:"MAP_ROUTE102",X:25,Y:3,Facing:not Emerald.World.Facing.Up})
            {Inject("Up");return;}
            if(_session.GameState.Inventory.Count(ItemId.WailmerPail)!=1 ||
                _session.GameState.RegisteredKeyItem002 is not null ||
                _session.Snapshot is not {Map:"MAP_ROUTE102",X:25,Y:3})
                throw new InvalidOperationException("The explicit, private key-item fixture is not the expected legacy state.");
            _keyProofResources003=PlayerResourcesBerry002();
            _keyProofRng003=_session.GameState.RandomState;
            _keyProofStage003=1;
        }
        if(menu.Snapshot.KeyItemFieldTransition002 is {} fade)
        {
            _keyProofFades003.Add(fade);
            if(fade.Phase==KeyItemFieldPhase002.BagOut && fade.BackgroundFade==8)
                KeyProofPhoto003("key-use-bag-fade");
            if(fade.Phase==KeyItemFieldPhase002.RestoringField)
                KeyProofPhoto003("key-use-black-return");
            if(fade.Phase==KeyItemFieldPhase002.FieldIn && fade.BackgroundFade==8)
                KeyProofPhoto003("key-use-field-fade");
            return;
        }
        if(events.IsActive)
        {
            if(events.BerryWateringActive002 &&
                _campaignActorDefinitions[_avatar].GraphicsId.EndsWith("_WATERING",StringComparison.Ordinal))
            {
                _keyProofWateringGraphic003=_campaignActorDefinitions[_avatar].GraphicsId;
                KeyProofPhoto003("key-use-watering-"+_keyProofWaterings003);
            }
            if(press && events.CanConfirmDialogue && events.Snapshot.Dialogue is {} dialogue)
            {
                _keyProofReceipts003.Add(new{Stage=_keyProofStage003,dialogue.MessageId,dialogue.Page,
                    Plot=_session.BerryPlots002[1],Random=_session.GameState.RandomState});
                TrainerProofKey(Key.Z);
            }
            return;
        }
        if(!press)return;
        if(menu.IsOpen)
        {
            switch(menu.Page)
            {
                case "Pause":
                    TrainerProofKey(_keyProofStage003>=8?Key.X:
                        menu.Snapshot.Entries[menu.Snapshot.Selection]=="BAG"?Key.Z:Key.Down);
                    return;
                case "Bag":
                    if(menu.Snapshot.Pocket!=4){TrainerProofKey(Key.Right);return;}
                    if(_keyProofStage003==2 && _session.GameState.RegisteredKeyItem002==ItemId.WailmerPail)
                    {KeyProofPhoto003("key-registered-native-icon");_keyProofStage003=3;return;}
                    if(_keyProofStage003==3 && _session.GameState.RegisteredKeyItem002==(ItemId)0)
                    {KeyProofPhoto003("key-deselected-native-list");_keyProofStage003=4;return;}
                    if(_keyProofStage003==4 && _session.GameState.RegisteredKeyItem002==ItemId.WailmerPail)
                    {_keyProofStage003=5;return;}
                    if(_keyProofStage003>=8){TrainerProofKey(Key.X);return;}
                    int index=menu.Snapshot.Items.ToList().FindIndex(row=>row.Id==ItemId.WailmerPail);
                    TrainerProofKey(menu.Snapshot.Selection==index?Key.Z:menu.Snapshot.Selection<index?Key.Down:Key.Up);
                    return;
                case "BagAction":
                    if(_keyProofStage003==1)_keyProofStage003=2;
                    bool registration=_keyProofStage003 is 2 or 3 or 4;
                    if(registration)
                    {
                        string expected=_keyProofStage003==3?"DESELECT":"REGISTER";
                        if(menu.Snapshot.Entries[1]!=expected)throw new InvalidOperationException("Native key-item context diverged.");
                        KeyProofPhoto003("key-context-"+expected);
                    }
                    if(_keyProofStage003==5)KeyProofPhoto003("key-context-USE");
                    TrainerProofKey(menu.Snapshot.Selection==(registration?1:0)?Key.Z:Key.Right);
                    return;
                default:throw new InvalidOperationException("Unexpected key item UI "+menu.Page+" "+string.Join('|',menu.Snapshot.Details));
            }
        }
        if(_keyProofStage003==5 && _session.SaveBlockedReason is null)
        {
            if(_session.BerryPlots002[1].Watered!=1)throw new InvalidOperationException("Bag field callback did not water plot1.");
            _keyProofWaterings003=1;_keyProofStage003=6;
            // ProductControls maps the configured Select binding to Shift.
            TrainerProofKey(Key.Shift);
            return;
        }
        if(_keyProofStage003==6 && _session.SaveBlockedReason is null)
        {
            _keyProofWaterings003=2;_keyProofStage003=8;
            TrainerProofKey(Key.Enter);return;
        }
        if(_keyProofStage003>=8 && _session.SaveBlockedReason is null)
        {
            if(_session.GameState.RandomState!=_keyProofRng003 || PlayerResourcesBerry002()!=_keyProofResources003 ||
                _session.BerryPlots002[1].Watered!=1 || _session.GameState.RegisteredKeyItem002!=ItemId.WailmerPail ||
                events.MovementSignals.Count(row=>row.Kind=="StepStarted"&&row.Command=="walk_in_place_normal_up")!=22)
                throw new InvalidOperationException("The two uses changed unrelated resources, RNG or watering sequence.");
            TrainerProofKey(Key.F5);FinishKeyItemProof003(false);return;
        }
        if(_keyProofStage003<5)TrainerProofKey(Key.Enter);
    }

    private void FinishKeyItemProof003(bool read)
    {
        Directory.CreateDirectory(_evidence!);
        using var file=File.Open(Path.Combine(_evidence!,"key-item003-result.json"),FileMode.CreateNew);
        JsonSerializer.Serialize(file,new{
            Status="PASS_CONTROLLED_REGISTERED_ITEM_COMPONENT",ReadOnly=read,CappedFps=Engine.MaxFps,
            Setup="Private R16 legal post-Scott save plus its declared later pail; one controlled planted plot and clock anchor. No pail acquisition claim.",
            SaveSHA256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(SaveFile))),
            Fingerprint=PersistentFingerprint(_session),_session.GameState.PlayerIdentity,_session.GameState.RandomState,
            _session.GameState.RegisteredKeyItem002,Resources=PlayerResourcesBerry002(),
            World=_session.WorldSnapshot.Position,Plot=_session.BerryPlots002[1],ActorGraphic=_campaignActorDefinitions[_avatar].GraphicsId,
            WateringGraphic=_keyProofWateringGraphic003,Waterings=_keyProofWaterings003,
            WaterSteps=_session.Events!.MovementSignals.Count(row=>row.Kind=="StepStarted"&&row.Command=="walk_in_place_normal_up"),
            Receipts=_keyProofReceipts003,Fades=_keyProofFades003,Captures=_keyProofPhotos003,
            Process=System.Environment.ProcessId,AutonomousGameplay="NOT_TESTED"
        },new JsonSerializerOptions{WriteIndented=true});
        _finishing=true;GD.Print("KEY_ITEM003 PASS");GetTree().Quit();
    }
}
#endif
