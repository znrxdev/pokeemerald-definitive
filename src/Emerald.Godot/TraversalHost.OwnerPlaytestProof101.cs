#if DEBUG
using System.Security.Cryptography;
using System.Text.Json;
using Emerald.Application;
using Emerald.Core;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private bool _ownerFramePending101;
    private int _ownerMenuStep101, _ownerWildStage101, _ownerTrainerStage101;
    private string? _ownerInputSha101;
    private readonly List<object> _ownerFrames101 = [];
    private readonly Dictionary<long, string> _flowerSamples101 = [];
    private static readonly (Key Key, string Page, string? Selected)[] OwnerMenuSteps101 =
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

    private async void CaptureOwnerFrame101(string label, object state)
    {
        _ownerFramePending101 = true;
        try
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            Directory.CreateDirectory(_evidence!);
            string name = label + ".png";
            using var image = _viewport.GetTexture().GetImage();
            if (image.SavePng(Path.Combine(_evidence!, name)) != Error.Ok)
                throw new IOException("Unable to save owner playtest frame.");
            _ownerFrames101.Add(new { Label = label, Image = name, State = state,
                Geometry = _trainerOverlay!.Geometry.ToArray() });
        }
        catch (Exception error) { Fail(error); }
        finally { _ownerFramePending101 = false; }
    }

    private bool ObserveOwnerTrainerSkip101()
    {
        var sample = _battleVisual003.Sample;
        if (_ownerTrainerStage101 == 0 && sample.Event?.Kind == BattleVisualKind003.TrainerEntrance && sample.Tick == 60)
        {
            _ownerTrainerStage101 = 1;
            CaptureOwnerFrame101("trainer-sliding", new { sample.Tick, sample.TrainerSymbol, sample.Snapshot!.RandomState });
            return true;
        }
        if (_ownerTrainerStage101 == 1)
        {
            TrainerProofKey(Key.Z);
            var skipped = _battleVisual003.Sample;
            if (skipped.Event?.Kind is not (BattleVisualKind003.TrainerPartySummary002 or BattleVisualKind003.Message) ||
                skipped.Tick != 0 || sample.Snapshot!.RandomState != _session.GameState.RandomState)
                throw new InvalidOperationException("The trainer shortcut crossed another presentation or RNG boundary.");
            _ownerTrainerStage101 = 2;
            CaptureOwnerFrame101("trainer-skipped", new { skipped.Tick, skipped.TrainerSymbol, skipped.Snapshot!.RandomState });
            return true;
        }
        if (_ownerTrainerStage101 == 2 && sample.Event?.MessageTag008 == "TrainerChallenge")
        {
            if (!_battleVisual003.WaitingForConfirmation) throw new InvalidOperationException("Trainer challenge lost its confirmation.");
            _ownerTrainerStage101 = 3;
            CaptureOwnerFrame101("trainer-challenge", new { sample.Tick, sample.TrainerSymbol, sample.Snapshot!.RandomState });
            return true;
        }
        return false;
    }

    private void DriveOwnerWildProof101()
    {
        var world = _session.Snapshot;
        if (world is not { Map: "MAP_ROUTE102", Y: 5, X: 38 or 39 })
            throw new InvalidOperationException("The owner playtest proof uses two ordinary Route 102 grass tiles.");
        var menu = _session.Events!.Menus001!;
        bool step = _route102ProofFrames % 8 == 0;
        _ownerInputSha101 ??= ProfileProofSaveHash002();
        if (_ownerMenuStep101 < OwnerMenuSteps101.Length)
        {
            if (!step || _ownerMenuStep101 == 0 && _session.SaveBlockedReason is not null) return;
            var expectation = OwnerMenuSteps101[_ownerMenuStep101++];
            var random = _session.GameState.RandomState;
            TrainerProofKey(expectation.Key);
            var view = menu.Snapshot;
            string? selected = view.Page == "Pause" ? view.Entries[view.Selection] : null;
            if (view.Page != expectation.Page || selected != expectation.Selected || random != _session.GameState.RandomState)
                throw new InvalidOperationException("The menu did not restore the actual parent action.");
            if (_ownerMenuStep101 is 1 or 4 or 9 or 13)
                CaptureOwnerFrame101("menu-" + _ownerMenuStep101, new { view.Page, Selected = selected, view.Selection });
            return;
        }

        if (_session.WildMenu is { } wild)
        {
            Inject(null);
            var sample = _battleVisual003.Sample;
            var raw = wild.Snapshot;
            if (sample.Event is { Kind: BattleVisualKind003.WildEntrance, NativeWild002: not null } && sample.Tick == 60 && _ownerWildStage101 == 0)
            {
                _ownerWildStage101 = 1;
                CaptureOwnerFrame101("wild-sliding", new { sample.Tick, raw.RandomState });
                return;
            }
            if (_ownerWildStage101 == 1)
            {
                TrainerProofKey(Key.X);
                if (_battleVisual003.Sample.Tick != sample.Tick) throw new InvalidOperationException("Cancel skipped the entrance.");
                TrainerProofKey(Key.Z);
                var skipped = _battleVisual003.Sample;
                if (skipped.Tick != 120 || skipped.Event?.Id != sample.Event?.Id || raw.RandomState != _session.GameState.RandomState)
                    throw new InvalidOperationException("Confirm failed to skip only the wild slide.");
                _ownerWildStage101 = 2;
                CaptureOwnerFrame101("wild-skipped", new { skipped.Tick, raw.RandomState });
                return;
            }
            if (sample.Event?.Kind == BattleVisualKind003.AppearanceMessage && _ownerWildStage101 == 2)
            {
                _ownerWildStage101 = 3;
                CaptureOwnerFrame101("wild-appearance", new { sample.Tick, sample.Snapshot!.Message, raw.RandomState });
                return;
            }
            if (_battleVisual003.Busy)
            {
                if (step && _battleVisual003.WaitingForConfirmation) TrainerProofKey(Key.Z);
                return;
            }
            if (!step) return;
            if (_ownerWildStage101 == 3 && raw.Phase == "Actions")
            {
                TrainerProofKey(Key.Z);
                _ownerWildStage101 = 4;
                CaptureOwnerFrame101("move-info-key", new { raw.RandomState });
                return;
            }
            if (_ownerWildStage101 == 4 && raw.Phase == "Moves")
            {
                var physical = Enum.Parse<Key>(_productBindings.L);
                TrainerProofKey(physical);
                if (_trainerOverlay?.MoveInfoOpen013 != true) throw new InvalidOperationException("The MOVE INFO key did not open its actual panel.");
                _ownerWildStage101 = 5;
                CaptureOwnerFrame101("move-info-open", new { raw.RandomState });
                return;
            }
            if (_ownerWildStage101 == 5 && raw.Phase == "Moves")
            {
                TrainerProofKey(Key.X);
                TrainerProofKey(Key.X);
                if (wild.Snapshot.Phase != "Actions" || raw.RandomState != _session.GameState.RandomState)
                    throw new InvalidOperationException("MOVE INFO changed the battle choice or RNG.");
                _ownerWildStage101 = 6;
                return;
            }
            if (_ownerWildStage101 >= 6)
            {
                if (raw.Phase == "Actions")
                    TrainerProofKey(raw.ActionSelection == 3 ? Key.Z : raw.ActionSelection < 2 ? Key.Down : Key.Right);
                else if (raw.Outcome == "Escaped" && _ownerWildStage101 == 6)
                {
                    _ownerWildStage101 = 7;
                    CaptureOwnerFrame101("escape-message", new { raw.Message, raw.RandomState, raw.Outcome });
                }
                else TrainerProofKey(Key.Z);
            }
            return;
        }
        if (_battleVisual003.Busy) return;
        if (_ownerWildStage101 == 7)
        {
            if (_session.WildRequiresNeutralInput || _session.SaveBlockedReason is not null) return;
            if (_session.LastWildResults.Count(result => result is { Accepted: true, Escape.Success: true }) != 1 ||
                _ownerInputSha101 != ProfileProofSaveHash002() ||
                new[] { 16L, 32L, 48L }.Select(at => _flowerSamples101.GetValueOrDefault(at)).Distinct().Count() != 3 ||
                _flowerSamples101.Count != 3)
                throw new InvalidOperationException("Escape, save isolation or ambient animation gate failed.");
            WriteOwnerProof101(new { Status = "PASS_OWNER_WILD_INPUT", Frames = _ownerFrames101,
                FlowerFrames = _flowerSamples101, MenuSteps = _ownerMenuStep101, SaveSha256 = _ownerInputSha101,
                Escapes = _session.LastWildResults, Runtime = "Directed inputs through the product" });
            FinishPokedexProcess002();
            return;
        }
        var ambient = _nodes[world.Map].GetNode<AmbientMapAnimation136>("AmbientAnimation136");
        long tick = ambient.State.Ticks;
        if (tick <= 48)
        {
            if (tick is 16 or 32 or 48)
                _flowerSamples101.TryAdd(tick, Convert.ToHexString(SHA256.HashData(ambient.State.AtlasRgba)));
            return;
        }
        if (world.Phase == "Idle" && _session.Lifecycle?.InputLocked != true)
            Inject((world.X == 39 ? Facing.Left : Facing.Right).ToString());
    }

    private void WriteOwnerProof101(object result)
    {
        using var file = File.Open(Path.Combine(_evidence!, "owner-playtest101.json"), FileMode.CreateNew);
        JsonSerializer.Serialize(file, result, new JsonSerializerOptions { WriteIndented = true });
    }
}
#endif
