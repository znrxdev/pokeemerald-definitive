#if DEBUG
using System.Security.Cryptography;
using System.Text.Json;
using Emerald.Application;
using Emerald.Core;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private bool _ownerFramePending;
    private int _ownerMenuStep, _ownerWildStage, _ownerTrainerStage;
    private string? _ownerInputSha;
    private readonly List<object> _ownerFrames = [];
    private readonly Dictionary<long, string> _flowerSamples = [];
    private static readonly (Key Key, string Page, string? Selected)[] OwnerMenuSteps =
    [
        (Key.Enter, "Pause", "POKéDEX"),
        (Key.Down, "Pause", "POKéMON"),
        (Key.Z, "Party", null),
        (Key.X, "Pause", "POKéMON"),
        (Key.Z, "Party", null),
        (Key.X, "Pause", "POKéMON"),
        (Key.Down, "Pause", "BAG"),
        (Key.Z, "Bag", null),
        (Key.X, "Pause", "BAG"),
        (Key.Z, "Bag", null),
        (Key.X, "Pause", "BAG"),
        (Key.X, "Closed", null),
        (Key.Enter, "Pause", "POKéDEX"),
        (Key.X, "Closed", null)
    ];

    private async void CaptureOwnerFrame(string label, object state)
    {
        _ownerFramePending = true;
        try
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            Directory.CreateDirectory(_evidence!);
            string name = label + ".png";
            using var image = _viewport.GetTexture().GetImage();
            if (image.SavePng(Path.Combine(_evidence!, name)) != Error.Ok)
                throw new IOException("Unable to save owner playtest frame.");
            _ownerFrames.Add(new { Label = label, Image = name, State = state,
                Geometry = _trainerOverlay!.Geometry.ToArray() });
        }
        catch (Exception error) { Fail(error); }
        finally { _ownerFramePending = false; }
    }

    private bool ObserveOwnerTrainerSkip()
    {
        var sample = _battleVisual.Sample;
        if (_ownerTrainerStage == 0 && sample.Event?.Kind == BattleVisualKind.TrainerEntrance && sample.Tick == 60)
        {
            _ownerTrainerStage = 1;
            CaptureOwnerFrame("trainer-sliding", new { sample.Tick, sample.TrainerSymbol, sample.Snapshot!.RandomState });
            return true;
        }
        if (_ownerTrainerStage == 1)
        {
            TrainerProofKey(Key.Z);
            var skipped = _battleVisual.Sample;
            if (skipped.Event?.Kind is not (BattleVisualKind.TrainerPartySummary or BattleVisualKind.Message) ||
                skipped.Tick != 0 || sample.Snapshot!.RandomState != _session.GameState.RandomState)
                throw new InvalidOperationException("The trainer shortcut crossed another presentation or RNG boundary.");
            _ownerTrainerStage = 2;
            CaptureOwnerFrame("trainer-skipped", new { skipped.Tick, skipped.TrainerSymbol, skipped.Snapshot!.RandomState });
            return true;
        }
        if (_ownerTrainerStage == 2 && sample.Event?.MessageTag == "TrainerChallenge")
        {
            if (!_battleVisual.WaitingForConfirmation) throw new InvalidOperationException("Trainer challenge lost its confirmation.");
            _ownerTrainerStage = 3;
            CaptureOwnerFrame("trainer-challenge", new { sample.Tick, sample.TrainerSymbol, sample.Snapshot!.RandomState });
            return true;
        }
        return false;
    }

    private void DriveOwnerWildProof()
    {
        var world = _session.Snapshot;
        if (world is not { Map: "MAP_ROUTE102", Y: 5, X: 38 or 39 })
            throw new InvalidOperationException("The owner playtest proof uses two ordinary Route 102 grass tiles.");
        var menu = _session.Events!.Menus!;
        bool step = _route102ProofFrames % 8 == 0;
        _ownerInputSha ??= ProfileProofSaveHash();
        if (_ownerMenuStep < OwnerMenuSteps.Length)
        {
            if (!step || _ownerMenuStep == 0 && _session.SaveBlockedReason is not null) return;
            var expectation = OwnerMenuSteps[_ownerMenuStep++];
            var random = _session.GameState.RandomState;
            TrainerProofKey(expectation.Key);
            var view = menu.Snapshot;
            string? selected = view.Page == "Pause" ? view.Entries[view.Selection] : null;
            if (view.Page != expectation.Page || selected != expectation.Selected || random != _session.GameState.RandomState)
                throw new InvalidOperationException("The menu did not restore the actual parent action.");
            if (_ownerMenuStep is 1 or 4 or 9 or 13)
                CaptureOwnerFrame("menu-" + _ownerMenuStep, new { view.Page, Selected = selected, view.Selection });
            return;
        }

        if (_session.WildMenu is { } wild)
        {
            Inject(null);
            var sample = _battleVisual.Sample;
            var raw = wild.Snapshot;
            if (sample.Event is { Kind: BattleVisualKind.WildEntrance, NativeWild: not null } && sample.Tick == 60 && _ownerWildStage == 0)
            {
                _ownerWildStage = 1;
                CaptureOwnerFrame("wild-sliding", new { sample.Tick, raw.RandomState });
                return;
            }
            if (_ownerWildStage == 1)
            {
                TrainerProofKey(Key.X);
                if (_battleVisual.Sample.Tick != sample.Tick) throw new InvalidOperationException("Cancel skipped the entrance.");
                TrainerProofKey(Key.Z);
                var skipped = _battleVisual.Sample;
                if (skipped.Tick != 120 || skipped.Event?.Id != sample.Event?.Id || raw.RandomState != _session.GameState.RandomState)
                    throw new InvalidOperationException("Confirm failed to skip only the wild slide.");
                _ownerWildStage = 2;
                CaptureOwnerFrame("wild-skipped", new { skipped.Tick, raw.RandomState });
                return;
            }
            if (sample.Event?.Kind == BattleVisualKind.AppearanceMessage && _ownerWildStage == 2)
            {
                _ownerWildStage = 3;
                CaptureOwnerFrame("wild-appearance", new { sample.Tick, sample.Snapshot!.Message, raw.RandomState });
                return;
            }
            if (_battleVisual.Busy)
            {
                if (step && _battleVisual.WaitingForConfirmation) TrainerProofKey(Key.Z);
                return;
            }
            if (!step) return;
            if (_ownerWildStage == 3 && raw.Phase == "Actions")
            {
                TrainerProofKey(Key.Z);
                _ownerWildStage = 4;
                CaptureOwnerFrame("move-info-key", new { raw.RandomState });
                return;
            }
            if (_ownerWildStage == 4 && raw.Phase == "Moves")
            {
                var physical = Enum.Parse<Key>(_productBindings.L);
                TrainerProofKey(physical);
                if (_trainerOverlay?.MoveInfoOpen != true) throw new InvalidOperationException("The MOVE INFO key did not open its actual panel.");
                _ownerWildStage = 5;
                CaptureOwnerFrame("move-info-open", new { raw.RandomState });
                return;
            }
            if (_ownerWildStage == 5 && raw.Phase == "Moves")
            {
                TrainerProofKey(Key.X);
                TrainerProofKey(Key.X);
                if (wild.Snapshot.Phase != "Actions" || raw.RandomState != _session.GameState.RandomState)
                    throw new InvalidOperationException("MOVE INFO changed the battle choice or RNG.");
                _ownerWildStage = 6;
                return;
            }
            if (_ownerWildStage >= 6)
            {
                if (raw.Phase == "Actions")
                    TrainerProofKey(raw.ActionSelection == 3 ? Key.Z : raw.ActionSelection < 2 ? Key.Down : Key.Right);
                else if (raw.Outcome == "Escaped" && _ownerWildStage == 6)
                {
                    _ownerWildStage = 7;
                    CaptureOwnerFrame("escape-message", new { raw.Message, raw.RandomState, raw.Outcome });
                }
                else TrainerProofKey(Key.Z);
            }
            return;
        }
        if (_battleVisual.Busy) return;
        if (_ownerWildStage == 7)
        {
            if (_session.WildRequiresNeutralInput || _session.SaveBlockedReason is not null) return;
            if (_session.LastWildResults.Count(result => result is { Accepted: true, Escape.Success: true }) != 1 ||
                _ownerInputSha != ProfileProofSaveHash() ||
                new[] { 16L, 32L, 48L }.Select(at => _flowerSamples.GetValueOrDefault(at)).Distinct().Count() != 3 ||
                _flowerSamples.Count != 3)
                throw new InvalidOperationException("Escape, save isolation or ambient animation gate failed.");
            WriteOwnerProof(new { Status = "PASS_OWNER_WILD_INPUT", Frames = _ownerFrames,
                FlowerFrames = _flowerSamples, MenuSteps = _ownerMenuStep, SaveSha256 = _ownerInputSha,
                Escapes = _session.LastWildResults, Runtime = "Directed inputs through the product" });
            FinishPokedexProcess();
            return;
        }
        var ambient = _nodes[world.Map].GetNode<AmbientMapAnimation>("AmbientAnimation136");
        long tick = ambient.State.Ticks;
        if (tick <= 48)
        {
            if (tick is 16 or 32 or 48)
                _flowerSamples.TryAdd(tick, Convert.ToHexString(SHA256.HashData(ambient.State.AtlasRgba)));
            return;
        }
        if (world.Phase == "Idle" && _session.Lifecycle?.InputLocked != true)
            Inject((world.X == 39 ? Facing.Left : Facing.Right).ToString());
    }

    private void WriteOwnerProof(object result)
    {
        using var file = File.Open(Path.Combine(_evidence!, "owner-playtest101.json"), FileMode.CreateNew);
        JsonSerializer.Serialize(file, result, new JsonSerializerOptions { WriteIndented = true });
    }
}
#endif
