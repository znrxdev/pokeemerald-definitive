#if DEBUG
using System.Text.Json;
using Emerald.Application;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private bool? _reviewEnabled;
    private bool ReviewEnabled=>_reviewEnabled??=OS.GetCmdlineUserArgs().Contains("--owner-review102");
    private readonly HashSet<string> _reviewShots=[];
    private readonly List<object> _reviewFrames=[];
    private readonly List<double> _reviewCpu=[],_reviewDelta=[];
    private readonly List<object> _reviewSeam=[];
    private int _reviewStage,_reviewAge,_reviewSteps;
    private string? _reviewOrigin;
    private Facing _reviewDirection;
    private int _renderPlayerClock;

    private async void CaptureReview(string label,object state)
    {
        _ownerFramePending=true;
        try
        {
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            Directory.CreateDirectory(_evidence!);
            using var image=_viewport.GetTexture().GetImage();
            if(image.SavePng(Path.Combine(_evidence!,label+".png"))!=Error.Ok)throw new IOException(label);
            using var window=GetTree().Root.GetTexture().GetImage();
            if(window.SavePng(Path.Combine(_evidence!,label+"-window.png"))!=Error.Ok)throw new IOException(label);
            _reviewFrames.Add(new {Label=label,State=state,
                Geometry=_trainerOverlay!.Geometry.ToArray(),PlayerFrame=_avatar.RegionRect.Position.X,
                FPS=Engine.GetFramesPerSecond()});
        }
        catch(Exception error){Fail(error);}
        finally{_ownerFramePending=false;}
    }

    private bool ObserveReview()
    {
        if(!ReviewEnabled)return false;
        var sample=_battleVisual.Sample;
        string? label=null;
        object state=_session.Snapshot;
        if(sample.Event is {Kind:BattleVisualKind.Transition} transition&&sample.Tick<3)
        {
            label="wally-world-transition102";
            if(_trainerOverlay?.WorldBefore is null)throw new InvalidOperationException("Missing field snapshot for the initial wipe.");
            state=new{Kind=transition.Kind.ToString(),sample.Tick,WorldSnapshotPresent=true};
        }
        else if(!_battleVisual.Busy&&CurrentBattleSnapshot()?.BattleBag is {} bag)
        {
            if(bag.Page=="BattleBagAction")label="bag-use102";
            else if(bag.Entries.Contains("CLOSE BAG"))label="bag-close102";
            state=new{bag.Page,bag.Entries,bag.Selection,bag.Pocket,bag.BagScroll,bag.Items};
        }
        else if(_session.WarpSnapshot.Phase is "OpeningDoor" or "ClosingDoor"&&
            _session.Events?.Doors?.Poses.LastOrDefault(p=>p.Active&&p.Elapsed==11) is {} door)
        {
            label="door-"+door.Definition.Id+"-"+(door.Opening?"open":"close")+"102";
            state=door;
        }
        if(label is null||!_reviewShots.Add(label))return false;
        CaptureReview(label,state);
        return true;
    }

    private void ReviewHeld(Key logical,bool pressed)
    {
        Key physical=ProductControls.Physical(_productBindings,logical);
        using var key=new InputEventKey{PhysicalKeycode=physical,Keycode=physical,Pressed=pressed};
        Input.ParseInputEvent(key);Input.FlushBufferedEvents();
    }

    private void DriveOwnerField()
    {
        if(_reviewStage==9){WriteReview();FinishPokedexProcess();return;}
        var world=_session.Snapshot;
        if(_route102ProofMode=="owner-truck102")
        {
            if(_reviewStage==0)
            {
                if(_session.Truck?.Snapshot.InputLocked!=false)return;
                _reviewStage=1;
                // Send physical D once, exercising its existing WASD alias.
                using var key=new InputEventKey{PhysicalKeycode=Key.D,Keycode=Key.D,Pressed=true};
                Input.ParseInputEvent(key);Input.FlushBufferedEvents();
            }
            if(world.Map=="MAP_INSIDE_OF_TRUCK"&&world.X==3&&world.Phase=="Idle"&&
                _session.Events?.RequiresNeutralInput==true)
                throw new InvalidOperationException("The immediate truck callback still requires a key release.");
            if(world.Map=="MAP_LITTLEROOT_TOWN")
            {
                CaptureReview("truck-held-exit102",new{world,_session.DynamicWarp});
                _reviewStage=9;
            }
        }
        else if(_route102ProofMode=="owner-seam102")
        {
            _reviewOrigin??=world.Map;
            if(_reviewStage==0)
            {
                if(++_reviewAge<65||_session.SaveBlockedReason is not null)return;
                _reviewDirection=Enum.Parse<Facing>(OS.GetCmdlineUserArgs().First(a=>a.StartsWith("--held-direction102=")).Split('=')[1]);
                _reviewSteps=world.CompletedSteps;
                if(OS.GetCmdlineUserArgs().Contains("--run102"))ReviewHeld(Key.X,true);
                ReviewHeld(KeyFor(_reviewDirection.ToString()),true);
                _reviewStage=1;_reviewAge=0;
            }
            if(_reviewStage==1)
            {
                _reviewSeam.Add(new{World=world,Clock=_renderPlayerClock,Frame=_avatar.RegionRect.Position.X,
                    Music=_sourceSounds?.ReviewMusic});
                if(world.Map!=_reviewOrigin&&world.CompletedSteps>=_reviewSteps+3)
                {
                    ReviewHeld(KeyFor(_reviewDirection.ToString()),false);
                    ReviewHeld(Key.X,false);
                    CaptureReview("connected-step102",new{world,_renderPlayerClock102 = _renderPlayerClock});
                    _reviewStage=2;
                }
            }
            else if(_reviewStage==2&&++_reviewAge>90)_reviewStage=9;
        }
        else
        {
            if(_session.WarpSnapshot is {InputLocked:true} or {RequiresNeutralInput:true} ||
                _session.Events is {RequiresNeutralInput:true})
            {Inject(null);return;}
            if(world.Map!="MAP_PETALBURG_CITY")
            {
                var exit=_session.Catalogue.Find(world.Map)!.Warps.First(w=>w.DestinationMap=="MAP_PETALBURG_CITY");
                Inject(StoryReplay.Toward(_session,exit.X,exit.Y)?.ToString());return;
            }
            if(_reviewStage==0)
            {
                if(world is not{X:16,Y:15}||world.Phase!="Idle")
                {Inject(StoryReplay.Toward(_session,16,15)?.ToString());return;}
                Inject(null);_reviewStage=1;
            }
            if(_reviewStage==1)
            {
                _reviewAge++;
                if(_reviewAge%8==0)
                    _reviewSeam.Add(new{Tick=world.Tick,Actors=_session.Actors});
                if(_reviewAge is 1 or 160 or 320)
                    CaptureReview("petalburg-npcs-"+_reviewAge,new{Actors=_session.Actors});
                if(_reviewAge<480)return;
                TrainerProofKey(Key.Enter);_reviewStage=2;
            }
            else if(_reviewStage==2)
            {
                var menu=_session.Events!.Menus!;
                var view=menu.Snapshot;
                if(view.Entries[view.Selection]=="SAVE") {TrainerProofKey(Key.Z);_reviewStage=3;}
                else TrainerProofKey(Key.Down);
            }
            else if(_reviewStage==3)
            {
                CaptureReview("save-filled-cursor102",new{Phase=_sourceSave.ToString()});
                _reviewStage=4;
            }
            else if(_reviewStage==4){TrainerProofKey(Key.X);_reviewStage=9;}
        }
        if(_reviewStage!=9)return;
        if(_ownerFramePending)return;
        WriteReview();
        FinishPokedexProcess();
    }

    private void WriteReview()
    {
        if(!ReviewEnabled)return;
        using var file=File.Open(Path.Combine(_evidence!,"owner-review102.json"),FileMode.CreateNew);
        JsonSerializer.Serialize(file,new {Status="PASS_DIRECTED_OWNER_REVIEW",Frames=_reviewFrames,Timeline=_reviewSeam,
            CpuUpdateMilliseconds=_reviewCpu,RenderDeltaSeconds=_reviewDelta,
            _session.GameState.RandomState,SaveSHA256=File.Exists(SaveFile)?ProfileProofSaveHash():null},
            new JsonSerializerOptions{WriteIndented=true});
    }
}
#endif
