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
    public bool ExtendedBackFamilies002 { get; set; }
    public bool TranslationFamilies002 { get; set; }
    public bool AffineFamilies002 { get; set; }
    public bool RemainingBackFamilies002 {get;set;}
    public bool FrontSquishFamilies002 { get; set; }
    public bool FrontTranslations002 { get; set; }
    public bool FrontAffineFamilies002 { get; set; }
    private sealed record Scenario(string Name, SpeciesId Species, uint Pid, bool Mono, bool Scenes,
        bool Player = true, bool Shiny = false, bool Female = false);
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
            int[] observed = FrontAffineFamilies002
                ? [0,64,65,66,67,68,69,70,72,75,76,79,82,83,84,86,87,91,94,97,98,99,
                   100,101,106,107,108,109,111,112,113,114,115,116,118,119,120,126,127,128,
                   131,132,142,143,147,148,151,159,160,166,167,168,169,170,193,194,203,
                   204,205,206,216,217,218,232,233,234,235,236,238]
                : FrontTranslations002
                ? [0,64,65,66,67,68,72,73,74,76,77,81,82,83,85,89,90,94,98,99,100,
                   101,102,103,104,105,106,110,111,120,121,122,129,130,131,132,140,141,
                   142,143,155,156,157,158,160]
                : FrontSquishFamilies002
                ? [0,64,65,66,67,68,71,72,74,79,80,81,82,83,84,88,90,94,98,105,
                   107,110,111,115,116,117,118,119,120,125,126,127,128,132,133,134,
                   135,137,138,139,142,143,145,146,147,148,163,164,165,166,167,169]
                : RemainingBackFamilies002
                ? [0,64,65,66,67,68,69,70,71,72,75,80,87,88,89,90,97,98,99,100,107,108,109,110,111,112,117,127,128,129,130,131,132,133,134,137,147,148,149,150,151,157,158,159,160,162]
                : AffineFamilies002
                ? [0,64,65,66,67,68,69,70,71,72,73,75,76,77,78,79,80,81,84,85,87,88,89,90,91,93,95,96,97,98,99,100,101,102,103,104,105,106,107,108,109,110,111,112,114,116]
                : TranslationFamilies002
                ? [0,64,65,66,67,68,69,70,75,83,84,85,92,93,98,99,100,101,104,105,107,108,109,110,111,112,113,114,117,130,131,132,133,134,135,151,153,154,155,156,167,168,169,170,197,198,199,200,202]
                : ExtendedBackFamilies002
                ? [0,64,65,66,67,68,69,70,72,78,84,85,86,87,92,98,99,100,102,103,104,105,106,108,109,110,111,112,130,131,132,133,134,148,149,150,154]
                : [0,64,65,66,67,72,78,84,85,86,87,92,99,102,103,104,105,106,110];
            int lastTick = observed[^1];
            var cases = new List<Scenario>();
            if (FrontAffineFamilies002)
            {
                foreach (var (label, species) in new (string, ushort)[]
                {
                    ("voltorb",100), ("goldeen",118), ("mudkip",258), ("wingull",278), ("pelipper",279), ("carvanha",318)
                })
                    cases.Add(new(label + "-front", (SpeciesId)species, 5, false, true, false));
                cases.Add(new("goldeen-front-female-shiny-scenes-off-mono", (SpeciesId)118, 2, true, false,
                    false, true, true));
            }
            else if (FrontTranslations002)
            {
                foreach (var (label, species) in new (string, ushort)[]
                {
                    ("torchic",255), ("poochyena",261), ("seedot",273), ("taillow",276), ("duskull",355)
                })
                    cases.Add(new(label + "-front", (SpeciesId)species, 5, false, true, false));
                cases.Add(new("duskull-front-shiny-scenes-off-mono", (SpeciesId)355, 2, true, false, false, true));
            }
            else if (FrontSquishFamilies002)
            {
                foreach (var (label, species) in new (string, ushort)[]
                {
                    ("tentacool",72), ("marill",183), ("treecko",252), ("wurmple",265), ("lotad",270),
                    ("ralts",280), ("shroomish",285), ("volbeat",313), ("gulpin",316)
                })
                    cases.Add(new(label + "-front", (SpeciesId)species, 5, false, true, false));
                cases.Add(new("gulpin-front-female", SpeciesId.Gulpin, 5, false, true, false, Female: true));
                cases.Add(new("gulpin-front-female-shiny-scenes-off-mono", SpeciesId.Gulpin, 1, true, false, false, true, true));
                cases.Add(new("ralts-front-shiny", SpeciesId.Ralts, 2, false, true, false, true));
            }
            else if(RemainingBackFamilies002)
            {
                foreach(var (label,species) in new (string,ushort)[] {("duskull",355),("carvanha",318),("ralts",280),("seedot",273),("shroomish",285)})
                    foreach(uint pid in new uint[] {2,5,1})
                        cases.Add(new($"{label}-pid{pid}",(SpeciesId)species,pid,false,true));
                cases.Add(new("seedot-pid2-shiny-scenes-off-mono",(SpeciesId)273,2,true,false,true,true));
            }
            else if (AffineFamilies002)
            {
                foreach(uint pid in new uint[] {2,5,1})
                {
                    cases.Add(new($"wurmple-pid{pid}",(SpeciesId)265,pid,false,true));
                    cases.Add(new($"voltorb-pid{pid}",(SpeciesId)100,pid,false,true));
                    cases.Add(new($"marshtomp-front-pid{pid}",(SpeciesId)259,pid,false,true,false));
                }
                cases.Add(new("marshtomp-front-shiny",(SpeciesId)259,1,false,true,false,true));
                cases.Add(new("marshtomp-front-shiny-scenes-off-mono",(SpeciesId)259,1,true,false,false,true));
            }
            else if (TranslationFamilies002)
            {
                foreach (uint pid in new uint[] { 2,5,1 })
                {
                    cases.Add(new($"wingull-pid{pid}",(SpeciesId)278,pid,false,true));
                    cases.Add(new($"zigzagoon-front-pid{pid}",SpeciesId.Zigzagoon,pid,false,true,false));
                }
                cases.Add(new("zigzagoon-front-shiny",SpeciesId.Zigzagoon,1,false,true,false,true));
                cases.Add(new("zigzagoon-front-shiny-scenes-off-mono",SpeciesId.Zigzagoon,1,true,false,false,true));
            }
            else if (ExtendedBackFamilies002)
            {
                foreach (var species in new[] { SpeciesId.Treecko, SpeciesId.Torchic, SpeciesId.Mudkip })
                    foreach (uint pid in new uint[] { 2,5,1 })
                        cases.Add(new($"{species.ToString().ToLowerInvariant()}-pid{pid}",species,pid,false,true));
                cases.Add(new("mudkip-pid1-scenes-off-mono",SpeciesId.Mudkip,1,true,false));
            }
            else cases.AddRange([new("normal",SpeciesId.Zigzagoon,5,false,true),
                new("fast",SpeciesId.Zigzagoon,2,false,true),new("slow",SpeciesId.Zigzagoon,1,false,true),
                new("fast-scenes-off-mono",SpeciesId.Zigzagoon,2,true,false)]);
            foreach (var scenario in cases)
            {
                string name=SpeciesCatalog.Get(scenario.Species).Name.ToUpperInvariant();
                int faintActor=scenario.Player?1:0;
                var before = new CampaignBattleSnapshot("ko-fixture-" + scenario.Name,1,"Message",0,true,0,0,
                    name+" used Tackle!",scenario.Player?scenario.Species:SpeciesId.Ralts,
                    scenario.Player?SpeciesId.Ralts:scenario.Species,5,5,(ushort)(scenario.Player?1:0),20,
                    (ushort)(scenario.Player?0:1),20,[],null,new(1,2,3,4,1))
                    { PlayerIdentity003=scenario.Pid,OpponentIdentity003=scenario.Pid,
                      PlayerShiny002=scenario.Player&&scenario.Shiny,
                      OpponentShiny002=!scenario.Player&&scenario.Shiny,PlayerStatus=PrimaryStatusCondition.Poison,
                      OpponentGender=scenario.Female?BattleDisplayGender001.Female:null };
                int faintDuration=SourceFaintPresentation002.For(before,faintActor).Duration;
                var faint = new BattleVisualEvent003(1,BattleVisualKind003.Faint,faintActor,faintDuration,before,before);
                var reaction = SourceKnockoutReaction002.For(faint)!;
                var after = before with { Message=scenario.Player?"Foe RALTS fainted!":"RALTS fainted!" };
                var message = new BattleVisualEvent003(2,BattleVisualKind003.Message,faintActor,1,after,after) { MessageTag008="Faint" };
                var options = new GameOptions(MonoSound:scenario.Mono,BattleScenes:scenario.Scenes);
                for (int tick=0; tick<=lastTick; tick++)
                {
                    var view = tick<faintDuration ? before : after;
                    var sample = new BattleVisualSample003(view,tick<faintDuration?faint:message,tick<faintDuration?tick:0,true,
                        BattleTransition003.Slice,null,0,PlayerVisible:scenario.Player||tick<faintDuration,
                        OpponentVisible:!scenario.Player||tick<faintDuration) { Knockout002=[new(reaction,tick)] };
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
                        rows.Add(new {scenario.Name,scenario.Species,scenario.Pid,scenario.Scenes,scenario.Player,scenario.Shiny,scenario.Female,Tick=tick,Image=file,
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
