using Godot;
using Emerald.Application;
using System.Text.Json;
using File = System.IO.File;

public partial class TraversalHost
{
    private string? _trainerProofMode;
    private string? _trainerProofExecution;
    private int _trainerProofReturns;
    private bool _trainerProofStarted;
    private bool _trainerProofBattleSeen;
    private bool _trainerProofBusy;
    private bool _trainerProofCaptured;
    private bool _trainerProofExperienceCaptured;
    private bool _trainerRolloutProof;
    private readonly List<byte> _automaticRolloutAttempts = [];
    private readonly List<object> _trainerProofSignals = [];
    private string? _trainerProofPartyBefore;
    private Emerald.Core.Sfc32State _trainerProofRandomBefore;

    private TrainerDevelopmentStart? ReadTrainerDevelopmentStart(string[] args)
    {
        ReadBreakthroughArguments(args);
        _trainerProofMode = _gameSaveProof == "write"
            ? "win"
            : ToolArgument(args, "--trainer-integration-proof=");
        string? path = ToolArgument(args, "--trainer-start=");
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

    private void CaptureTrainerBaseline()
    {
        if (_trainerProofMode is null)
            return;
        _trainerProofPartyBefore = JsonSerializer.Serialize(_session.Party.Snapshot());
        _trainerProofRandomBefore = _session.GameState.RandomState;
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

    private bool TrainerResultMatches(WorldEventSession events)
    {
        if (events.IsActive || events.Snapshot.InputLocked ||
            _session.Snapshot is not { Map: "MAP_ROUTE102", X: 25, Y: 16 })
            return false;

        var result = events.Snapshot;
        bool rewarded = result.Flags.Contains("FLAG_NATIVE_BIT_1895");
        return _trainerProofMode switch
        {
            "error" => (result.LastResult.StartsWith("EventFailed") || result.LastResult.StartsWith("UnsupportedEvent"))
                && JsonSerializer.Serialize(_session.Party.Snapshot()) == _trainerProofPartyBefore
                && _session.GameState.RandomState == _trainerProofRandomBefore,
            "win" => _trainerProofBattleSeen && rewarded && _trainerProofReturns == 2 &&
                _session.GameState.Wallet.Money == 64,
            "loss" => _trainerProofBattleSeen && !rewarded && _session.Party.Active!.IsFainted &&
                _session.GameState.Wallet.Money == 0,
            _ => false
        };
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
            bool expected = TrainerResultMatches(events);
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
            using var image = _viewport.GetTexture().GetImage();
            image.SavePng(Path.Combine(_evidence, "world-return-view.png"));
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
        catch (Exception ex)
        {
            GD.PushError(ex.ToString());
            GetTree().Quit(1);
        }
    }
}
