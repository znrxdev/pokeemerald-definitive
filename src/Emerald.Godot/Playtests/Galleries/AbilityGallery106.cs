using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using Godot;
using System.Text.Json;

/// <summary>Prepared conditions, actual battle rules and production presentation on a private host.</summary>
public partial class AbilityGallery106 : Control
{
    private SubViewport _view = null!;
    private BattleOverlay066 _overlay = null!;
    private OriginalCampaignSound005 _sound = null!;
    private readonly BattleVisualPlayback003 _playback = new() { TextOptions106 = new(TextSpeed.Instant) };
    private readonly List<object> _results = [], _frames = [], _audio = [];
    private PartyState _party = null!;
    private Sfc32Random _random;
    private Sfc32State _confirmed;
    private CampaignBattleSnapshot _after = null!;
    private string _output = "", _name = "", _partyConfirmed = "";
    private bool _capturing, _finishing;
    private int _case;
    private static readonly HashSet<int> Samples = [0, 3, 8, 16, 24, 30, 31, 32, 33, 48, 64, 80, 81, 82, 96, 97, 98, 112, 113, 114];
    private static readonly (string Name, bool Player, bool Foe, bool Response, string Nickname, int[] Cured)[] Cases =
    [
        ("player", true, false, false, "Silcoon", [0]),
        ("opponent", false, true, false, "Silcoon", [1]),
        ("both", true, true, false, "Silcoon", [0, 1]),
        ("name-fit", true, false, false, "WWWWWWWWWW", [0]),
        ("item-response", true, false, true, "Silcoon", [0]),
        ("failure", true, false, false, "Silcoon", [])
    ];

    private static PartyPokemon Member(uint id, ushort species, bool poisoned, string nickname)
    {
        var mon = new PersistentPokemon((SpeciesId)species, 20, ExperienceTables.MediumFast(20),
            NatureId.Hardy, IndividualValues.Max, new(), 61);
        return PartyPokemon.Create(id, mon, [new(106, 30, 30)],
            status: new(poisoned ? PrimaryStatusCondition.Poison : PrimaryStatusCondition.None, 0, 0))
            with { AbilitySlot105 = 0, Nickname = nickname };
    }

    public override void _Ready()
    {
        try
        {
            var args = OS.GetCmdlineUserArgs();
            if (!args.Any(arg => arg.StartsWith("--save-dir="))) throw new InvalidDataException("Private unused saves required.");
            _output = args.Single(arg => arg.StartsWith("--evidence-dir="))[15..];
            if (Directory.Exists(_output)) throw new IOException("Preserve previous ability fixture.");
            Directory.CreateDirectory(_output);
            _view = new() { Size = new(240, 160), RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
                CanvasItemDefaultTextureFilter = Viewport.DefaultCanvasItemTextureFilter.Nearest };
            AddChild(_view);
            var picture = new TextureRect { Texture = _view.GetTexture(), TextureFilter = TextureFilterEnum.Nearest,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale };
            AddChild(picture);
            picture.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            _overlay = new(); _view.AddChild(_overlay);
            _sound = new(); AddChild(_sound);
            _sound.AbilityCueObserved106 = value => _audio.Add(new { Case = _name, Cue = value });
            StartCase();
        }
        catch (Exception error) { Fail(error); }
    }

    private void StartCase()
    {
        if (_case == Cases.Length) { Finish(); return; }
        var fixture = Cases[_case]; _name = fixture.Name; _playback.Cancel();
        for (uint seed = 0; seed < 128; seed++)
        {
            var own = Member(1, 266, fixture.Player, fixture.Nickname);
            var foe = Member(2, 268, fixture.Foe, "Cascoon");
            _party = new([own]); _party.SelectActive(0); _random = new(seed);
            var session = new PartyBattleSession(_party, foe.Pokemon, [MoveId.Harden], deferVictoryRewards: true);
            session.Battle.SwitchOpponent(foe);
            CampaignBattleSnapshot Snapshot(long revision) => new("ability106:" + _name, revision,
                "Actions", 0, true, 0, 0, "Choose an action.", own.Pokemon.Species, foe.Pokemon.Species,
                20, 20, session.Battle.PlayerHp, own.MaxHp, session.Battle.OpponentHp, foe.MaxHp,
                [new(MoveId.Harden, "Harden", session.Battle.PlayerPp[MoveId.Harden], 30)], null, _random.Capture())
            { PlayerIdentity003 = 1, OpponentIdentity003 = 2, PlayerName = own.Nickname, OpponentName = foe.Nickname,
                PlayerStatus = session.Battle.PlayerStatus.Condition, OpponentStatus = session.Battle.OpponentStatus.Condition };
            var before = Snapshot(1);
            var beforeParty = _party.Slots.ToArray();
            var turn = fixture.Response ? session.ResolveOpponentResponse(MoveId.Harden, ref _random)
                : session.ResolveTurn(MoveId.Harden, ref _random, MoveId.Harden);
            int[] cured = (turn.EndTurnAbilities106 ?? []).Where(row => row.Check.Cured).Select(row => row.Actor).ToArray();
            if (!cured.SequenceEqual(fixture.Cured)) continue;
            _confirmed = _random.Capture(); _after = Snapshot(2);
            _partyConfirmed = JsonSerializer.Serialize(_party.Slots);
            _results.Add(new { Case = _name, PreparedSeed = seed, Turn = turn, Party = _party.Slots.ToArray(),
                Before = before, After = _after, RNG = _confirmed, ExpectedCured = fixture.Cured });
            _playback.Observe(before, false, battleScenes: false); _playback.CompleteForTest();
            _playback.Commit(before, _after, turn, beforeParty: beforeParty, afterParty: _party.Slots);
            Render(); return;
        }
        throw new InvalidOperationException("No source seed for the declared ability component fixture.");
    }

    private void Render()
    {
        var sample = _playback.Sample;
        _overlay.Visual003 = sample; _overlay.Present(sample.Snapshot ?? _after);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_capturing || _finishing) return;
        try
        {
            if (_random.Capture() != _confirmed || JsonSerializer.Serialize(_party.Slots) != _partyConfirmed)
                throw new InvalidOperationException("Ability presentation changed the confirmed Party or RNG.");
            var sample = _playback.Sample; Render();
            if (sample.AbilityPopups106?.Any(view => Samples.Contains(view.Tick)) == true)
            { Capture(sample); return; }
            if (!_playback.Busy && sample.AbilityPopups106 is null)
            {
                if (sample.Snapshot != _after) throw new InvalidOperationException("Ability continuation did not settle.");
                _case++; StartCase(); return;
            }
            _sound.ObserveBattleMove008(sample, 1);
            if (!_playback.ConfirmMessage()) _playback.Advance();
        }
        catch (Exception error) { Fail(error); }
    }

    private async void Capture(BattleVisualSample003 sample)
    {
        _capturing = true;
        try
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            string suffix = string.Join("-", sample.AbilityPopups106!.Select(view => $"{view.Actor}-{view.Tick:D3}"));
            string label = _name + "-" + suffix;
            using var image = _view.GetTexture().GetImage();
            if (image.SavePng(Path.Combine(_output, label + ".png")) != Error.Ok) throw new IOException(label);
            var geometry = _overlay.Geometry.ToArray();
            _overlay.Visual003 = sample with { AbilityPopups106 = null };
            _overlay.Present(sample.Snapshot);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using var background = _view.GetTexture().GetImage();
            if (background.SavePng(Path.Combine(_output, label + "-base.png")) != Error.Ok) throw new IOException(label);
            Render();
            _frames.Add(new { Case = _name, Label = label, sample.Tick, sample.Snapshot,
                Popups = sample.AbilityPopups106, Geometry = geometry });
            _sound.ObserveBattleMove008(sample, 1);
            _playback.Advance();
        }
        catch (Exception error) { Fail(error); }
        finally { _capturing = false; }
    }

    private async void Finish()
    {
        _finishing = true;
        try
        {
            File.WriteAllText(Path.Combine(_output, "ability106.json"), JsonSerializer.Serialize(new
            { Status = "PASS_DIRECTED_COMPONENT_FIXTURES", Results = _results, Frames = _frames, Audio = _audio,
                AutonomousGameplay = "NOT_TESTED", Note = "Prepared poisoned cocoon members; actual PartyBattleSession and source ability rules." }));
            ulong deadline = Time.GetTicksMsec() + 3000;
            while (_sound.CuesBusy005 && Time.GetTicksMsec() < deadline)
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            if (_sound.CuesBusy005) throw new InvalidOperationException("Ability audio did not drain.");
            _sound.PrepareProcessShutdown005();
            await ToSignal(GetTree().CreateTimer(0.2), SceneTreeTimer.SignalName.Timeout);
            GetTree().Quit();
        }
        catch (Exception error) { Fail(error); }
    }
    private void Fail(Exception error) { _finishing = true; _sound?.PrepareProcessShutdown005(); GD.PushError(error.ToString()); GetTree().Quit(1); }
}
