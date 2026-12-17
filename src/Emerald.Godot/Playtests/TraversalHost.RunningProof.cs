#if DEBUG
using System.Security.Cryptography;
using System.Text.Json;
using Emerald.Application;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private string? _runningProofMode;
    private int _runningProofFrame, _runningProofStage, _runningBeforeSteps;
    private long _runningLastStep;
    private string? _runningBeforeOwned;
    private readonly HashSet<string> _runningMessages = new(StringComparer.Ordinal);
    private readonly HashSet<string> _runningReturnMessages = new(StringComparer.Ordinal);

    private void DriveRunningProof()
    {
        _runningProofMode ??= OS.GetCmdlineUserArgs().FirstOrDefault(
            a => a.StartsWith("--running-proof002=", StringComparison.Ordinal))?.Split('=', 2)[1] ?? "";
        if (_runningProofMode.Length == 0 || _finishing) return;
        try
        {
            if (!_normalCampaign || _evidence is null || _session.Events is not { } events)
                throw new InvalidOperationException("Running proof needs normal Continue and private evidence.");
            if (++_runningProofFrame > (_runningProofMode == "from-rival" ? 9000 : 2400))
                throw new InvalidOperationException($"Running proof stalled in stage {_runningProofStage}: {_session.Snapshot} {events.Snapshot.LastResult}");
            if (events.Snapshot.LastResult.StartsWith("EventFailed", StringComparison.Ordinal))
                throw new InvalidOperationException(events.Snapshot.LastResult);

            if (_runningProofMode == "read")
            {
                if (_session.SaveBlockedReason is null) FinishRunningProof("READ");
                return;
            }
            string Owned() => JsonSerializer.Serialize(new
            {
                Party = _session.Party.Snapshot(), Bag = _session.GameState.Inventory.CaptureCheckpoint(),
                _session.GameState.Wallet.Money, _session.GameState.PlayerIdentity, _session.GameState.RandomState
            });
            var view = _session.Snapshot;
            if (_runningProofMode == "from-rival" &&
                !_session.WorldSnapshot.Flags.Contains("FLAG_SYS_POKEDEX_GET"))
            {
                DriveLegalRivalReturnForShoes();
                return;
            }
            if (events.Snapshot.Dialogue is { } message)
            {
                Inject(null);
                if (message.MessageId.Contains("RunningShoes", StringComparison.Ordinal) &&
                    _runningMessages.Add(message.MessageId)) Capture("shoes-" + message.MessageId);
                if (_runningProofFrame % 8 == 0) TrainerProofKey(Key.Z);
                return;
            }
            if (events.IsActive || events.RequiresNeutralInput || _session.Lifecycle?.InputLocked == true ||
                _session.WarpSnapshot.InputLocked || _session.WarpSnapshot.RequiresNeutralInput)
            {
                Inject(null);
                return;
            }
            if (view.Phase != "Idle") return;
            if (_runningProofStage == 0)
            {
                if (_session.SaveBlockedReason is not null) return;
                if (view.Map != "MAP_LITTLEROOT_TOWN_PROFESSOR_BIRCHS_LAB" ||
                    !_session.WorldSnapshot.Flags.Contains("FLAG_SYS_POKEDEX_GET") ||
                    _session.WorldSnapshot.Flags.Contains("FLAG_SYS_B_DASH"))
                    throw new InvalidOperationException("Expected legal post-Pokédex save before shoes.");
                _runningBeforeOwned = Owned();
                _runningProofStage = 1;
            }
            if (_runningProofStage == 1)
            {
                if (view.Map == "MAP_LITTLEROOT_TOWN_PROFESSOR_BIRCHS_LAB")
                {
                    Inject(StoryReplay.Toward(_session, 6, 12)?.ToString());
                    return;
                }
                if (view.Map != "MAP_LITTLEROOT_TOWN") throw new InvalidOperationException("Unexpected map before shoes.");
                if (!_session.WorldSnapshot.Flags.Contains("FLAG_SYS_B_DASH"))
                {
                    Inject(StoryReplay.Toward(_session, 11, 9)?.ToString());
                    return;
                }
                if (_runningBeforeOwned != Owned() ||
                    _runningMessages.Count < 2 ||
                    _session.Events?.Fanfare?.Snapshot?.Identity != "MUS_OBTAIN_ITEM")
                    throw new InvalidOperationException("Shoes ceremony did not preserve campaign ownership or play the source fanfare.");
                Inject(null);
                _runningLastStep = view.StepId;
                _runningBeforeSteps = view.CompletedSteps;
                Key b = ProductControls.Physical(_productBindings, Key.X);
                Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = b, Keycode = b, Pressed = true });
                Inject(Facing.Down.ToString());
                _runningProofStage = 2;
                return;
            }
            if (_runningProofStage == 2 && view.CompletedSteps >= _runningBeforeSteps + 2)
            {
                Inject(null);
                Key b = ProductControls.Physical(_productBindings, Key.X);
                Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = b, Keycode = b, Pressed = false });
                Input.FlushBufferedEvents();
                var steps = _session.Checkpoints.Where(step => step.StepId > _runningLastStep &&
                    step.LastOutcome == "Moved").ToArray();
                if (steps.Length != 2 || steps.Any(step => step.DurationTicks != TraversalSession.RunTicks) ||
                    _session.SaveBlockedReason is not null || _runningBeforeOwned != Owned())
                    throw new InvalidOperationException("Ordinary B-held running did not commit two original eight-tick steps.");
                TrainerProofKey(Key.F5);
                FinishRunningProof("WRITE");
            }
        }
        catch (Exception ex) { Fail(ex); }
    }

    private void FinishRunningProof(string stage)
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
            _session.GameState.PlayerIdentity, _session.GameState.RandomState, Messages = _runningMessages,
            ReturnMessages = _runningReturnMessages.Order().ToArray(),
            Steps = _session.Checkpoints.Where(step => step.StepId > _runningLastStep &&
                step.DurationTicks == TraversalSession.RunTicks).TakeLast(2).ToArray(),
            Event = _session.Events?.Snapshot.EventId, CappedFps = Engine.MaxFps
        }, new JsonSerializerOptions { WriteIndented = true });
        GD.Print("RUNNING002 PASS " + stage);
        if (stage == "WRITE" && OS.GetCmdlineUserArgs().Contains("--continue-campaign002"))
        {
            string boundary = Path.Combine(_evidence!, "legal-shoes-before-route102-save.json");
            using var saved = File.Open(boundary, FileMode.CreateNew);
            saved.Write(File.ReadAllBytes(SaveFile));
            _runningProofMode = "";
            _route102ProofMode = "petalburg";
            Inject(null);
            GD.Print("RUNNING002_LEGAL_SHOES_CONTINUING_PETALBURG");
            return;
        }
        FinishPokedexProcess();
    }

    private void DriveLegalRivalReturnForShoes()
    {
        var events = _session.Events!;
        var world = _session.Snapshot;
        Inject(null);
        bool press = _runningProofFrame % 8 == 0;
        if (_battleVisual.Busy)
        {
            if (press && _battleVisual.WaitingForConfirmation) TrainerProofKey(Key.Z);
            return;
        }
        if (_session.WildMenu is { } wild)
        {
            if (press)
            {
                var battle = wild.Snapshot;
                TrainerProofKey(battle.Phase == "Actions" && battle.ActionSelection != 3
                    ? battle.ActionSelection < 2 ? Key.Down : Key.Right : Key.Z);
            }
            return;
        }
        if (events.Snapshot.Dialogue is { } dialogue)
        {
            if (dialogue.TextComplete && _runningReturnMessages.Add(dialogue.MessageId))
                Capture("legal-may-return-" + dialogue.MessageId);
            if (press && events.CanConfirmDialogue) TrainerProofKey(Key.Z);
            return;
        }
        if (events.Choice is { } choice)
        { if (press) TrainerProofKey(choice.Yes ? Key.Z : Key.Up); return; }
        if (events.IsActive || events.RequiresNeutralInput || _session.RecoveryOwnsInput ||
            _session.WildRequiresNeutralInput || _session.Lifecycle?.InputLocked == true ||
            _session.WarpSnapshot.InputLocked || _session.WarpSnapshot.RequiresNeutralInput || world.RemainingTicks > 0)
            return;
        Facing? direction = world.Map switch
        {
            "MAP_ROUTE103" => world is { X: 10, Y: 21 } ? Facing.Down : StoryReplay.Toward(_session, 10, 21),
            "MAP_OLDALE_TOWN" => world is { X: 10, Y: 19 } ? Facing.Down : StoryReplay.Toward(_session, 10, 19),
            "MAP_ROUTE101" => world is { X: 10, Y: 19 } ? Facing.Down : StoryReplay.Toward(_session, 10, 19),
            "MAP_LITTLEROOT_TOWN" => ReturnThroughOriginalLabDoor(),
            "MAP_LITTLEROOT_TOWN_PROFESSOR_BIRCHS_LAB" => StoryReplay.Toward(_session, 6, 9),
            "MAP_LITTLEROOT_TOWN_MAYS_HOUSE_1F" => StoryReplay.Toward(_session, 2, 8),
            _ => throw new InvalidOperationException("Unexpected legal rival return " + world.Map)
        };
        Inject(direction?.ToString());
    }

    private Facing? ReturnThroughOriginalLabDoor()
    {
        var door = _session.Catalogue.Find("MAP_LITTLEROOT_TOWN")!.Warps
            .Single(warp => warp.DestinationMap == "MAP_LITTLEROOT_TOWN_PROFESSOR_BIRCHS_LAB");
        return StoryReplay.Toward(_session, door.X, door.Y);
    }
}
#endif
