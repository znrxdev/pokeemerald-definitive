using Godot;
using Emerald.Application;
using System.Text.Json;
using File = System.IO.File;

public partial class TraversalHost
{
    private TrainerBattleMenu098? _trainerMenu;
    private BattleOverlay066? _trainerOverlay;
    private CampaignServicesOverlay001? _battleBagOverlay005;
    private string? _trainerProofMode;
    private string? _trainerProofExecution;
    private int _trainerProofReturns;
    private bool _trainerProofStarted, _trainerProofBattleSeen, _trainerProofBusy, _trainerProofCaptured;
    private bool _trainerProofExperienceCaptured;
    private bool _trainerRolloutProof;
    private readonly List<byte> _automaticRolloutAttempts = [];
    private readonly List<object> _trainerProofSignals = [];
    private string? _trainerProofPartyBefore;
    private Emerald.Core.Sfc32State _trainerProofRandomBefore;

    private TrainerDevelopmentStart? ReadTrainerDevelopmentStart(string[] args)
    {
        ReadBreakthroughArguments(args);
        _trainerProofMode = _gameSaveProof == "write" ? "win" : args.FirstOrDefault(a => a.StartsWith("--trainer-integration-proof="))?.Split('=', 2)[1];
        string? path = args.FirstOrDefault(a => a.StartsWith("--trainer-start="))?.Split('=', 2)[1];
        _trainerRolloutProof = args.Contains("--trainer-rollout-proof");
        if (_trainerRolloutProof && (_trainerProofMode != "win" || path is null
            || !args.Any(a => a.StartsWith("--save-dir=")) || !args.Any(a => a.StartsWith("--evidence-dir="))))
            throw new ArgumentException("Rollout proof requires a private trainer start, save directory and evidence.");
        if (_trainerProofMode is not null && _trainerProofMode is not ("win" or "loss" or "error"))
            throw new ArgumentException("Unknown directed trainer proof.");
        if (path is null && _trainerProofMode is not null)
            path = $"res://Fixtures/canonical-trainer-{_trainerProofMode}.json";
        if (_breakthroughProof is not null && path is null)
            path = "res://Fixtures/breakthrough-001.json";
        return path is null ? null : TrainerDevelopmentStart.Read(Godot.FileAccess.GetFileAsString(path));
    }

    private void SetupTrainerPresentation()
    {
        if (_session.Events is null)
            return;
        _trainerMenu = new(_session.Events, _session.GameState.PlayerIdentity, _session.PlayerName, (PlayerAvatar)_session.PlayerGender);
        _trainerOverlay = new()
        {
            MouseFilter = MouseFilterEnum.Ignore
        };
        var battleLayer = new CanvasLayer { Name = "BattlePresentationLayer", Layer = 100 };
        _viewport.AddChild(battleLayer);
        battleLayer.AddChild(_trainerOverlay);
        _trainerOverlay.Present(null);
        var bagLayer = new CanvasLayer { Layer = 101 };
        _viewport.AddChild(bagLayer);
        _battleBagOverlay005 = new();
        bagLayer.AddChild(_battleBagOverlay005);
        InitializeBattleVisual003();
        _trainerProofPartyBefore = JsonSerializer.Serialize(_session.Party.Snapshot());
        _trainerProofRandomBefore = _session.GameState.RandomState;
    }

    private bool HandleTrainerKeyCore003(Key code)
    {
        if (_session.WildMenu is { } wild)
        {
            var before = wild.Snapshot.Party005;
            CampaignBattleCommand? c = code switch
            {
                Key.Up or Key.W => CampaignBattleCommand.Up,
                Key.Down or Key.S => CampaignBattleCommand.Down,
                Key.Left or Key.A => CampaignBattleCommand.Left,
                Key.Right or Key.D => CampaignBattleCommand.Right,
                Key.Z or Key.Enter or Key.Space => CampaignBattleCommand.Confirm,
                Key.X or Key.Escape => CampaignBattleCommand.Cancel,
                Key.Shift => CampaignBattleCommand.ToggleMega,
                _ => null
            };
            if (c is { } wildCommand)
            {
                string owner = wild.Snapshot.ExecutionId;
                _session.SubmitWildCommand(owner, wild.Snapshot.Revision, wildCommand);
                PlayBattlePartyCue005(owner, before, _session.WildMenu?.Snapshot.Party005);
            }
            return true;
        }
        if (HandleCampaignSceneKey(code))
            return true;
        if (_session.Events?.TrainerBattles?.Phase == TrainerCampaignPhase098.DefeatText)
            return false;
        if (_trainerMenu?.Snapshot is not { } snapshot)
            return false;
        CampaignBattleCommand? command = code switch
        {
            Key.Up or Key.W => CampaignBattleCommand.Up,
            Key.Down or Key.S => CampaignBattleCommand.Down,
            Key.Left or Key.A => CampaignBattleCommand.Left,
            Key.Right or Key.D => CampaignBattleCommand.Right,
            Key.Z or Key.Enter or Key.Space => CampaignBattleCommand.Confirm,
            Key.X or Key.Escape => CampaignBattleCommand.Cancel,
            Key.Shift => CampaignBattleCommand.ToggleMega,
            _ => null
        };
        if (command.HasValue)
        {
            _trainerMenu.Handle(snapshot.ExecutionId, snapshot.Revision, command.Value);
            PlayBattlePartyCue005(snapshot.ExecutionId, snapshot.Party005, _trainerMenu.Snapshot?.Party005);
        }
        return true; // Battle owns keyboard focus, including diagnostic scene shortcuts.
    }

    private void TrainerProofKey(Key code)
    {
        code = ProductControls001.Physical(_productBindings, code);
        // Godot's RefCounted input wrappers must outlive the flush, then release
        // deterministically; leaving the final key pair to GC can leak on quit.
        using var down = new InputEventKey { PhysicalKeycode = code, Keycode = code, Pressed = true };
        using var up = new InputEventKey { PhysicalKeycode = code, Keycode = code, Pressed = false };
        Input.ParseInputEvent(down);
        Input.ParseInputEvent(up);
        Input.FlushBufferedEvents();
    }

    private void DriveTrainerIntegrationProof(long tick)
    {
        if (_trainerProofMode is null || _trainerProofBusy || tick % 10 != 0)
            return;
        if (tick > 1800)
            throw new InvalidOperationException("Directed canonical trainer proof timed out.");
        var events = _session.Events!;
        if (!_trainerProofStarted)
        {
            _trainerProofStarted = true;
            TrainerProofKey(Key.Z);
            _trainerProofExecution = events.Snapshot.ExecutionId;
            _trainerProofSignals.Add(new
            {
                tick,
                kind = "OriginalNpcInteraction",
                events.Snapshot
            });
            if (_trainerProofMode == "error")
            {
                FinishTrainerIntegrationProof();
                return;
            }
            Capture("trainer-intro");
            return;
        }
        if (_trainerMenu?.Snapshot is { } battle)
        {
            if (!_trainerProofExperienceCaptured && battle.PlayerExperience is { } experience && experience.Total > experience.LevelStart)
            {
                _trainerProofExperienceCaptured = true;
                _trainerProofSignals.Add(new
                {
                    tick,
                    kind = "RealExperienceProgress",
                    experience,
                    battle.PlayerLevel,
                    pixels = BattleLayout001.ExperienceFill(experience, BattleLayout001.ExperienceInnerWidth)
                });
                Capture("trainer-exp-progress");
            }
            if (!_trainerProofBattleSeen)
            {
                _trainerProofBattleSeen = true;
                _trainerProofSignals.Add(new
                {
                    tick,
                    kind = "BattleVisible",
                    battle
                });
            }
            if (!_trainerProofCaptured)
            {
                _trainerProofSignals.Add(new
                {
                    tick,
                    kind = "BattlePresentationGeometry",
                    geometry = JsonSerializer.SerializeToElement(_trainerOverlay!.Geometry)
                });
                Capture("trainer-battle");
                _trainerProofCaptured = true;
            }
            TrainerProofKey(Key.Z);
            return; // Actual menu/input path, no injected result.
        }
        if (events.Snapshot.Dialogue is not null)
        {
            TrainerProofKey(Key.Z);
            return;
        }
        if (!events.IsActive)
        {
            _trainerProofReturns++;
            _trainerProofSignals.Add(new
            {
                tick,
                kind = "WorldReturned",
                events.Snapshot,
                party = _session.Party.Snapshot(),
                random = _session.GameState.RandomState,
                money = _session.GameState.Wallet.Money
            });
            if (_trainerProofMode == "win" && _trainerProofReturns == 1)
            {
                TrainerProofKey(Key.Z);
                return;
            } // Same authentic defeated NPC; no second reward.
            FinishTrainerIntegrationProof();
        }
    }

    private async void FinishTrainerIntegrationProof()
    {
        if (_gameSaveProof == "write")
        {
            FinishGameSaveWriteProof();
            return;
        }
        _trainerProofBusy = true;
        _finishing = true;
        try
        {
            var events = _session.Events!;
            bool error = _trainerProofMode == "error", won = _trainerProofMode == "win";
            var afterParty = JsonSerializer.Serialize(_session.Party.Snapshot());
            bool expected = !events.IsActive && !events.Snapshot.InputLocked
                && _session.Snapshot is { Map: "MAP_ROUTE102", X: 25, Y: 16 }
                && (error ? (events.Snapshot.LastResult.StartsWith("EventFailed") || events.Snapshot.LastResult.StartsWith("UnsupportedEvent")) && afterParty == _trainerProofPartyBefore
                    && _session.GameState.RandomState == _trainerProofRandomBefore
                    : _trainerProofBattleSeen && (won ? _session.GameState.Wallet.Money == 64
                        && events.Snapshot.Flags.Contains("FLAG_NATIVE_BIT_1895") && _trainerProofReturns == 2
                        : _session.Party.Active!.IsFainted && _session.GameState.Wallet.Money == 0
                            && !events.Snapshot.Flags.Contains("FLAG_NATIVE_BIT_1895")));
            if (_trainerRolloutProof)
            {
                var slot = _session.Party.Active!.Moves.Single(m => m.MoveId == (int)Emerald.Battle.MoveId.Rollout);
                expected &= slot.CurrentPp == slot.MaxPp - 1 && _automaticRolloutAttempts.Count >= 2
                    && _automaticRolloutAttempts.Select(attempt => (int)attempt)
                        .SequenceEqual(Enumerable.Range(2, _automaticRolloutAttempts.Count));
            }
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            if (_evidence is null)
                throw new InvalidOperationException("A directed proof requires a fresh evidence directory.");
            Directory.CreateDirectory(_evidence);
            _viewport.GetTexture().GetImage().SavePng(Path.Combine(_evidence, "world-return-view.png"));
            File.WriteAllText(Path.Combine(_evidence, "trainer-integration-result.json"), JsonSerializer.Serialize(new
            {
                maxFps = Engine.MaxFps,
                observedFps = Engine.GetFramesPerSecond(),
                physicsTicksPerSecond = Engine.PhysicsTicksPerSecond,
                status = expected ? "PASS" : "FAIL",
                kind = "DIRECTED_RUNTIME_NOT_AUTONOMOUS_GAMEPLAY",
                mode = _trainerProofMode,
                host = "Canonical TraversalHost + OverworldSessionOwner",
                execution = _trainerProofExecution,
                world = _session.Snapshot,
                events = events.Snapshot,
                party = _session.Party.Snapshot(),
                random = _session.GameState.RandomState,
                money = _session.GameState.Wallet.Money,
                battleSeen = _trainerProofBattleSeen,
                returns = _trainerProofReturns,
                observations = _trainerProofSignals,
                automaticRolloutAttempts = _trainerRolloutProof ? _automaticRolloutAttempts.Select(attempt => (int)attempt).ToArray() : null,
                lossPolicy = "Confirmed defeat keeps fainted party; canonical full whiteout/recovery remains PARTIAL."
            }, new JsonSerializerOptions { WriteIndented = true }));
            GD.Print("CANONICAL_TRAINER_INTEGRATION " + (expected ? "PASS " : "FAIL ") + _trainerProofMode);
            GetTree().Quit(expected ? 0 : 1);
        }
        catch (Exception ex) { GD.PushError(ex.ToString()); GetTree().Quit(1); }
    }
}
