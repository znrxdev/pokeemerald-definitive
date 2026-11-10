#if DEBUG
using Emerald.Application;
using Emerald.Core;
using Emerald.World;
using Godot;
using System.Security.Cryptography;
using System.Text.Json;

public partial class TraversalHost
{
    private int _berryProofStep002;
    private string? _berryProofWateringActor002;
    private int? _berryProofBagAt002;
    private int? _berryProofWaterAt002;
    private readonly HashSet<string> _berryProofFramesCaptured002=new(StringComparer.Ordinal);
    private static readonly int[] BerryProofPlotOrder002=[1,2,1,2];
    private static readonly ItemId[] BerryProofItems002=[(ItemId)516,ItemId.OranBerry];

    private void CaptureBerryProofOnce002(string label)
    {
        if(_berryProofFramesCaptured002.Add(label)) Capture(label);
    }

    private void DriveBerryPlotsProof002()
    {
        var events=_session.Events!;
        var view=_session.Snapshot;
        var menu=events.Menus001!;
        bool water=_route102ProofMode=="berry-water";
        if(_route102ProofMode=="berry-plots-read")
        {
            Inject(null);
            if(_session.SaveBlockedReason is null && _route102ProofFrames>=30) FinishBerryPlotsProof002(false,false);
            return;
        }
        if(_route102ProofFrames%600==0)
            GD.Print($"BERRY002_PROGRESS {view.Map} {view.X},{view.Y} step={_berryProofStep002} {events.Snapshot.Phase}");
        if(_battleVisual003.Busy)
        {
            Inject(null);
            if(_battleVisual003.WaitingForConfirmation) TrainerProofKey(Key.Z);
            return;
        }
        if(_session.WildMenu?.Snapshot is {} wild)
        {
            Inject(null);
            if(_route102ProofFrames%8==0)
                TrainerProofKey(wild.Phase=="Actions" && wild.ActionSelection!=3?wild.ActionSelection<2?Key.Down:Key.Right:Key.Z);
            return;
        }
        if(_trainerMenu?.Snapshot is not null)
            throw new InvalidOperationException("The directed berry proof needs a legal route around the unchallenged trainer.");
        if(events.BerryWateringActive002 && _campaignActorDefinitions[_avatar].GraphicsId.EndsWith("_WATERING",StringComparison.Ordinal))
        {
            _berryProofWateringActor002=_campaignActorDefinitions[_avatar].GraphicsId;
            _berryProofWaterAt002??=_route102ProofFrames;
            if(_route102ProofFrames-_berryProofWaterAt002>=12)
                CaptureBerryProofOnce002("berry-watering-source-avatar");
        }
        if(_session.ActiveBerryPlots002().Any(plot=>plot.Visual.EffectTick is >=8 and <48))
            CaptureBerryProofOnce002("berry-plant-source-sparkle");
        if(menu.IsOpen)
        {
            Inject(null);
            if(menu.Page!="BerryPlantBag002" || menu.Snapshot.Pocket!=3)
                throw new InvalidOperationException("Expected the original restricted BERRIES selector.");
            _berryProofBagAt002??=_route102ProofFrames;
            if(_route102ProofFrames-_berryProofBagAt002<32) return;
            CaptureBerryProofOnce002("berry-plant-source-bag");
            if(_route102ProofFrames-_berryProofBagAt002<40) return;
            if(_route102ProofFrames%8!=0) return;
            ItemId expected=BerryProofItems002[(_berryProofStep002-1)%2];
            if(menu.Snapshot.Items.ElementAtOrDefault(menu.Snapshot.Selection)?.Id==expected) TrainerProofKey(Key.Z);
            else TrainerProofKey(Key.Down);
            return;
        }
        if(events.Choice is {} choice)
        {
            Inject(null);
            if(_route102ProofFrames%8==0) TrainerProofKey(choice.Yes?Key.Z:Key.Up);
            return;
        }
        if(events.Snapshot.Dialogue is {} dialogue)
        {
            Inject(null);
            if(dialogue.MessageId=="BerryTree_Text_PickedTheBerry" && dialogue.TextComplete)
                CaptureBerryProofOnce002("berry-harvest-source-message");
            if(_route102ProofFrames%8==0) TrainerProofKey(Key.Z);
            return;
        }
        if(events.IsActive || events.RequiresNeutralInput || _session.WildRequiresNeutralInput ||
            _session.Lifecycle?.InputLocked==true || _session.WarpSnapshot.InputLocked)
        {
            Inject(null);
            return;
        }
        if(view.Map=="MAP_PETALBURG_CITY")
        {
            Inject(view is {X:29,Y:16}?Facing.Right.ToString():StoryReplay066.Toward(_session,29,16)?.ToString());
            return;
        }
        if(view.Map!="MAP_ROUTE102") throw new InvalidOperationException("Unexpected map for berry proof: "+view.Map);
        if(_berryProofStep002==(water?1:4))
        {
            Inject(null);
            if(_session.SaveBlockedReason is null &&
                (water || _berryProofFramesCaptured002.Contains("berry-plant-source-sparkle")))
                FinishBerryPlotsProof002(true,water);
            return;
        }
        int plotId=water?2:BerryProofPlotOrder002[_berryProofStep002];
        int x=plotId==1?25:24;
        if(view.X!=x || view.Y!=3)
        {
            Inject(StoryReplay066.Toward(_session,x,3)?.ToString());
            return;
        }
        if(view.RemainingTicks>0) {Inject(null);return;}
        if(view.Facing!=Facing.Up) {Inject(Facing.Up.ToString());return;}
        Inject(null);
        if(_berryProofStep002==0 && !water)
        {
            CaptureBerryProofOnce002("berry-ripe-source-pair");
            if(_route102ProofFrames%8!=0) return;
        }
        var tree=_session.BerryPlots002[plotId];
        if(water?tree.Stage!=BerryStage002.Planted:
            _berryProofStep002<2?tree.Stage!=BerryStage002.Ripe:tree.Stage!=BerryStage002.Empty)
            throw new InvalidOperationException("Unexpected original plot stage: "+tree.Stage);
        _berryProofStep002++;
        TrainerProofKey(Key.Z);
    }

    private void FinishBerryPlotsProof002(bool save,bool water)
    {
        var plots=_session.BerryPlots002;
        var bag=_session.GameState.Inventory;
        if(_session.Snapshot.Map!="MAP_ROUTE102" || plots[1].Stage!=BerryStage002.Planted || plots[1].Berry!=3 ||
            plots[2].Stage!=BerryStage002.Planted || plots[2].Berry!=7 ||
            bag.Count(BerryProofItems002[0])!=1 || bag.Count(BerryProofItems002[1])!=1 ||
            bag.Count(ItemId.WailmerPail)!=(water?1:0) || plots[2].Watered!=(water?1:0))
            throw new InvalidOperationException("Berry plot ownership, inventory or watering failed.");
        if(save) TrainerProofKey(Key.F5);
        if(water && !_berryProofFramesCaptured002.Contains("berry-watering-source-avatar"))
            throw new InvalidOperationException("Original watering avatar was never presented.");
        Directory.CreateDirectory(_evidence!);
        using(var file=System.IO.File.Open(Path.Combine(_evidence!,"berry-plots.json"),FileMode.CreateNew))
            JsonSerializer.Serialize(file,new{Status="PASS_DIRECTED_BERRY_PLOTS",Mode=_route102ProofMode,
                Process=System.Environment.ProcessId,CappedFps=Engine.MaxFps,
                SaveSha256=Convert.ToHexString(SHA256.HashData(System.IO.File.ReadAllBytes(SaveFile))),
                Fingerprint=PersistentFingerprint(_session),_session.GameState.PlayerIdentity,_session.GameState.RandomState,
                Plots=new[]{plots[1],plots[2]},Bag=bag.StackSnapshot008(),_session.PlayerGender,
                ActorGraphic=_campaignActorDefinitions[_avatar].GraphicsId,Captures=_berryProofFramesCaptured002.ToArray(),
                WateringGraphic=_berryProofWateringActor002,Clock=_session.Events!.ClockState.Capture002(),
                WaterSteps=_session.Events!.MovementSignals.Count(s=>s.Kind=="StepStarted"&&s.Command=="walk_in_place_normal_up"),
                GameplayAutonomy="NOT_TESTED"},new JsonSerializerOptions{WriteIndented=true});
        Capture("berry-plots-settled");_finishing=true;
        GD.Print("BERRY_PLOTS002 PASS "+_route102ProofMode);GetTree().Quit();
    }
}
#endif
