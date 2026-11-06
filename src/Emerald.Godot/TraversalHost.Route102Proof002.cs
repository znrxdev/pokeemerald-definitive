#if DEBUG
using System.Security.Cryptography;
using System.Text.Json;
using Emerald.Application;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private string? _route102ProofMode;
    private int _route102ProofFrames;
    private bool _route102Captured, _route102GrassTarget;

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
            if (_session.WildMenu is { } menu)
            {
                Inject(null);
                if (_route102ProofFrames % 8 != 0) return;
                var battle = menu.Snapshot;
                bool flee = view.Map != "MAP_ROUTE102" || menu.Results.Any(result => result.Turn is not null);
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
            if (_session.Signals.Any(signal => signal.Kind == "WildBattleReturned" && signal.Map == "MAP_ROUTE102"))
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
                "MAP_ROUTE102" => StoryReplay066.Toward(_session, _route102GrassTarget ? 39 : 38, 4),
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
            Actions = _session.LastWildResults, Process = System.Environment.ProcessId
        }, new JsonSerializerOptions { WriteIndented = true });
        GD.Print("ROUTE102 PASS " + _route102ProofMode);
        _finishing = true;
        GetTree().Quit();
    }
}
#endif
