#if DEBUG
using System.Security.Cryptography;
using System.Text.Json;
using Emerald.Application;
using Emerald.Battle;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private string? _route102ProofMode;
    private int _route102ProofFrames;
    private bool _route102Captured, _route102GrassTarget;
    private bool _route102ApproachCaptured, _route102TrainerCaptured;

    private void DriveRoute102Proof002()
    {
        _route102ProofMode ??= OS.GetCmdlineUserArgs().FirstOrDefault(
            arg => arg.StartsWith("--route102-proof002=", StringComparison.Ordinal))?.Split('=', 2)[1] ?? "";
        if (_route102ProofMode.Length == 0 || _finishing) return;
        try
        {
            if (!_normalCampaign || _evidence is null || _session.Events is not { } events)
                throw new InvalidOperationException("Route 102 proof requires normal Continue and private evidence.");
            var view = _session.Snapshot;
            if (++_route102ProofFrames > 7200)
                throw new InvalidOperationException($"Route 102 proof stalled: {view} {events.Snapshot.LastResult}");
            if (_session.WildFailure is {} failure) throw new InvalidOperationException(failure);
            if (events.Snapshot.LastResult.StartsWith("EventFailed", StringComparison.Ordinal))
                throw new InvalidOperationException(events.Snapshot.LastResult);
            if (!_session.WorldSnapshot.Flags.Contains("FLAG_SYS_B_DASH"))
                throw new InvalidOperationException("Expected the legal post-shoes campaign.");
            if(_route102ProofMode is "mart" or "mart-read")
            {
                DriveOldaleMartProof002();
                return;
            }
            if(_route102ProofMode is "repel" or "repel-read")
            {
                DriveRepelProof002();
                return;
            }
            if(_route102ProofMode=="field-items")
            {DriveFieldItemsProof002();return;}
            if(_route102ProofMode is "petalburg" or "petalburg-read")
            {DrivePetalburgProof002();return;}
            if(_route102ProofMode is "wally" or "wally-read")
            {DriveWallyProof002();return;}
            if(_route102ProofMode is "berry-save" or "berry-read")
            {DriveBerryPersistenceProof002();return;}
            if(_route102ProofMode is "berry-plots" or "berry-plots-read" or "berry-water")
            {DriveBerryPlotsProof002();return;}
            if(_route102ProofMode is "wally-house" or "wally-house-read")
            {DriveWallyHouseProof002();return;}
            if(_route102ProofMode is "surf-locked" or "surf-write" or "surf-read" or "surf-party")
            {DriveSurfProof002();return;}
            if (_route102ProofMode == "read")
            {
                if (_session.SaveBlockedReason is null) FinishRoute102Proof002();
                return;
            }
            if (_battleVisual003.Busy)
            {
                Inject(null);
                if (_battleVisual003.WaitingForConfirmation) TrainerProofKey(Key.Z);
                return;
            }
            bool trainerProof = _route102ProofMode == "trainer";
            if (trainerProof && events.Emotes.Count > 0 && !_route102ApproachCaptured)
            {
                _route102ApproachCaptured = true;
                Capture("route102-trainer-alert");
            }
            if (trainerProof && _trainerMenu?.Snapshot is {} trainer)
            {
                Inject(null);
                if (_route102ProofFrames % 8 != 0) return;
                if (!_route102TrainerCaptured && trainer.Phase == "Actions")
                {
                    _route102TrainerCaptured = true;
                    Capture("route102-trainer-battle");
                }
                if (trainer.Phase == "ProgressionGap")
                    throw new InvalidOperationException(trainer.Message);
                if (trainer.Phase == "Moves")
                {
                    int selected = Enumerable.Range(0, trainer.Moves.Count).OrderByDescending(index =>
                    {
                        var move = MoveCatalog.Get(trainer.Moves[index].Id);
                        if (trainer.Moves[index].Pp == 0 || move.Category == MoveCategory.Status) return 0;
                        return move.Power * TypeEffectiveness.Multiplier(move.Type,
                            Emerald.Core.SpeciesCatalog.Get(trainer.Opponent!.Value).Types);
                    }).First();
                    var command = Enumerable.Range(0, 4)
                        .Select(index => (Key: new[] { Key.Up, Key.Down, Key.Left, Key.Right }[index],
                            Command: new[] { CampaignBattleCommand.Up, CampaignBattleCommand.Down,
                                CampaignBattleCommand.Left, CampaignBattleCommand.Right }[index]))
                        .FirstOrDefault(option => BattleMenuGrid001.Navigate(trainer.MoveSelection, trainer.Moves.Count, option.Command) == selected);
                    if (trainer.MoveSelection != selected)
                    {
                        TrainerProofKey(command.Key == Key.None ? Key.Right : command.Key);
                        return;
                    }
                }
                TrainerProofKey(Key.Z);
                return;
            }
            if (_session.WildMenu is { } menu)
            {
                Inject(null);
                if (_route102ProofFrames % 8 != 0) return;
                var battle = menu.Snapshot;
                bool flee = trainerProof || view.Map != "MAP_ROUTE102" || menu.Results.Any(result => result.Turn is not null);
                if (view.Map == "MAP_ROUTE102" && !_route102Captured)
                {
                    _route102Captured = true;
                    Capture("route102-wild");
                }
                var key = Key.Z;
                if (battle.Phase == "Actions" && flee && battle.ActionSelection != 3)
                    key = battle.ActionSelection < 2 ? Key.Down : Key.Right;
                TrainerProofKey(key);
                return;
            }
            if (events.Snapshot.Dialogue is not null)
            {
                Inject(null);
                if (_route102ProofFrames % 8 == 0) TrainerProofKey(Key.Z);
                return;
            }
            if (events.IsActive || events.RequiresNeutralInput || _session.Lifecycle?.InputLocked == true ||
                _session.WarpSnapshot.InputLocked || _session.WarpSnapshot.RequiresNeutralInput)
            {
                Inject(null);
                return;
            }
            if (view.Phase != "Idle") return;
            if (trainerProof && events.TrainerBattles?.Phase == TrainerCampaignPhase098.Completed)
            {
                Inject(null);
                if (_session.SaveBlockedReason is not null) return;
                if (events.TrainerBattles.Request?.TrainerSymbol != "TRAINER_CALVIN_1" ||
                    !events.Signals.Any(signal => signal.Kind == "TrainerSight") ||
                    !_session.WorldSnapshot.Flags.Contains("FLAG_NATIVE_BIT_1598") ||
                    events.TrainerBattles.ActiveSession?.LastResolvedTurn is null)
                    throw new InvalidOperationException("Expected a real Calvin victory after the source sight event.");
                TrainerProofKey(Key.F5);
                FinishRoute102Proof002();
                return;
            }
            if (!trainerProof && _session.Signals.Any(signal => signal.Kind == "WildBattleReturned" && signal.Map == "MAP_ROUTE102"))
            {
                Inject(null);
                if (_session.SaveBlockedReason is not null) return;
                if (!_session.LastWildResults.Any(result => result.Turn is not null))
                    throw new InvalidOperationException("No completed battle turn on Route 102.");
                TrainerProofKey(Key.F5);
                FinishRoute102Proof002();
                return;
            }
            if (view.Map == "MAP_ROUTE102" && view.X == (_route102GrassTarget ? 39 : 38) && view.Y == 4)
                _route102GrassTarget = !_route102GrassTarget;
            Facing? direction = view.Map switch
            {
                "MAP_LITTLEROOT_TOWN" => view is { X: 11, Y: 0 } ? Facing.Up : StoryReplay066.Toward(_session, 11, 0),
                "MAP_ROUTE101" => view is { X: 10, Y: 0 } ? Facing.Up : StoryReplay066.Toward(_session, 10, 0),
                "MAP_OLDALE_TOWN" => view is { X: 0, Y: 10 } ? Facing.Left : StoryReplay066.Toward(_session, 0, 10),
                "MAP_ROUTE102" => trainerProof ? StoryReplay066.Toward(_session, 33, 17)
                    : StoryReplay066.Toward(_session, _route102GrassTarget ? 39 : 38, 4),
                _ => throw new InvalidOperationException("Unexpected campaign map " + view.Map)
            };
            Inject(direction?.ToString());
        }
        catch (Exception ex) { Fail(ex); }
    }

    private void FinishRoute102Proof002()
    {
        var world = _session.WorldSnapshot;
        if (world.Position.Map != "MAP_ROUTE102") throw new InvalidOperationException("Expected Route 102.");
        var encounter = _session.WildObservations.LastOrDefault(observation =>
            observation.Map == "MAP_ROUTE102" && observation.Result.Status == WildStepStatus.Encountered);
        if (_route102ProofMode == "write" && encounter is null)
            throw new InvalidOperationException("Expected a real encounter from a Route 102 step.");
        Directory.CreateDirectory(_evidence!);
        using var file = System.IO.File.Open(Path.Combine(_evidence!, "route102-result.json"), FileMode.CreateNew);
        JsonSerializer.Serialize(file, new
        {
            Status = "PASS_DIRECTED_NORMAL_CONTINUE_INPUTS", Mode = _route102ProofMode,
            SaveSha256 = Convert.ToHexString(SHA256.HashData(System.IO.File.ReadAllBytes(SaveFile))),
            Fingerprint = PersistentFingerprint(_session), world.Position, _session.GameState.PlayerIdentity,
            _session.GameState.RandomState, CappedFps = Engine.MaxFps, Encounter = encounter,
            Actions = _session.LastWildResults, Process = System.Environment.ProcessId,
            Trainer = _session.Events?.TrainerBattles?.Request?.TrainerSymbol,
            TrainerPhase = _session.Events?.TrainerBattles?.Phase.ToString(),
            TrainerTurn = _session.Events?.TrainerBattles?.ActiveSession?.LastResolvedTurn,
            TrainerSignals = _session.Events?.Signals.Where(signal => signal.Kind == "TrainerSight"),
            _session.GameState.Wallet.Money
        }, new JsonSerializerOptions { WriteIndented = true });
        GD.Print("ROUTE102 PASS " + _route102ProofMode);
        _finishing = true;
        GetTree().Quit();
    }
}
#endif
