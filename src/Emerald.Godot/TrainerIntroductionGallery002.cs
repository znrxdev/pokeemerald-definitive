#if DEBUG
using System.Text.Json;
using Emerald.Application;
using Emerald.Core;
using Godot;

/// <summary>Controlled presentation fixtures use actual playback and source resources.</summary>
public partial class TrainerIntroductionGallery002 : Control
{
    public string Output { get; set; } = "";
    private static readonly int[] EntranceTicks = [0,1,30,60,118,119];
    public override async void _Ready()
    {
        OriginalCampaignSound005? sound=null;
        try
        {
            Directory.CreateDirectory(Output);
            var surface=new SubViewport { Size=new(240,160),RenderTargetUpdateMode=SubViewport.UpdateMode.Always,
                RenderTargetClearMode=SubViewport.ClearMode.Always };
            AddChild(surface);
            var overlay=new BattleOverlay066();surface.AddChild(overlay);
            sound=new();AddChild(sound);
            var rows=new List<object>();
            var cues=new List<object>();
            string[] symbols=["TRAINER_RICK","TRAINER_CALVIN_1","TRAINER_ALLEN","TRAINER_TIANA","TRAINER_MAY_ROUTE_103_TREECKO"];
            foreach(string symbol in symbols)
            {
                bool female=symbol=="TRAINER_ALLEN";
                string name=symbol["TRAINER_".Length..].ToLowerInvariant();
                var raw=new CampaignBattleSnapshot("intro-"+name,1,"Actions",0,true,0,0,"",
                    SpeciesId.Treecko,SpeciesId.Wurmple,5,4,20,20,18,18,[],null,new(1,2,3,4,1))
                {
                    PlayerIdentity003=5,OpponentIdentity003=5,
                    TrainerSummary002=new(new[]{0,2,3,1,1,1},new[]{1,1,1,3,2,0}),
                    PlayerName="TREECKO",OpponentName="WURMPLE"
                };
                var playback=new BattleVisualPlayback003();
                playback.Observe(raw,true,symbol,female?1:0);
                sound.SummaryCueObserved002=cue=>cues.Add(new { Name=name,Cue=cue });
                while(playback.Sample.Event?.Kind!=BattleVisualKind003.TrainerEntrance)playback.Advance();
                int messageAge=0;
                for(int guard=0;playback.Busy && guard<700;guard++)
                {
                    var sample=playback.Sample;
                    var clip=sample.Event!;
                    bool capture=clip.Kind switch
                    {
                        BattleVisualKind003.TrainerEntrance=>EntranceTicks.Contains(sample.Tick),
                        BattleVisualKind003.TrainerPartySummary002=>true,
                        BattleVisualKind003.TrainerExit=>new[]{0,1,15,30,31,32,34}.Contains(sample.Tick),
                        BattleVisualKind003.SendOut when clip.Actor==0=>new[]{0,1,15,30,31,32,34,49,50,63}.Contains(sample.Tick),
                        BattleVisualKind003.SendOut=>new[]{0,34,48,63}.Contains(sample.Tick),
                        _=>clip.RequiresConfirmation&&new[]{0,16,32,64,90}.Contains(messageAge)
                    };
                    sound.ObservePartySummaryAudio002(sample,false);
                    sound.ObserveBattleMove008(sample,1);
                    if(capture)
                    {
                        overlay.Visual003=sample;overlay.Present(sample.Snapshot);
                        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                        string file=$"{name}-{clip.Id}-{clip.Kind}-{clip.Actor}-{(clip.RequiresConfirmation?messageAge:sample.Tick):000}.png";
                        if(System.IO.File.Exists(Path.Combine(Output,file)))throw new IOException("Gallery frame collision.");
                        using var image=surface.GetTexture().GetImage();
                        image.SavePng(Path.Combine(Output,file));
                        rows.Add(new { Name=name,Symbol=symbol,Image=file,Clip=clip.Kind.ToString(),clip.Actor,
                            Tick=sample.Tick,clip.MessageTag008,MessageAge=clip.RequiresConfirmation?messageAge:(int?)null,
                            sample.Snapshot!.Message,sample.Snapshot.RandomState,sample.PartySummary002,
                            Geometry=overlay.Geometry.ToArray() });
                    }
                    else await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                    if(clip.RequiresConfirmation)
                    {
                        if(++messageAge>90){playback.ConfirmMessage();messageAge=0;}
                        else{playback.AdvanceSceneClock002();playback.Advance();}
                    }
                    else playback.Advance();
                }
                if(playback.Busy)throw new InvalidDataException("Trainer gallery did not settle.");
                if(symbol==symbols[^1])
                {
                    var mono=raw with {ExecutionId="intro-mono-audio"};
                    sound.SummaryCueObserved002=cue=>cues.Add(new {Name="mono-audio",Cue=cue});
                    for(int tick=0;tick<=90;tick++)
                    {
                        var sample=new BattleVisualSample003(mono,null,0,false,BattleTransition003.Slice,symbol,0)
                        {
                            PartySummary002=[
                                new(true,tick,null,mono.TrainerSummary002!.Player),
                                new(false,tick,null,mono.TrainerSummary002.Opponent)]
                        };
                        sound.ObservePartySummaryAudio002(sample,true);
                        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                    }
                }
            }
            using(var file=System.IO.File.Open(Path.Combine(Output,"trainer-intro002.json"),FileMode.CreateNew))
                JsonSerializer.Serialize(file,new {Status="PASS_PRESENTATION_COMPONENT_FIXTURE",Rows=rows,Cues=cues,
                    CappedFps=Engine.MaxFps,AutonomousGameplay="NOT_TESTED"},new JsonSerializerOptions {WriteIndented=true});
            ulong deadline=Time.GetTicksMsec()+2000;
            while(sound.CuesBusy005&&Time.GetTicksMsec()<deadline)
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            sound.PrepareProcessShutdown005();
            await ToSignal(GetTree().CreateTimer(.10),SceneTreeTimer.SignalName.Timeout);
            GetTree().Quit();
        }
        catch(Exception ex){sound?.PrepareProcessShutdown005();GD.PushError(ex.ToString());GetTree().Quit(1);}
    }
}
#endif
