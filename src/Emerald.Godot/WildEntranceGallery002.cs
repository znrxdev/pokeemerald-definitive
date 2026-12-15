#if DEBUG
using System.Text.Json;
using Emerald.Application;
using Emerald.Core;
using Godot;

public partial class WildEntranceGallery002 : Control
{
    public string Output {get;set;}="";
    public bool Water002 {get;set;}
    public override async void _Ready()
    {
        try
        {
            Directory.CreateDirectory(Output);
            var surface=new SubViewport{Size=new(240,160),RenderTargetUpdateMode=SubViewport.UpdateMode.Always,
                RenderTargetClearMode=SubViewport.ClearMode.Always};AddChild(surface);
            var overlay=new BattleOverlay066();surface.AddChild(overlay);
            var cry=new OriginalCryAudio001();AddChild(cry);
            var rows=new List<object>();int cases=0;
            IEnumerable<SpeciesId> species=Water002?new[]{(SpeciesId)183,SpeciesId.Wingull,(SpeciesId)318}:
                SourceBattleAppearance.Original.Select(row=>(SpeciesId)row.Species).Distinct().Order();
            foreach(var id in species)
            foreach(var terrain in Water002?new[]{CampaignBattleTerrain.Pond,CampaignBattleTerrain.Water}:new[]{CampaignBattleTerrain.Grass})
            foreach(bool scenes in (id==SpeciesId.Wurmple||Water002&&id==SpeciesId.Wingull)?new[]{true,false}:new[]{true})
            {
                cases++;string name=$"{(ushort)id}-{scenes}";
                if(Water002)name+="-"+terrain;
                var raw=new CampaignBattleSnapshot("wild/"+name,1,"Message",0,true,0,0,"Wild POKéMON appeared!",
                    SpeciesId.Treecko,id,5,3,20,20,20,20,[],null,new(1,2,3,4,1))
                    {OpponentIdentity=5,OpponentShiny=false,Terrain=terrain};
                var animation=new SourceWildEntrance(id,5,scenes);
                var blank=new BattleVisualEvent(2,BattleVisualKind.Message,-1,1,raw,raw);
                overlay.Visual003=new(raw,blank,0,true,BattleTransition.Slice,null,0,false,false)
                    {WaterIntroTick=Water002?SourceWaterIntro.LastTick:null};overlay.Present(raw);
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                using(var image=surface.GetTexture().GetImage())image.SavePng(Path.Combine(Output,name+"-blank.png"));
                var clip=new BattleVisualEvent(1,BattleVisualKind.WildEntrance,1,animation.Duration,raw,raw){NativeWild=animation};
                var ticks=new[]{0,1,60,119,120,121,122,123,130,132,136,137,138,142,143,
                    145,150,160,animation.MotionEnd-1,animation.MotionEnd,animation.Duration-1}
                    .Where(t=>t<animation.Duration).Distinct().Order().ToHashSet();
                for(int tick=0;tick<animation.Duration;tick++)
                {
                    var sample=new BattleVisualSample(raw,clip,tick,true,BattleTransition.Slice,null,0,false,false)
                        {WaterIntroTick=Water002?SourceWaterIntro.SpriteReleaseTick+tick:null};
                    cry.ObserveSendOut(sample,new(){MonoSound=false});
                    if(!ticks.Contains(tick))continue;
                    overlay.Visual003=sample;overlay.Present(raw);
                    await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                    string file=$"{name}-{tick:000}.png";
                    using(var image=surface.GetTexture().GetImage())image.SavePng(Path.Combine(Output,file));
                    rows.Add(new{Name=name,Species=(ushort)id,Scenes=scenes,Terrain=terrain,Tick=tick,Image=file,Frame=animation.At(tick),
                        Affine=animation.AffineAt(tick),animation.MotionEnd,animation.Duration,
                        Geometry=overlay.Geometry.ToArray(),raw.RandomState});
                }
            }
            using(var stream=System.IO.File.Open(Path.Combine(Output,"wild-entrance002.json"),FileMode.CreateNew))
                JsonSerializer.Serialize(stream,new{Status="PASS_DIRECTED_COMPONENT",Cases=cases,Rows=rows,Cries=cry.Receipts001,
                    CappedFps=Engine.MaxFps,AutonomousGameplay="NOT_TESTED"},new JsonSerializerOptions{WriteIndented=true});
            ulong deadline=Time.GetTicksMsec()+2500;
            while(cry.PokedexCryPlaying002&&Time.GetTicksMsec()<deadline)
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            cry.StopPokedex002();
            await ToSignal(GetTree().CreateTimer(.1),SceneTreeTimer.SignalName.Timeout);GetTree().Quit();
        }
        catch(Exception ex){GD.PushError(ex.ToString());GetTree().Quit(1);}
    }
}
#endif
