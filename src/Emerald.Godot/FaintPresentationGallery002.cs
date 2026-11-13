#if DEBUG
using System.Text.Json;
using Emerald.Application;
using Emerald.Core;
using Godot;

/// <summary>Explicit visual fixtures using the production renderer and source
/// callback boundaries. This gallery does not create or certify a campaign.</summary>
public partial class FaintPresentationGallery002 : Control
{
    public string Output { get; set; } = "";
    public override async void _Ready()
    {
        try
        {
            if (Directory.Exists(Output)) throw new IOException("Preserve prior faint gallery.");
            Directory.CreateDirectory(Output);
            var surface = new SubViewport { Size = new(240, 160), RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
                RenderTargetClearMode = SubViewport.ClearMode.Always };
            AddChild(surface);
            var overlay = new BattleOverlay066();
            surface.AddChild(overlay);
            var rows = new List<object>();
            var cases = new[]
            {
                (Name:"zigzagoon-player", Species:SpeciesId.Zigzagoon, Actor:0, Duration:83, Wally:false),
                (Name:"taillow-player", Species:SpeciesId.Taillow, Actor:0, Duration:82, Wally:false),
                (Name:"ralts-opponent", Species:SpeciesId.Ralts, Actor:1, Duration:84, Wally:false),
                (Name:"pelipper-opponent", Species:(SpeciesId)279, Actor:1, Duration:86, Wally:false),
                (Name:"wally-player", Species:SpeciesId.Zigzagoon, Actor:0, Duration:66, Wally:true)
            };
            foreach (var scenario in cases)
            {
                var snapshot = new CampaignBattleSnapshot("faint-fixture-" + scenario.Name, 1, "Visual", 0, true, 0, 0,
                    "The previous attack message.", scenario.Actor == 0 ? scenario.Species : SpeciesId.Zigzagoon,
                    scenario.Actor == 1 ? scenario.Species : SpeciesId.Ralts, 5, 5,
                    (ushort)(scenario.Actor == 0 ? 0 : 20), 20, (ushort)(scenario.Actor == 1 ? 0 : 20), 20, [], null,
                    new Sfc32State(1, 2, 3, 4, 1)) { CatchTutorial002 = scenario.Wally };
                var clip = new BattleVisualEvent003(1, BattleVisualKind003.Faint, scenario.Actor, scenario.Duration,
                    snapshot, snapshot);
                if (clip.Faint002!.Duration != scenario.Duration) throw new InvalidDataException("Source duration differs from independent vector.");
                var frames = new HashSet<int> { 0, 64, 65, 66, 67, 68, 69, 73, 77, 79, 80, 81, 82, 83, 84, 85 };
                frames.Add(scenario.Duration);
                foreach (int tick in frames.Where(t => t <= scenario.Duration).Order())
                {
                    bool complete = tick == scenario.Duration;
                    overlay.Visual003 = new(snapshot, complete ? null : clip, complete ? 0 : tick, !complete,
                        BattleTransition003.Slice, null, 0, PlayerVisible: scenario.Actor != 0 || !complete,
                        OpponentVisible: scenario.Actor != 1 || !complete);
                    overlay.Present(snapshot);
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    string name = $"{scenario.Name}-f{tick:000}.png";
                    using var image = surface.GetTexture().GetImage();
                    image.SavePng(Path.Combine(Output, name));
                    rows.Add(new { scenario.Name, scenario.Species, scenario.Actor, scenario.Wally, Tick = tick,
                        scenario.Duration, Image = name, Geometry = overlay.Geometry.ToArray(), snapshot.RandomState });
                }
            }
            using var output = System.IO.File.Open(Path.Combine(Output, "faint-gallery002.json"), FileMode.CreateNew);
            JsonSerializer.Serialize(output, new { Status = "PASS_PRESENTATION_COMPONENT_FIXTURE", Rows = rows,
                CappedFps = Engine.MaxFps, AutonomousGameplay = "NOT_TESTED" }, new JsonSerializerOptions { WriteIndented = true });
            GetTree().Quit();
        }
        catch (Exception ex)
        {
            GD.PushError(ex.ToString());
            GetTree().Quit(1);
        }
    }
}
#endif
