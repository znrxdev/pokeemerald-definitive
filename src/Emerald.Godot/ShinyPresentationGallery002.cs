#if DEBUG
using System.Text.Json;
using Emerald.Application;
using Emerald.Core;
using Godot;

/// <summary>Explicit presentation fixtures. The production coordinator, overlay
/// and audio player execute; this is not a generated campaign or gameplay test.</summary>
public partial class ShinyPresentationGallery002 : Control
{
    public string Output {get;set;}="";
    private sealed record Case(string Name,bool Trainer,int Actor,bool Wally=false,bool Scenes=true,bool Switch=false,bool Mono=false);
    public override async void _Ready()
    {
        OriginalCampaignSound005? sound=null;
        try
        {
            if(Directory.Exists(Output))throw new IOException("Preserve prior shiny presentation proof.");
            Directory.CreateDirectory(Output);
            var surface=new SubViewport{Size=new(240,160),RenderTargetUpdateMode=SubViewport.UpdateMode.Always,
                RenderTargetClearMode=SubViewport.ClearMode.Always};AddChild(surface);
            var overlay=new BattleOverlay066();surface.AddChild(overlay);
            sound=new();AddChild(sound);
            if(!sound.SourceCuesReady002)throw new InvalidDataException("Production sound coordinator did not initialize.");
            var cues=new List<object>();
            sound.ShinyCueObserved002=cues.Add;
            var rows=new List<object>();
            var frames=new HashSet<int>{0,59,60,61,64,65,68,69,76,77,81,82,89,90,93,94,97,98};
            var cases=new Case[]{new("wild-foe",false,1),new("trainer-player",true,0),
                new("trainer-foe",true,1),new("wally-player",false,0,true),
                new("wally-player-scenes-off",false,0,true,false,Mono:true),new("switch-player",false,0,Switch:true)};
            foreach(var scenario in cases)
            {
                // Distinct source event IDs are normally supplied by one host
                // playback. Keep that owner here as well, including Cancel.
                var snapshot=new CampaignBattleSnapshot("shiny-fixture-"+scenario.Name,1,"Actions",0,true,0,0,"",
                    SpeciesId.Treecko,SpeciesId.Zigzagoon,5,5,20,20,20,20,[],null,new Sfc32State(1,2,3,4,1))
                    {PlayerIdentity003=2,OpponentIdentity003=3,PlayerName="TREECKO",OpponentName="ZIGZAGOON",
                        CatchTutorial002=scenario.Wally,PlayerTrainerSymbol002=scenario.Wally?"TRAINER_PIC_WALLY":null,
                        PlayerShiny002=scenario.Actor==0&&!scenario.Switch,OpponentShiny002=scenario.Actor==1};
                _playback.Cancel();_playback.Observe(snapshot,scenario.Trainer,
                    scenario.Trainer?"TRAINER_RICK":null,battleScenes:scenario.Scenes);
                if(scenario.Switch)
                {
                    _playback.CompleteForTest();
                    var switched=snapshot with{Revision=2,PlayerIdentity003=4,PlayerShiny002=true};
                    _playback.Commit(snapshot,switched,null);snapshot=switched;
                }
                var entry=_playback.Pending.Single(clip=>clip.ShinyStartTick002.HasValue);
                while(_playback.Sample.Event?.Id!=entry.Id)
                {
                    _playback.AdvanceSceneClock002();
                    if(!_playback.ConfirmMessage())_playback.Advance();
                }
                int first=entry.ShinyStartTick002!.Value;
                for(int tick=0;tick<=first+98;tick++)
                {
                    var sample=_playback.Sample;
                    if(sample.Snapshot!.RandomState!=snapshot.RandomState)throw new InvalidDataException("Visual RNG mutation.");
                    sound.ObserveBattleMove008(sample,1,scenario.Mono);
                    int frame=tick-first;
                    if(frames.Contains(frame))
                    {
                        overlay.Visual003=sample;overlay.Present(sample.Snapshot);
                        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                        string name=$"{scenario.Name}-f{frame:000}.png";
                        using var image=surface.GetTexture().GetImage();image.SavePng(Path.Combine(Output,name));
                        rows.Add(new{scenario.Name,scenario.Actor,scenario.Scenes,Frame=frame,Image=name,
                            EntryId=entry.Id,EntryDuration=entry.Duration,ShinyStart=first,
                            ControllerComplete=sample.Event?.Id!=entry.Id,Geometry=overlay.Geometry.ToArray(),
                            sample.Shiny002,sample.Snapshot.RandomState});
                    }
                    else
                    {
                        // A distinct host frame for each audio observation.
                        // Several native ticks may otherwise restart one SE1
                        // voice before the audio server sees its first Play.
                        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                    }
                    _playback.AdvanceSceneClock002();
                    // A prompt does not stop native sprite callbacks.
                    _playback.Advance();
                }
            }
            // The last frame is only 38 native ticks after the cue starts.
            // Let the test hear the complete source effect before closing.
            var audioDeadline=Time.GetTicksMsec()+2000;
            while(sound.CuesBusy005 && Time.GetTicksMsec()<audioDeadline)
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            if(sound.CuesBusy005)throw new InvalidDataException("Source audio did not drain before the test closed.");
            using(var output=File.Open(Path.Combine(Output,"shiny-gallery002.json"),FileMode.CreateNew))
                JsonSerializer.Serialize(output,new{Status="PASS_PRESENTATION_COMPONENT_FIXTURE",Rows=rows,
                    Sound=cues,CappedFps=Engine.MaxFps,AutonomousGameplay="NOT_TESTED"},
                    new JsonSerializerOptions{WriteIndented=true});
            sound.PrepareProcessShutdown005();
            // Let the audio server retire the just-stopped SE1 playback before
            // this short-lived component host exits. Do not hide leaked voices.
            await ToSignal(GetTree().CreateTimer(0.10),SceneTreeTimer.SignalName.Timeout);
            GetTree().Quit();
        }
        catch(Exception error){sound?.PrepareProcessShutdown005();GD.PushError(error.ToString());GetTree().Quit(1);}
    }
    private readonly BattleVisualPlayback003 _playback=new();
}
#endif
