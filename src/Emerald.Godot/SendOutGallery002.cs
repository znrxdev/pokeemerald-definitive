#if DEBUG
using System.Text.Json;
using Emerald.Application;
using Emerald.Core;
using Godot;

/// <summary>Explicit singles component fixtures, separate from campaign proof.</summary>
public partial class SendOutGallery002 : Control
{
    public string Output {get;set;}="";
    public bool WaterPlanes002 {get;set;}
    public bool LaterSendouts002 {get;set;}
    private sealed record Case(SpeciesId Species,bool Player,uint Pid=5,ItemId Ball=ItemId.PokeBall,
        bool Scenes=true,bool Shiny=false,bool Female=false,CampaignBattleTerrain002 Terrain=CampaignBattleTerrain002.Grass,
        bool Initial=true,int Avatar=0);
    public override async void _Ready()
    {
        OriginalCampaignSound005? sound=null;
        try
        {
            Directory.CreateDirectory(Output);
            var surface=new SubViewport {Size=new(240,160),RenderTargetUpdateMode=SubViewport.UpdateMode.Always,
                RenderTargetClearMode=SubViewport.ClearMode.Always};AddChild(surface);
            var overlay=new BattleOverlay066();surface.AddChild(overlay);
            var cries=new OriginalCryAudio001();AddChild(cries);
            sound=new(){BattleCries002=cries};AddChild(sound);
            var cases=SourceBattleAppearance002.Original.Select(row=>(SpeciesId)row.Species).Distinct()
                .Order().SelectMany(id=>new[]{new Case(id,true),new Case(id,false)}).ToList();
            if(LaterSendouts002)
                cases=[new(SpeciesId.Zigzagoon,true,2,ItemId.PremierBall,Initial:false),
                    new(SpeciesId.Treecko,true,4,Shiny:true,Initial:false),
                    new(SpeciesId.Wurmple,false,Initial:false),new(SpeciesId.Wurmple,false,Shiny:true,Initial:false),
                    new(SpeciesId.Poochyena,true,Scenes:false,Initial:false),new(SpeciesId.Zigzagoon,true,Avatar:1)];
            else if(WaterPlanes002)
                cases=[new(SpeciesId.Mudkip,true,Terrain:CampaignBattleTerrain002.Pond),
                    new((SpeciesId)183,false,Terrain:CampaignBattleTerrain002.Pond),
                    new((SpeciesId)183,true,Terrain:CampaignBattleTerrain002.Water),
                    new(SpeciesId.Wingull,false,Terrain:CampaignBattleTerrain002.Water)];
            else
            {
                cases.AddRange(new[]{new Case(SpeciesId.Zigzagoon,true,2),new Case(SpeciesId.Zigzagoon,true,1),
                new Case(SpeciesId.Zigzagoon,true,5,Scenes:false),new Case((SpeciesId)118,false,5,Shiny:true,Female:true),
                new Case(SpeciesId.Gulpin,false,5,Shiny:true,Female:true)});
            foreach(var ball in new[]{ItemId.GreatBall,ItemId.UltraBall,ItemId.MasterBall,ItemId.PremierBall})
                cases.Add(new(SpeciesId.Zigzagoon,true,5,ball));
            }
            var rows=new List<object>();var cues=new List<object>();
            foreach(var entry in cases)
            {
                string name=$"{(ushort)entry.Species}-{(entry.Player?0:1)}-{entry.Pid}-{(ushort)entry.Ball}-{entry.Scenes}-{entry.Shiny}-{entry.Female}";
                if(WaterPlanes002)name+="-"+entry.Terrain;
                if(LaterSendouts002)name+="-later-"+entry.Initial+"-"+entry.Avatar;
                var animation=new SourceSendOut002(entry.Species,entry.Player,entry.Pid,entry.Scenes,entry.Ball,entry.Initial,entry.Shiny);
                var raw=new CampaignBattleSnapshot("sendout/"+name,1,"Message",0,true,0,0,"",
                    entry.Player?entry.Species:SpeciesId.Treecko,entry.Player?SpeciesId.Wurmple:entry.Species,
                    5,5,20,20,20,20,[],null,new(1,2,3,4,1))
                {
                    Terrain002=entry.Terrain,
                    PlayerIdentity003=entry.Pid,OpponentIdentity003=entry.Pid,
                    PlayerShiny002=entry.Player&&entry.Shiny,OpponentShiny002=!entry.Player&&entry.Shiny,
                    PlayerGender=entry.Female?BattleDisplayGender001.Female:BattleDisplayGender001.Male,
                    OpponentGender=entry.Female?BattleDisplayGender001.Female:BattleDisplayGender001.Male
                };
                var empty=new BattleVisualEvent003(100,BattleVisualKind003.Message,-1,1,raw,raw);
                overlay.Visual003=new(raw,empty,0,true,BattleTransition003.Slice,null,0,false,false)
                    {WaterIntroTick002=WaterPlanes002?SourceWaterIntro002.LastTick:null};overlay.Present(raw);
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                using(var image=surface.GetTexture().GetImage())image.SavePng(Path.Combine(Output,name+"-blank.png"));
                bool composeShiny=LaterSendouts002&&entry.Shiny;
                int duration=Math.Max(animation.Duration,composeShiny?
                    animation.CryTick+SourceShinyPresentation002.ControllerReadyFrame()+(entry.Initial?4:0):0);
                var clip=new BattleVisualEvent003(1,BattleVisualKind003.SendOut,entry.Player?0:1,duration,raw,raw)
                    {NativeSendOut002=animation,ShinyStartTick002=composeShiny?animation.CryTick:null};
                int[] wanted=[0,1,2,20,31,32,33,40,animation.OpenTick,animation.OpenTick+1,animation.OpenTick+5,
                    animation.OpenTick+10,animation.OpenTick+13,animation.CryTick,animation.CryTick+1,
                    animation.OpenTick+35,animation.OpenTick+42,animation.OpenTick+43,
                    animation.MotionEndTick-1,animation.MotionEndTick,duration-1];
                var selected=wanted.Where(t=>t>=0&&t<duration).ToHashSet();
                if(LaterSendouts002)
                    foreach(int t in new[]{animation.HealthboxStart-1,animation.HealthboxStart})
                        if(t>=0&&t<duration)selected.Add(t);
                sound.SendOutCueObserved002=cue=>cues.Add(new{Name=name,Cue=cue});
                for(int tick=0;tick<duration;tick++)
                {
                    var sample=new BattleVisualSample003(raw,clip,tick,true,BattleTransition003.Slice,null,entry.Avatar,false,false)
                    {
                        WaterIntroTick002=WaterPlanes002?SourceWaterIntro002.LastTick:null,
                        Shiny002=composeShiny?[new(entry.Player?0:1,tick-animation.CryTick)]:null
                    };
                    sound.ObserveBattleMove008(sample,1);
                    cries.ObserveSendOut(sample,new(){MonoSound=false});
                    if(!selected.Contains(tick))continue;
                    overlay.Visual003=sample;overlay.Present(raw);
                    await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                    string file=$"{name}-{tick:000}.png";
                    if(System.IO.File.Exists(Path.Combine(Output,file)))throw new IOException("Send-out frame collision.");
                    using(var image=surface.GetTexture().GetImage())image.SavePng(Path.Combine(Output,file));
                    rows.Add(new{Name=name,entry.Species,entry.Player,entry.Pid,entry.Ball,entry.Scenes,entry.Shiny,entry.Female,entry.Terrain,entry.Initial,entry.Avatar,
                        Tick=tick,Image=file,Frame=animation.At(tick),Affine=animation.AffineAt(tick),
                        animation.OpenTick,animation.CryTick,animation.MotionEndTick,animation.HealthboxStart,animation.Duration,
                        Geometry=overlay.Geometry.ToArray(),raw.RandomState});
                }
            }
            using(var stream=System.IO.File.Open(Path.Combine(Output,"send-out002.json"),FileMode.CreateNew))
                JsonSerializer.Serialize(stream,new{Status="PASS_DIRECTED_COMPONENT",Cases=cases.Count,Rows=rows,Cues=cues,
                    Cries=cries.Receipts001,CappedFps=Engine.MaxFps,AutonomousGameplay="NOT_TESTED"},
                    new JsonSerializerOptions{WriteIndented=true});
            ulong until=Time.GetTicksMsec()+2000;
            while(sound.CuesBusy005&&Time.GetTicksMsec()<until)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            sound.PrepareProcessShutdown005();
            await ToSignal(GetTree().CreateTimer(.10),SceneTreeTimer.SignalName.Timeout);GetTree().Quit();
        }
        catch(Exception ex){sound?.PrepareProcessShutdown005();GD.PushError(ex.ToString());GetTree().Quit(1);}
    }
}
#endif
