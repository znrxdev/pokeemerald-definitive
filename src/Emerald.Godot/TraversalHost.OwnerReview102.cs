#if DEBUG
using System.Text.Json;
using Emerald.Application;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private bool? _reviewEnabled102;
    private bool ReviewEnabled102=>_reviewEnabled102??=OS.GetCmdlineUserArgs().Contains("--owner-review102");
    private readonly HashSet<string> _reviewShots102=[];
    private readonly List<object> _reviewFrames102=[];
    private readonly List<double> _reviewCpu102=[],_reviewDelta102=[];
    private readonly List<object> _reviewSeam102=[];
    private int _reviewStage102,_reviewAge102,_reviewSteps102;
    private string? _reviewOrigin102;
    private Facing _reviewDirection102;
    private int _renderPlayerClock102;

    private async void CaptureReview102(string label,object state)
    {
        _ownerFramePending101=true;
        try
        {
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            Directory.CreateDirectory(_evidence!);
            using var image=_viewport.GetTexture().GetImage();
            if(image.SavePng(Path.Combine(_evidence!,label+".png"))!=Error.Ok)throw new IOException(label);
            using var window=GetTree().Root.GetTexture().GetImage();
            if(window.SavePng(Path.Combine(_evidence!,label+"-window.png"))!=Error.Ok)throw new IOException(label);
            _reviewFrames102.Add(new {Label=label,State=state,
                Geometry=_trainerOverlay!.Geometry.ToArray(),PlayerFrame=_avatar.RegionRect.Position.X,
                FPS=Engine.GetFramesPerSecond()});
        }
        catch(Exception error){Fail(error);}
        finally{_ownerFramePending101=false;}
    }

    private bool ObserveReview102()
    {
        if(!ReviewEnabled102)return false;
        var sample=_battleVisual003.Sample;
        string? label=null;
        object state=_session.Snapshot;
        if(sample.Event is {Kind:BattleVisualKind003.Transition} transition&&sample.Tick<3)
        {
            label="wally-world-transition102";
            if(_trainerOverlay?.WorldBefore003 is null)throw new InvalidOperationException("Missing field snapshot for the initial wipe.");
            state=new{Kind=transition.Kind.ToString(),sample.Tick,WorldSnapshotPresent=true};
        }
        else if(!_battleVisual003.Busy&&CurrentBattleSnapshot()?.Bag005 is {} bag)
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
        if(label is null||!_reviewShots102.Add(label))return false;
        CaptureReview102(label,state);
        return true;
    }

    private void ReviewHeld102(Key logical,bool pressed)
    {
        Key physical=ProductControls001.Physical(_productBindings,logical);
        using var key=new InputEventKey{PhysicalKeycode=physical,Keycode=physical,Pressed=pressed};
        Input.ParseInputEvent(key);Input.FlushBufferedEvents();
    }

    private void DriveOwnerField102()
    {
        if(_reviewStage102==9){WriteReview102();FinishPokedexProcess002();return;}
        var world=_session.Snapshot;
        if(_route102ProofMode=="owner-truck102")
        {
            if(_reviewStage102==0)
            {
                if(_session.Truck?.Snapshot.InputLocked!=false)return;
                _reviewStage102=1;
                // Send physical D once, exercising its existing WASD alias.
                using var key=new InputEventKey{PhysicalKeycode=Key.D,Keycode=Key.D,Pressed=true};
                Input.ParseInputEvent(key);Input.FlushBufferedEvents();
            }
            if(world.Map=="MAP_INSIDE_OF_TRUCK"&&world.X==3&&world.Phase=="Idle"&&
                _session.Events?.RequiresNeutralInput==true)
                throw new InvalidOperationException("The immediate truck callback still requires a key release.");
            if(world.Map=="MAP_LITTLEROOT_TOWN")
            {
                CaptureReview102("truck-held-exit102",new{world,_session.DynamicWarp});
                _reviewStage102=9;
            }
        }
        else if(_route102ProofMode=="owner-seam102")
        {
            _reviewOrigin102??=world.Map;
            if(_reviewStage102==0)
            {
                if(++_reviewAge102<65||_session.SaveBlockedReason is not null)return;
                _reviewDirection102=Enum.Parse<Facing>(OS.GetCmdlineUserArgs().First(a=>a.StartsWith("--held-direction102=")).Split('=')[1]);
                _reviewSteps102=world.CompletedSteps;
                if(OS.GetCmdlineUserArgs().Contains("--run102"))ReviewHeld102(Key.X,true);
                ReviewHeld102(KeyFor(_reviewDirection102.ToString()),true);
                _reviewStage102=1;_reviewAge102=0;
            }
            if(_reviewStage102==1)
            {
                _reviewSeam102.Add(new{World=world,Clock=_renderPlayerClock102,Frame=_avatar.RegionRect.Position.X,
                    Music=_sourceSounds005?.ReviewMusic102});
                if(world.Map!=_reviewOrigin102&&world.CompletedSteps>=_reviewSteps102+3)
                {
                    ReviewHeld102(KeyFor(_reviewDirection102.ToString()),false);
                    ReviewHeld102(Key.X,false);
                    CaptureReview102("connected-step102",new{world,_renderPlayerClock102});
                    _reviewStage102=2;
                }
            }
            else if(_reviewStage102==2&&++_reviewAge102>90)_reviewStage102=9;
        }
        else
        {
            if(_session.WarpSnapshot is {InputLocked:true} or {RequiresNeutralInput:true} ||
                _session.Events is {RequiresNeutralInput:true})
            {Inject(null);return;}
            if(world.Map!="MAP_PETALBURG_CITY")
            {
                var exit=_session.Catalogue.Find(world.Map)!.Warps.First(w=>w.DestinationMap=="MAP_PETALBURG_CITY");
                Inject(StoryReplay066.Toward(_session,exit.X,exit.Y)?.ToString());return;
            }
            if(_reviewStage102==0)
            {
                if(world is not{X:16,Y:15}||world.Phase!="Idle")
                {Inject(StoryReplay066.Toward(_session,16,15)?.ToString());return;}
                Inject(null);_reviewStage102=1;
            }
            if(_reviewStage102==1)
            {
                _reviewAge102++;
                if(_reviewAge102%8==0)
                    _reviewSeam102.Add(new{Tick=world.Tick,Actors=_session.Actors});
                if(_reviewAge102 is 1 or 160 or 320)
                    CaptureReview102("petalburg-npcs-"+_reviewAge102,new{Actors=_session.Actors});
                if(_reviewAge102<480)return;
                TrainerProofKey(Key.Enter);_reviewStage102=2;
            }
            else if(_reviewStage102==2)
            {
                var menu=_session.Events!.Menus001!;
                var view=menu.Snapshot;
                if(view.Entries[view.Selection]=="SAVE") {TrainerProofKey(Key.Z);_reviewStage102=3;}
                else TrainerProofKey(Key.Down);
            }
            else if(_reviewStage102==3)
            {
                CaptureReview102("save-filled-cursor102",new{Phase=_sourceSave008.ToString()});
                _reviewStage102=4;
            }
            else if(_reviewStage102==4){TrainerProofKey(Key.X);_reviewStage102=9;}
        }
        if(_reviewStage102!=9)return;
        if(_ownerFramePending101)return;
        WriteReview102();
        FinishPokedexProcess002();
    }

    private void WriteReview102()
    {
        if(!ReviewEnabled102)return;
        using var file=File.Open(Path.Combine(_evidence!,"owner-review102.json"),FileMode.CreateNew);
        JsonSerializer.Serialize(file,new {Status="PASS_DIRECTED_OWNER_REVIEW",Frames=_reviewFrames102,Timeline=_reviewSeam102,
            CpuUpdateMilliseconds=_reviewCpu102,RenderDeltaSeconds=_reviewDelta102,
            _session.GameState.RandomState,SaveSHA256=File.Exists(SaveFile)?ProfileProofSaveHash002():null},
            new JsonSerializerOptions{WriteIndented=true});
    }
}
#endif
