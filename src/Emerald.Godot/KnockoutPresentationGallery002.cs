#if DEBUG
using System.Text.Json;
using Emerald.Application;
using Emerald.Core;
using Godot;

/// <summary>Controlled native callback and audio fixtures for the shared
/// post-KO family. The actual turn and script continuation have separate proof.</summary>
public partial class KnockoutPresentationGallery002 : Control
{
    public string Output { get; set; } = "";
    public override async void _Ready()
    {
        OriginalCampaignSound005? sound = null;
        try
        {
            if (Directory.Exists(Output)) throw new IOException("Preserve prior knockout gallery.");
            Directory.CreateDirectory(Output);
            var surface = new SubViewport { Size = new(240,160), RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
                RenderTargetClearMode = SubViewport.ClearMode.Always };
            AddChild(surface);
            var overlay = new BattleOverlay066(); surface.AddChild(overlay);
            var cries = new OriginalCryAudio001(); AddChild(cries);
            sound = new() { BattleCries002 = cries }; AddChild(sound);
            var rows = new List<object>();
            var cryObservations = new List<object>();
            int[] observed = [0,64,65,66,67,72,78,84,85,86,87,92,99,102,103,104,105,106,110];
            var cases = new[] { (Name:"normal",Pid:5u,Mono:false,Scenes:true),
                (Name:"fast",Pid:2u,Mono:false,Scenes:true), (Name:"slow",Pid:1u,Mono:false,Scenes:true),
                (Name:"fast-scenes-off-mono",Pid:2u,Mono:true,Scenes:false) };
            foreach (var scenario in cases)
            {
                var before = new CampaignBattleSnapshot("ko-fixture-" + scenario.Name,1,"Message",0,true,0,0,
                    "ZIGZAGOON used Tackle!",SpeciesId.Zigzagoon,SpeciesId.Ralts,5,5,1,20,0,20,[],null,new(1,2,3,4,1))
                    { PlayerIdentity003=scenario.Pid,PlayerStatus=PrimaryStatusCondition.Poison };
                var faint = new BattleVisualEvent003(1,BattleVisualKind003.Faint,1,84,before,before);
                var reaction = SourceKnockoutReaction002.For(faint)!;
                var after = before with { Message="Foe RALTS fainted!" };
                var message = new BattleVisualEvent003(2,BattleVisualKind003.Message,1,1,after,after) { MessageTag008="Faint" };
                var options = new GameOptions(MonoSound:scenario.Mono,BattleScenes:scenario.Scenes);
                for (int tick=0; tick<=110; tick++)
                {
                    var view = tick<84 ? before : after;
                    var sample = new BattleVisualSample003(view,tick<84?faint:message,tick<84?tick:0,true,
                        BattleTransition003.Slice,null,0,OpponentVisible:tick<84) { Knockout002=[new(reaction,tick)] };
                    int previousCries=cries.Receipts001.Count;
                    cries.ObserveFaint002(sample,options);
                    cries.ObserveKnockout002(sample,options);
                    if (cries.Receipts001.Count != previousCries)
                        cryObservations.Add(new {scenario.Name,Tick=tick,Ducking=cries.DucksBattleMusic002,
                            Events=cries.Receipts001.Skip(previousCries).ToArray()});
                    sound.ObserveBattleMove008(sample,1,scenario.Mono);
                    if (observed.Contains(tick))
                    {
                        overlay.Visual003=sample;overlay.Present(view);
                        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                        string file=$"{scenario.Name}-f{tick:000}.png";
                        using var image=surface.GetTexture().GetImage();image.SavePng(Path.Combine(Output,file));
                        rows.Add(new {scenario.Name,scenario.Pid,scenario.Scenes,Tick=tick,Image=file,
                            Geometry=overlay.Geometry.ToArray(),view.RandomState});
                    }
                    else await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                }
                overlay.Visual003 = new(after,null,0,false,BattleTransition003.Slice,null,0,false,false);
                overlay.Present(after);
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                using (var blank=surface.GetTexture().GetImage()) blank.SavePng(Path.Combine(Output,scenario.Name+"-blank.png"));
                ulong deadline=Time.GetTicksMsec()+2000;
                while ((sound.CuesBusy005 || cries.PokedexCryPlaying002) && Time.GetTicksMsec()<deadline)
                    await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                if (sound.CuesBusy005 || cries.PokedexCryPlaying002) throw new InvalidDataException("Audio did not drain.");
            }
            using (var output=System.IO.File.Open(Path.Combine(Output,"knockout-gallery002.json"),FileMode.CreateNew))
                JsonSerializer.Serialize(output,new {Status="PASS_PRESENTATION_COMPONENT_FIXTURE",Rows=rows,
                    Cries=cries.Receipts001,CryObservations=cryObservations,CappedFps=Engine.MaxFps,AutonomousGameplay="NOT_TESTED"},
                    new JsonSerializerOptions {WriteIndented=true});
            sound.PrepareProcessShutdown005();
            await ToSignal(GetTree().CreateTimer(0.10),SceneTreeTimer.SignalName.Timeout);
            GetTree().Quit();
        }
        catch (Exception ex)
        {
            sound?.PrepareProcessShutdown005();
            GD.PushError(ex.ToString());GetTree().Quit(1);
        }
    }
}
#endif
