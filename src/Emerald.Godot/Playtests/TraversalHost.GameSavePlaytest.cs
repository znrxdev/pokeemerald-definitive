using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Emerald.Application;
using Godot;
using File = System.IO.File;

public partial class TraversalHost
{
    internal static JsonElement CanonicalProofState(JsonDocument document)
    {
        var root = document.RootElement;
        var state = root.GetProperty("state");
        if (root.GetProperty("schemaVersion").GetInt32() != GameSave.CurrentSchema ||
            root.GetProperty("compatibility").GetString() != GameSave.CurrentCompatibility ||
            state.TryGetProperty("baseSave", out _))
            throw new InvalidDataException("Expected a canonical save with a single envelope.");
        return state;
    }

    private string? _gameSaveProof;
    private string? _loadedStableState;
    private bool _saveReadInteracted;
    private bool _saveProofFinishing;

    private bool GameSavePlaytestRequestsLoad => _gameSaveProof == "read" && !_launchStorage.DeveloperMode;

    private void ReadGameSavePlaytestArguments(string[] args)
    {
        _gameSaveProof = args.FirstOrDefault(arg => arg.StartsWith("--gamesave-proof="))?.Split('=', 2)[1];
        if (_gameSaveProof is not (null or "write" or "read"))
            throw new ArgumentException("Unknown GameSave proof phase.");

        string? privateDirectory = args.FirstOrDefault(arg => arg.StartsWith("--save-dir="))?.Split('=', 2)[1];
        if (_gameSaveProof is not null && string.IsNullOrWhiteSpace(privateDirectory))
            throw new ArgumentException("Cross-process proofs require an explicit private save directory.");
    }

    // La captura inicial también valida que la sesión cargada sea estable. Conservamos
    // esa referencia al recargar con F9 para comparar ambos resultados.
    private void CaptureGameSavePlaytestBaseline()
    {
        _loadedStableState = PersistentFingerprint(_session);
    }

    private static string PersistentFingerprint(TraversalSession session)
    {
        string json = JsonSerializer.Serialize(session.CaptureGameSave());
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
    }

    // El primer proceso guarda después de derrotar a Rick y confirmar la vuelta al mapa.
    private async void FinishGameSaveWriteProof()
    {
        if (_saveProofFinishing)
            return;

        _saveProofFinishing = true;
        _trainerProofBusy = true;
        _finishing = true;
        try
        {
            if (!_trainerProofBattleSeen || _trainerProofReturns != 2)
                throw new InvalidOperationException("No completed real trainer proof before save.");

            var saved = _saveStore.Save(_saveSlot, _session);
            if (!saved.Success)
                throw new InvalidOperationException(saved.Reason);

            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            WriteGameSaveProof("write", _session.CaptureGameSave(), saved);
            GD.Print("GAMESAVE_V1_PROCESS_A_SAVED_AND_EXITING");
            GetTree().Quit();
        }
        catch (Exception ex)
        {
            GD.PushError(ex.ToString());
            GetTree().Quit(1);
        }
    }

    // El segundo proceso habla de nuevo con Rick. Debe aparecer el diálogo posterior al combate.
    private void DriveGameSaveReadProof(long tick)
    {
        if (_gameSaveProof != "read" || _saveProofFinishing || tick % 10 != 0)
            return;
        if (tick > 300)
            throw new InvalidOperationException("GameSave read proof timed out.");

        var events = _session.Events!;
        if (!_saveReadInteracted)
        {
            if (PersistentFingerprint(_session) != _loadedStableState)
                throw new InvalidOperationException("Loaded state changed before input.");

            _saveReadInteracted = true;
            TrainerProofKey(Key.Z);
            if (events.Snapshot.Dialogue?.MessageId != "Route102_Text_RickPostBattle" ||
                events.TrainerBattles?.ActiveSession is not null)
                throw new InvalidOperationException("Reload repeated Battle or omitted the authentic post-battle dialogue.");

            Capture("gamesave-loaded-post-battle");
            return;
        }

        if (events.Snapshot.Dialogue is not null)
        {
            TrainerProofKey(Key.Z);
            return;
        }

        if (!events.IsActive)
            FinishGameSaveReadProof();
    }

    private async void FinishGameSaveReadProof()
    {
        _saveProofFinishing = true;
        try
        {
            ReloadPlaytestSave();
            _finishing = true;
            var state = _session.CaptureGameSave();
            if (!MatchesRestoredTrainerSave(state))
                throw new InvalidOperationException("Cross-process persistent state or reward/RNG continuity mismatch.");

            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            WriteGameSaveProof("read", state, null);
            GD.Print("GAMESAVE_V1_PROCESS_B_LOADED_REINTERACTED_AND_EXITING");
            GetTree().Quit();
        }
        catch (Exception ex)
        {
            GD.PushError(ex.ToString());
            GetTree().Quit(1);
        }
    }

    private bool MatchesRestoredTrainerSave(SavedDomain state)
    {
        return PersistentFingerprint(_session) == _loadedStableState
            && state.Money == 64
            && state.World.Map == "MAP_ROUTE102"
            && state.World.X == 25
            && state.World.Y == 16
            && state.World.RewardLedger.Contains("trainer:FLAG_NATIVE_BIT_1895")
            && state.World.Flags.Contains("FLAG_NATIVE_BIT_1895")
            && state.Party[0] is { Personality: 100, Experience: 21772 } mon
            && mon.Moves[0].Pp == 28
            && _session.GameState.RandomState == new Emerald.Core.Sfc32State(1939708072, 1841409568, 119490306, 29, 1)
            && _session.Events!.TrainerBattles!.ActiveSession is null
            && !_session.Events.IsActive;
    }

    private void WriteGameSaveProof(string phase, SavedDomain state, GameSaveResult? saved)
    {
        if (_evidence is null)
            throw new InvalidOperationException("A proof requires a fresh evidence directory.");

        Directory.CreateDirectory(_evidence);
        GetViewport().GetTexture().GetImage().SavePng(Path.Combine(_evidence, "gamesave-" + phase + "-window.png"));
        var result = new
        {
            status = "PASS",
            phase,
            processId = System.Environment.ProcessId,
            saveFile = SaveFile,
            schemaVersion = 1,
            saveSha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(SaveFile))),
            state,
            persistentFingerprint = PersistentFingerprint(_session),
            previousFile = saved?.PreviousFile,
            maxFps = Engine.MaxFps,
            observedFps = Engine.GetFramesPerSecond(),
            kind = "DIRECTED_CROSS_PROCESS_NOT_AUTONOMOUS_GAMEPLAY",
            battleSeenInThisProcess = _trainerProofBattleSeen,
            nextWork = "Native trainer identity/RNG; no general whiteout/AI/new-game implementation in this task."
        };
        string json = JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(Path.Combine(_evidence, "gamesave-result.json"), json);
    }
}
