using Godot;
using Emerald.Application;
using Emerald.World;
using System.Text.Json;
using System.Security.Cryptography;

public partial class TraversalHost
{
    private bool WorldFixProof001=>_evidence is not null&&OS.GetCmdlineUserArgs().Contains("--world-fixes-proof001");
    private bool _worldFixCapturePending;
    private readonly HashSet<string> _worldFixCaptured=[];
    private readonly List<object> _worldFixObservations=[];
    private long _worldFixObservedTick=-1;
    private string? _worldFixMode;
    private int _worldFixStage;
    private bool _worldFixLatched,_worldFixEnding;
    private long _worldFixLatchTick;

    private void ObserveWorldFixes001()
    {
        if(!WorldFixProof001||!_normalCampaign)return;
        var s=_session.Snapshot;
        if(_worldFixObservedTick==s.Tick)return;_worldFixObservedTick=s.Tick;
        var clock=_session.Events?.Clock.Snapshot;
        if(clock is not null)CaptureWorldFix001("clock-"+clock.Phase.ToLowerInvariant());
        foreach(var door in _session.Events?.Doors?.Poses??[])
            CaptureWorldFix001("door-"+(door.Opening?"open":"close")+"-"+door.FrameOffset);
        var mother=_npcs.FirstOrDefault(n=>n.Key.StartsWith(s.Map+":",StringComparison.Ordinal)
            &&_campaignActorDefinitions.TryGetValue(n.Value,out var d)&&d.GraphicsId=="OBJ_EVENT_GFX_MOM").Value;
        if(mother is not null&&mother.Visible&&Math.Abs(mother.Position.X-_avatar.Position.X)<12
            &&mother.Position.Y>_avatar.Position.Y&&mother.Position.Y-_avatar.Position.Y<24)
            CaptureWorldFix001("mother-in-front");
        if(_worldFixObservations.Count<3000)
            _worldFixObservations.Add(new{Tick=s.Tick,s.Map,s.X,s.Y,s.Phase,s.StepId,Frame=(int)(_avatar.RegionRect.Position.X/16),_avatar.FlipH,Feet=new[]{_avatar.Position.X,_avatar.Position.Y},Held=HeldDirection(),ActorYSort=_actorLayer.YSortEnabled,ActorParentShared=_npcs.Values.All(n=>n.GetParent()==_avatar.GetParent()),Clock=clock,SceneDarkness=_session.Events?.SceneDarkness,Door=_session.Events?.Doors?.Poses,Window=Size,WorldDisplay=_picture.GetGlobalRect()});
    }
    private async void CaptureWorldFix001(string label)
    {
        if(!WorldFixProof001||!_worldFixCaptured.Add(label))return;
        _worldFixCapturePending=true;
        try
        {
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            Directory.CreateDirectory(_evidence!);
            using var world=_viewport.GetTexture().GetImage();world.SavePng(Path.Combine(_evidence!,"world-fix-"+label+"-view.png"));
            using var window=GetViewport().GetTexture().GetImage();window.SavePng(Path.Combine(_evidence!,"world-fix-"+label+"-window.png"));
        }
        finally{_worldFixCapturePending=false;}
    }
    private void WriteWorldFixes001()
    {
        if(!WorldFixProof001)return;
        Directory.CreateDirectory(_evidence!);
        var drawn=_picture.GetGlobalRect().Size;
        System.IO.File.WriteAllText(Path.Combine(_evidence!,"world-fixes-observations.json"),JsonSerializer.Serialize(new{Kind="DIRECTED_UI_RUNTIME_NOT_AUTONOMOUS",Captured=_worldFixCaptured,ActorParentShared=_npcs.Values.All(n=>n.GetParent()==_avatar.GetParent()),YSort=_actorLayer.YSortEnabled,ViewFitsWindow=new[]{drawn.X,drawn.Y},LogicalViewport=new[]{_viewport.Size.X,_viewport.Size.Y},Observations=_worldFixObservations},new JsonSerializerOptions{WriteIndented=true}));
    }
    private void DriveWorldFixes001(long tick)
    {
        _worldFixMode??=OS.GetCmdlineUserArgs().FirstOrDefault(a=>a.StartsWith("--world-fixes-validation="))?.Split('=',2)[1];
        if(_worldFixMode is null||_worldFixEnding)return;
        if(!WorldFixProof001||!_normalCampaign)throw new InvalidOperationException("World proof requires normal UI and private evidence.");
        if(tick>25000)throw new InvalidOperationException("World proof budget: "+JsonSerializer.Serialize(_session.Snapshot));
        if(_worldFixMode!="walk")throw new ArgumentException("Unknown world proof mode.");
        var s=_session.Snapshot;
        if(_session.Events!.IsActive)
        {if(!_worldFixLatched)Inject(null);if(tick%6==0)TrainerProofKey(Key.Z);return;}
        if(_session.WildMenu is not null)throw new InvalidOperationException("Unexpected encounter on verified ordinary path.");
        if(_session.WarpSnapshot.InputLocked||_session.Lifecycle?.InputLocked==true)return;
        if(_session.Events.RequiresNeutralInput||_session.WarpSnapshot.RequiresNeutralInput)
        {if(_worldFixLatched)throw new InvalidOperationException("Held W was gated at an ordinary connection.");Inject(null);return;}
        if(_worldFixStage==0)
        {
            if(s.Map=="MAP_LITTLEROOT_TOWN_PROFESSOR_BIRCHS_LAB")
            {Inject(StoryReplay066.Toward(_session,6,12)?.ToString());return;}
            if(s.Map!="MAP_LITTLEROOT_TOWN")throw new InvalidOperationException("Expected authentic lab-to-town continuation.");
            _worldFixStage=1;
        }
        if(_worldFixStage==1)
        {
            if(s.X!=2||s.Y!=15||s.Phase!="Idle"){Inject(StoryReplay066.Toward(_session,2,15)?.ToString());return;}
            Inject(null);CaptureWorldFix001("lab-and-original-border");_worldFixStage=5;return;
        }
        if(_worldFixStage==5)
        {
            if(s.X!=2||s.Y!=17||s.Phase!="Idle"){Inject(StoryReplay066.Toward(_session,2,17)?.ToString());return;}
            Inject(null);_worldFixStage=6;return;
        }
        if(_worldFixStage==6)
        {
            if(s.X!=2||s.Y!=15||s.Phase!="Idle"){Inject(StoryReplay066.Toward(_session,2,15)?.ToString());return;}
            Inject(null);_worldFixStage=2;return;
        }
        if(_worldFixStage==2)
        {
            if(s.X!=11||s.Y!=1||s.Phase!="Idle"){Inject(StoryReplay066.Toward(_session,11,1)?.ToString());return;}
            Inject(null);_worldFixStage=3;
        }
        if(_worldFixStage==3)
        {
            if(!_worldFixLatched)
            {
                _worldFixLatched=true;_worldFixLatchTick=tick;
                Input.ParseInputEvent(new InputEventKey{PhysicalKeycode=Key.W,Keycode=Key.W,Pressed=true});Input.FlushBufferedEvents();
            }
            if(tick-_worldFixLatchTick>200)throw new InvalidOperationException("Continuous physical W did not cross the map.");
            if(s.Map=="MAP_ROUTE101"&&s.Y<=18&&s.Phase=="Idle")
            {
                CaptureWorldFix001("held-w-after-connection");
                Input.ParseInputEvent(new InputEventKey{PhysicalKeycode=Key.W,Keycode=Key.W,Pressed=false});Input.FlushBufferedEvents();
                _worldFixStage=4;
            }
            return;
        }
        if(_worldFixStage==4&&_session.SaveBlockedReason is null)FinishWorldFixes001();
    }
    private async void FinishWorldFixes001()
    {
        _worldFixEnding=_finishing=true;Inject(null);TrainerProofKey(Key.F5);
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        WriteWorldFixes001();
        var state=_session.CaptureGameSave();
        System.IO.File.WriteAllText(Path.Combine(_evidence!,"world-fixes-result.json"),JsonSerializer.Serialize(new{Status="PASS",Kind="LEGAL_SAVED_CAMPAIGN_DIRECTED_KEYBOARD",ContinuousPhysicalW=true,StartOfLatch=_worldFixLatchTick,Final=_session.Snapshot,State=state,Identity=_session.GameState.PlayerIdentity,Rng=_session.GameState.RandomState,Save=SaveFile,SaveSha256=Convert.ToHexString(SHA256.HashData(System.IO.File.ReadAllBytes(SaveFile))),Signals=_session.Signals,Inputs=_inputEvents},new JsonSerializerOptions{WriteIndented=true}));
        GetTree().Quit();
    }
}
