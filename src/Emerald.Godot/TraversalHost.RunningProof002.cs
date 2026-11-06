#if DEBUG
using System.Security.Cryptography;
using System.Text.Json;
using Emerald.Application;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private string? _runningProofMode002;
    private int _runningProofFrame002, _runningProofStage002, _runningBeforeSteps002;
    private long _runningLastStep002;
    private string? _runningBeforeOwned002;
    private readonly HashSet<string> _runningMessages002 = new(StringComparer.Ordinal);

    private void DriveRunningProof002()
    {
        _runningProofMode002 ??= OS.GetCmdlineUserArgs().FirstOrDefault(
            a => a.StartsWith("--running-proof002=", StringComparison.Ordinal))?.Split('=', 2)[1] ?? "";
        if (_runningProofMode002.Length == 0 || _finishing) return;
        try
        {
            if (!_normalCampaign || _evidence is null || _session.Events is not { } events)
                throw new InvalidOperationException("Running proof needs normal Continue and private evidence.");
            if (++_runningProofFrame002 > 2400)
                throw new InvalidOperationException($"Running proof stalled in stage {_runningProofStage002}: {_session.Snapshot} {events.Snapshot.LastResult}");
            if (events.Snapshot.LastResult.StartsWith("EventFailed", StringComparison.Ordinal))
                throw new InvalidOperationException(events.Snapshot.LastResult);

            if (_runningProofMode002 == "read")
            {
                if (_session.SaveBlockedReason is null) FinishRunningProof002("READ");
                return;
            }
            string Owned() => JsonSerializer.Serialize(new
            {
                Party = _session.Party.Snapshot(), Bag = _session.GameState.Inventory.CaptureCheckpoint104(),
                _session.GameState.Wallet.Money, _session.GameState.PlayerIdentity, _session.GameState.RandomState
            });
            var view = _session.Snapshot;
            if (events.Snapshot.Dialogue is { } message)
            {
                Inject(null);
                if (message.MessageId.Contains("RunningShoes", StringComparison.Ordinal) &&
                    _runningMessages002.Add(message.MessageId)) Capture("shoes-" + message.MessageId);
                if (_runningProofFrame002 % 8 == 0) TrainerProofKey(Key.Z);
                return;
            }
            if (events.IsActive || events.RequiresNeutralInput || _session.Lifecycle?.InputLocked == true ||
                _session.WarpSnapshot.InputLocked || _session.WarpSnapshot.RequiresNeutralInput)
            {
                Inject(null);
                return;
            }
            if (view.Phase != "Idle") return;
            if (_runningProofStage002 == 0)
            {
                if (_session.SaveBlockedReason is not null) return;
                if (view.Map != "MAP_LITTLEROOT_TOWN_PROFESSOR_BIRCHS_LAB" ||
                    !_session.WorldSnapshot.Flags.Contains("FLAG_SYS_POKEDEX_GET") ||
                    _session.WorldSnapshot.Flags.Contains("FLAG_SYS_B_DASH"))
                    throw new InvalidOperationException("Expected legal post-Pokédex save before shoes.");
                _runningBeforeOwned002 = Owned();
                _runningProofStage002 = 1;
            }
            if (_runningProofStage002 == 1)
            {
                if (view.Map == "MAP_LITTLEROOT_TOWN_PROFESSOR_BIRCHS_LAB")
                {
                    Inject(StoryReplay066.Toward(_session, 6, 12)?.ToString());
                    return;
                }
                if (view.Map != "MAP_LITTLEROOT_TOWN") throw new InvalidOperationException("Unexpected map before shoes.");
                if (!_session.WorldSnapshot.Flags.Contains("FLAG_SYS_B_DASH"))
                {
                    Inject(StoryReplay066.Toward(_session, 11, 9)?.ToString());
                    return;
                }
                if (_runningBeforeOwned002 != Owned() ||
                    _runningMessages002.Count < 2 ||
                    _session.Events?.Fanfare?.Snapshot?.Identity != "MUS_OBTAIN_ITEM")
                    throw new InvalidOperationException("Shoes ceremony did not preserve campaign ownership or play the source fanfare.");
                Inject(null);
                _runningLastStep002 = view.StepId;
                _runningBeforeSteps002 = view.CompletedSteps;
                Key b = ProductControls001.Physical(_productBindings, Key.X);
                Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = b, Keycode = b, Pressed = true });
                Inject(Facing.Down.ToString());
                _runningProofStage002 = 2;
                return;
            }
            if (_runningProofStage002 == 2 && view.CompletedSteps >= _runningBeforeSteps002 + 2)
            {
                Inject(null);
                Key b = ProductControls001.Physical(_productBindings, Key.X);
                Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = b, Keycode = b, Pressed = false });
                Input.FlushBufferedEvents();
                var steps = _session.Checkpoints.Where(step => step.StepId > _runningLastStep002 &&
                    step.LastOutcome == "Moved").ToArray();
                if (steps.Length != 2 || steps.Any(step => step.DurationTicks != TraversalSession.RunTicks002) ||
                    _session.SaveBlockedReason is not null || _runningBeforeOwned002 != Owned())
                    throw new InvalidOperationException("Ordinary B-held running did not commit two original eight-tick steps.");
                TrainerProofKey(Key.F5);
                FinishRunningProof002("WRITE");
            }
        }
        catch (Exception ex) { Fail(ex); }
    }

    private void FinishRunningProof002(string stage)
    {
        var world = _session.WorldSnapshot;
        if (!world.Flags.Contains("FLAG_RECEIVED_RUNNING_SHOES") || !world.Flags.Contains("FLAG_SYS_B_DASH") ||
            world.Vars.GetValueOrDefault("VAR_LITTLEROOT_TOWN_STATE") != 4 ||
            _session.Actors.Any(actor => actor.LocalId == "LOCALID_LITTLEROOT_MOM"))
            throw new InvalidOperationException("Shoes progress did not persist exactly.");
        Directory.CreateDirectory(_evidence!);
        using var output = File.Open(Path.Combine(_evidence!, "running002-result.json"), FileMode.CreateNew);
        JsonSerializer.Serialize(output, new
        {
            Status = "PASS_DIRECTED_NORMAL_CONTINUE_INPUTS", Stage = stage, Avatar = _session.PlayerGender,
            SaveSha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(SaveFile))),
            Fingerprint = PersistentFingerprint(_session), Map = world.Position.Map, world.Position,
            _session.GameState.PlayerIdentity, _session.GameState.RandomState, Messages = _runningMessages002,
            Steps = _session.Checkpoints.Where(step => step.StepId > _runningLastStep002 &&
                step.DurationTicks == TraversalSession.RunTicks002).TakeLast(2).ToArray(),
            Event = _session.Events?.Snapshot.EventId, CappedFps = Engine.MaxFps
        }, new JsonSerializerOptions { WriteIndented = true });
        GD.Print("RUNNING002 PASS " + stage);
        _finishing = true;
        GetTree().Quit();
    }
}
#endif
