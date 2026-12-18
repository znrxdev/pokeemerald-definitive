using System.Security.Cryptography;
using System.Text.Json;
using Emerald.Application;
using Godot;

public partial class TraversalHost
{
    private void ReadCampaignPlaytestArguments(string[] arguments)
    {
        _wildProbe = arguments.FirstOrDefault(arg =>
            arg.StartsWith("--wild-campaign-validation=", StringComparison.Ordinal))?.Split('=', 2)[1];
        _newGameProbe = arguments.FirstOrDefault(arg =>
            arg.StartsWith("--new-game-validation=", StringComparison.Ordinal))?.Split('=', 2)[1];
    }

    // The field clock stops while a battle message owns input. Only the
    // directed playtests send a key here, using the normal Godot input path.
    private void DriveBattleMessagePlaytest()
    {
        List<object> observations;
        if (_newGameProbe == "story" && !_newGameEnding)
            observations = _newGameObservations;
        else if (_wildProbeInitialized && !_wildFinishing)
            observations = _wildProof;
        else if (_trainerProofStarted && !_trainerProofBusy)
            observations = _trainerProofSignals;
        else
            return;

        var random = _session.GameState.RandomState;
        string party = JsonSerializer.Serialize(_session.Party.Snapshot());
        var clip = _battleVisual.Sample.Event!;
        TrainerProofKey(Key.Z);
        if (_battleVisual.Sample.Event?.Id == clip.Id)
            throw new InvalidOperationException($"Battle message {clip.Id} ({clip.Kind}) did not receive confirmation.");
        if (random != _session.GameState.RandomState || party != JsonSerializer.Serialize(_session.Party.Snapshot()))
            throw new InvalidOperationException("A presentation acknowledgement mutated party or RNG.");
        observations.Add(new
        {
            kind = "VisualAcknowledgement",
            clip.Id,
            clip.Kind,
            random,
            worldTick = _session.Snapshot.Tick
        });
    }

    private void TrainerProofKey(Key code)
    {
        code = ProductControls.Physical(_productBindings, code);
        // Godot's RefCounted input wrappers must outlive the flush, then release
        // deterministically; leaving the final key pair to GC can leak on quit.
        using var down = new InputEventKey { PhysicalKeycode = code, Keycode = code, Pressed = true };
        using var up = new InputEventKey { PhysicalKeycode = code, Keycode = code, Pressed = false };
        Input.ParseInputEvent(down);
        Input.ParseInputEvent(up);
        Input.FlushBufferedEvents();
    }

    private void PressBattleCommand(CampaignBattleCommand command)
    {
        var key = command switch
        {
            CampaignBattleCommand.Up => Key.Up,
            CampaignBattleCommand.Down => Key.Down,
            CampaignBattleCommand.Left => Key.Left,
            CampaignBattleCommand.Right => Key.Right,
            CampaignBattleCommand.Confirm => Key.Z,
            CampaignBattleCommand.Cancel => Key.X,
            CampaignBattleCommand.ToggleMega => Key.Shift,
            _ => throw new ArgumentOutOfRangeException(nameof(command))
        };
        TrainerProofKey(key);
    }

    // Clock time advances between processes. Its offset from UTC must stay
    // identical across Continue and F9, even at a minute or day boundary.
    private static string CampaignFingerprint(TraversalSession session)
    {
        var save = session.CaptureGameSave();
        var campaign = session.CaptureCampaignTimeline();
        var clock = campaign.Clock;
        var payload = new
        {
            save.World,
            save.Party,
            save.Inventory,
            save.Money,
            save.WorldRandom,
            identity = session.GameState.PlayerIdentity,
            campaign.RngContract,
            campaign.Scene,
            campaign.PcItems,
            campaign.PartyOriginalTrainerIds,
            clock.Configured,
            clockOffsetSeconds = clock.AbsoluteSeconds - clock.HostUtcSeconds
        };
        return Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(payload)));
    }

    private static (OpeningCampaign Campaign, CampaignClockSnapshot Clock) CapturePlaytestCampaign(
        TraversalSession session)
    {
        var clock = session.Events?.ClockState ?? throw new InvalidOperationException("Missing campaign clock.");
        // Both the legacy minute and the precise timestamp must describe the same instant.
        for (int attempt = 0; attempt < 3; attempt++)
        {
            var sample = clock.Capture();
            var campaign = session.CaptureCampaignState()
                ?? throw new InvalidOperationException("Expected a campaign save.");
            if (sample.HostUtcSeconds == clock.Capture().HostUtcSeconds)
                return (campaign, sample);
        }
        throw new InvalidOperationException("Could not sample the campaign clock within a single second.");
    }

    private void ReloadPlaytestSave()
    {
        var previous = _session;
        TrainerProofKey(Key.F9);
        if (ReferenceEquals(previous, _session) || !ReferenceEquals(_session, _overworldOwner?.Session))
            throw new InvalidOperationException("F9 did not publish the loaded session to its existing owner.");
    }
}
