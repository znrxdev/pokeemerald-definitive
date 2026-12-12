using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using Godot;
using System.Text.Json;

/// <summary>Private component fixtures exercising the same evolution scene and sound adapter as the game.</summary>
public partial class EvolutionGallery105 : Control
{
    private sealed record Scenario(string Name, uint Pid, int? Cancel, SpeciesId Species = SpeciesId.Wurmple,
        byte Level = 7, ushort Ability = 19, SpeciesId? Expected = null);
    private Scenario[] _cases =
        [new("silcoon", 0x00050000, null), new("cascoon", 0x00040000, null), new("cancel-last", 0x00050000, 668)];
    private readonly List<object> _results = [], _frames = [];
    private readonly HashSet<string> _captured = [];
    private ApplicationGameState _state = null!;
    private EvolutionScene105 _scene = null!;
    private BattleEvolutionBatch105 _batch = null!;
    private SubViewport _view = null!;
    private EvolutionOverlay105 _overlay = null!;
    private OriginalCampaignSound005 _sound = null!;
    private string _output = "";
    private int _case, _ticks;
    private bool _capturing, _finishing;
    private Sfc32State _initial;
    public override void _Ready()
    {
        try
        {
            var args = OS.GetCmdlineUserArgs();
            if (args.Contains("--evolution-gallery-static"))
                _cases = [new("static-front", 0x12345678, null, SpeciesId.Treecko, 16, 65, SpeciesId.Grovyle)];
            if (!args.Any(arg => arg.StartsWith("--save-dir=")) || !args.Any(arg => arg.StartsWith("--evidence-dir=")))
                throw new InvalidOperationException("Evolution fixtures require private directories.");
            _output = args.First(arg => arg.StartsWith("--evidence-dir=")).Split('=', 2)[1];
            if (Directory.Exists(_output)) throw new IOException("Preserve previous evidence.");
            Directory.CreateDirectory(_output);
            _view = new() { Size = new(240, 160), RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
                CanvasItemDefaultTextureFilter = Viewport.DefaultCanvasItemTextureFilter.Nearest };
            AddChild(_view);
            var image = new TextureRect { Texture = _view.GetTexture(), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.Scale, TextureFilter = TextureFilterEnum.Nearest };
            AddChild(image);
            image.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            _overlay = new();
            _view.AddChild(_overlay);
            _sound = new();
            AddChild(_sound);
            Next();
        }
        catch (Exception error) { Fail(error); }
    }

    private void Next()
    {
        if (_case == _cases.Length) { Finish(); return; }
        var fixture = _cases[_case];
        var species = SpeciesCatalog.Get(fixture.Species);
        var pokemon = new PersistentPokemon(fixture.Species, fixture.Level,
            ExperienceTables.For(species.GrowthRate, fixture.Level), NatureId.Hardy, new(), new(), fixture.Ability);
        var member = PartyPokemon.Create(fixture.Pid, pokemon, [new(33, 12, 40), new(81, 9, 40)]) with { AbilitySlot105 = 0 };
        _state = new(new([member]), new Sfc32Random(71).Capture());
        _initial = _state.RandomState;
        _batch = new(_state, [new(0, fixture.Pid, fixture.Species, (byte)(fixture.Level - 1))]);
        _scene = new(_state, _batch, new(TextSpeed.Fast), "TEST", PlayerAvatar.Brendan);
        _captured.Clear();
        _ticks = 0;
        _overlay.Present(_scene);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_finishing || _capturing) return;
        try
        {
            if (++_ticks > 7000) throw new InvalidDataException("Evolution fixture timed out.");
            var before = _scene.Phase;
            var feedback = _sound.ObserveEvolution105(_scene);
            _scene.Tick(feedback, _scene.AnimationTick + 1 == _cases[_case].Cancel);
            _sound.ObserveEvolution105(_scene);
            _overlay.Present(_scene);
            if (_scene.Complete)
            {
                if (!_batch.Complete) throw new InvalidDataException("Evolution did not settle its party owner.");
                if (_cases[_case].Expected is { } expectedSpecies &&
                    _state.Party.Slots[0]?.Pokemon.Species != expectedSpecies)
                    throw new InvalidDataException("The static-front fixture did not evolve into the expected species.");
                var expected = new Sfc32Random();
                expected.Restore(_initial);
                int count = _cases[_case].Cancel.HasValue ? 0 : 160;
                for (int i = 0; i < count; i++) expected.Next16();
                if (_scene.ExplicitDraws != count || _state.RandomState != expected.Capture())
                    throw new InvalidDataException("Evolution source draws differ.");
                _results.Add(new { Case = _cases[_case].Name, Draws = count, Cues = _scene.Cues,
                    Party = _state.Party.Slots.ToArray(), Random = _state.RandomState, Results = _batch.Results });
                _case++;
                Next();
                return;
            }
            string? label = _scene.WaitingForConfirmation ? "ready-" + _scene.Phase :
                _scene.Phase != before ? _scene.Phase.ToString() :
                _scene.Phase == EvolutionPhase105.Transformation &&
                _scene.AnimationTick is 0 or 63 or 102 or 163 or 262 or 263 or 405 or 500 or 668 or 672 or 723 or 756 or 906 or 907 or 908 or 930
                    ? "anim-" + _scene.AnimationTick : null;
            if (label is not null && _captured.Add(label)) { Capture(label); return; }
            if (_scene.WaitingForConfirmation) _scene.Handle(CampaignMenuCommand001.Confirm);
        }
        catch (Exception error) { Fail(error); }
    }

    private async void Capture(string label)
    {
        _capturing = true;
        try
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            string name = _cases[_case].Name + "-" + label;
            using var image = _view.GetTexture().GetImage();
            if (image.SavePng(Path.Combine(_output, name + ".png")) != Error.Ok) throw new IOException(name);
            _frames.Add(new { Label = name, _scene.Phase, _scene.PhaseTick, _scene.AnimationTick,
                _scene.CanceledAt, _scene.ExplicitDraws, _scene.Text, Graphics = _scene.Graphics,
                Geometry = _overlay.Geometry.ToArray(),
                Party = _state.Party.Slots.ToArray(), Random = _state.RandomState });
        }
        catch (Exception error) { Fail(error); }
        finally { _capturing = false; }
    }

    private async void Finish()
    {
        _finishing = true;
        try
        {
            File.WriteAllText(Path.Combine(_output, "evolution105.json"), JsonSerializer.Serialize(new
            {
                Status = "PASS_DIRECTED_COMPONENT_FIXTURES", Results = _results, Frames = _frames,
                AutonomousGameplay = "NOT_TESTED", Note = "Prepared level-up members; production scene, source assets and actual audio lifecycle."
            }));
            _sound.PrepareProcessShutdown005();
            await ToSignal(GetTree().CreateTimer(0.2), SceneTreeTimer.SignalName.Timeout);
            GetTree().Quit();
        }
        catch (Exception error) { Fail(error); }
    }
    private void Fail(Exception error) { _finishing = true; _sound?.PrepareProcessShutdown005(); GD.PushError(error.ToString()); GetTree().Quit(1); }
}
