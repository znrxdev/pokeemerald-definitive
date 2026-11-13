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
    private readonly HashSet<string> _runningReturnMessages002 = new(StringComparer.Ordinal);

    private void DriveRunningProof002()
    {
        _runningProofMode002 ??= OS.GetCmdlineUserArgs().FirstOrDefault(
            a => a.StartsWith("--running-proof002=", StringComparison.Ordinal))?.Split('=', 2)[1] ?? "";
        if (_runningProofMode002.Length == 0 || _finishing) return;
        try
        {
            if (!_normalCampaign || _evidence is null || _session.Events is not { } events)
                throw new InvalidOperationException("Running proof needs normal Continue and private evidence.");
            if (++_runningProofFrame002 > (_runningProofMode002 == "from-rival" ? 9000 : 2400))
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
            if (_runningProofMode002 == "from-rival" &&
                !_session.WorldSnapshot.Flags.Contains("FLAG_SYS_POKEDEX_GET"))
            {
                DriveLegalRivalReturnForShoes002();
                return;
            }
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
            ReturnMessages = _runningReturnMessages002.Order().ToArray(),
            Steps = _session.Checkpoints.Where(step => step.StepId > _runningLastStep002 &&
                step.DurationTicks == TraversalSession.RunTicks002).TakeLast(2).ToArray(),
            Event = _session.Events?.Snapshot.EventId, CappedFps = Engine.MaxFps
        }, new JsonSerializerOptions { WriteIndented = true });
        GD.Print("RUNNING002 PASS " + stage);
        if (stage == "WRITE" && OS.GetCmdlineUserArgs().Contains("--continue-campaign002"))
        {
            string boundary = Path.Combine(_evidence!, "legal-shoes-before-route102-save.json");
            using var saved = File.Open(boundary, FileMode.CreateNew);
            saved.Write(File.ReadAllBytes(SaveFile));
            _runningProofMode002 = "";
            _route102ProofMode = "petalburg";
            Inject(null);
            GD.Print("RUNNING002_LEGAL_SHOES_CONTINUING_PETALBURG");
            return;
        }
        FinishPokedexProcess002();
    }

    private void DriveLegalRivalReturnForShoes002()
    {
        var events = _session.Events!;
        var world = _session.Snapshot;
        Inject(null);
        bool press = _runningProofFrame002 % 8 == 0;
        if (_battleVisual003.Busy)
        {
            if (press && _battleVisual003.WaitingForConfirmation) TrainerProofKey(Key.Z);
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
            if (dialogue.TextComplete && _runningReturnMessages002.Add(dialogue.MessageId))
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
            "MAP_ROUTE103" => world is { X: 10, Y: 21 } ? Facing.Down : StoryReplay066.Toward(_session, 10, 21),
            "MAP_OLDALE_TOWN" => world is { X: 10, Y: 19 } ? Facing.Down : StoryReplay066.Toward(_session, 10, 19),
            "MAP_ROUTE101" => world is { X: 10, Y: 19 } ? Facing.Down : StoryReplay066.Toward(_session, 10, 19),
            "MAP_LITTLEROOT_TOWN" => ReturnThroughOriginalLabDoor002(),
            "MAP_LITTLEROOT_TOWN_PROFESSOR_BIRCHS_LAB" => StoryReplay066.Toward(_session, 6, 9),
            "MAP_LITTLEROOT_TOWN_MAYS_HOUSE_1F" => StoryReplay066.Toward(_session, 2, 8),
            _ => throw new InvalidOperationException("Unexpected legal rival return " + world.Map)
        };
        Inject(direction?.ToString());
    }

    private Facing? ReturnThroughOriginalLabDoor002()
    {
        var door = _session.Catalogue.Find("MAP_LITTLEROOT_TOWN")!.Warps
            .Single(warp => warp.DestinationMap == "MAP_LITTLEROOT_TOWN_PROFESSOR_BIRCHS_LAB");
        return StoryReplay066.Toward(_session, door.X, door.Y);
    }
}
#endif
