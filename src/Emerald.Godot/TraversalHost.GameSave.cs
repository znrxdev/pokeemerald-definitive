using Godot;
using Emerald.Application;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using File = System.IO.File;

public partial class TraversalHost
{
    private GameSaveStore _saveStore = null!;
    private string _saveDirectory = "", _saveSlot = "gamesave-v1.json";
    private string? _requestedLoad, _gameSaveProof, _loadedStableState;
    private bool _saveReadInteracted, _saveProofFinishing;
    private string SaveFile => Path.Combine(_saveDirectory, _saveSlot);
    private static string PersistentFingerprint(TraversalSession session) => Convert.ToHexString(SHA256.HashData(
        Encoding.UTF8.GetBytes(JsonSerializer.Serialize(session.CaptureGameSave()))));

    private void ReadGameSaveArguments(string[] args, bool? developerProfile)
    {
        _gameSaveProof = args.FirstOrDefault(a => a.StartsWith("--gamesave-proof="))?.Split('=', 2)[1];
        if (_gameSaveProof is not (null or "write" or "read"))
            throw new ArgumentException("Unknown GameSave proof phase.");
        string? privateDirectory = args.FirstOrDefault(a => a.StartsWith("--save-dir="))?.Split('=', 2)[1];
        if (_gameSaveProof is not null && string.IsNullOrWhiteSpace(privateDirectory))
            throw new ArgumentException("Cross-process proofs require an explicit private save directory.");
        _launchStorage = _forgeLaunch?.Storage ?? GameLaunchStorage.Resolve(ProjectSettings.GlobalizePath("user://"), args,
            enterDeveloperMode: developerProfile);
        _saveDirectory = _launchStorage.SaveDirectory;
        _saveSlot = _developerScenario?.SaveSlot ?? _launchStorage.SaveSlot;
        _requestedLoad = _launchStorage.DeveloperMode ? null : args.FirstOrDefault(a => a.StartsWith("--load-save="))?.Split('=', 2)[1];
        if (_gameSaveProof == "read" && !_launchStorage.DeveloperMode)
            _requestedLoad = _saveSlot;
        _saveStore = new(_saveDirectory);
    }

    private void ApplyGameSaveStartup()
    {
        if (_requestedLoad is null)
            return;
        var result = _saveStore.Load(_requestedLoad, _session);
        if (!result.Success)
            throw new InvalidDataException("GameSave startup load rejected: " + result.Reason);
        _session = result.Candidate!;
        _loadedStableState = PersistentFingerprint(_session);
        GD.Print($"GAMESAVE_V{(_session.GameState.PlayerIdentity is null ? 1 : 2)}_LOADED " + Path.Combine(_saveDirectory, _requestedLoad));
    }

    private void SetupGameSavePresentation()
    {
        string version = _session.GameState.PlayerIdentity is null ? "V1" : "V2";
        var label = new Label { Text = $"F5: guardar {version} · F9: cargar {version} (solo mundo estable)", Position = new(24, 844) };
        label.AddThemeFontSizeOverride("font_size", 14);
        AddChild(label);
        GD.Print($"GAMESAVE_{version}_STORAGE " + _saveDirectory);
    }

    private bool HandleGameSaveKey(Key key)
    {
        if (key == Key.F5)
        {
            var saved = _saveStore.Save(_saveSlot, _session);
            _inspect.Text = saved.Success ? $"GameSave {(_session.GameState.PlayerIdentity is null ? "V1" : "V2")} guardado: " + SaveFile : "Guardado rechazado: " + saved.Reason;
            if (_normalCampaign && _campaignSaveStatus is not null)
                _campaignSaveStatus.Text = saved.Success ? "Partida guardada · F5: guardar · F9: cargar" : "No se pudo guardar: " + saved.Reason;
            return true;
        }
        if (key != Key.F9)
            return false;
        var loaded = _saveStore.Load(_saveSlot, _session);
        if (!loaded.Success)
        {
            _inspect.Text = "Carga rechazada: " + loaded.Reason;
            if (_normalCampaign && _campaignSaveStatus is not null)
                _campaignSaveStatus.Text = _inspect.Text;
            return true;
        }
        _session = loaded.Candidate!;
        _departingActorSprites008.Clear();
        var owner = _overworldOwner!;
        owner.Session = _session;
        if (_session.IsCampaign)
            _session.BindDeveloperAccess(() => owner.DeveloperAccessEnabled);
        _trainerMenu = _session.Events is null ? null : new(_session.Events, _session.GameState.PlayerIdentity, _session.PlayerName, (PlayerAvatar)_session.PlayerGender);
        _trainerOverlay?.Present(null);
        _held.Clear();
        _lastMap = null;
        _shownExecution = null;
        _shownRevision = -1;
        _inspect.Text = $"GameSave {(_session.GameState.PlayerIdentity is null ? "V1" : "V2")} cargado: " + SaveFile;
        if (_normalCampaign && _campaignSaveStatus is not null)
            _campaignSaveStatus.Text = "Partida cargada · F5: guardar · F9: cargar";
        return true;
    }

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
            if (events.Snapshot.Dialogue?.MessageId != "Route102_Text_RickPostBattle" || events.TrainerBattles?.ActiveSession is not null)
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
        catch (Exception ex) { GD.PushError(ex.ToString()); GetTree().Quit(1); }
    }

    private async void FinishGameSaveReadProof()
    {
        _saveProofFinishing = true;
        _finishing = true;
        try
        {
            var beforeReload = _session;
            TrainerProofKey(Key.F9);
            if (ReferenceEquals(beforeReload, _session) || !ReferenceEquals(_session, GetTree().Root.GetNode<OverworldSessionOwner>("OverworldSessionOwner").Session))
                throw new InvalidOperationException("F9 did not commit a consistent candidate to the existing owner.");
            var state = _session.CaptureGameSave();
            bool valid = PersistentFingerprint(_session) == _loadedStableState && state.Money == 64
                && state.World.Map == "MAP_ROUTE102" && state.World.X == 25 && state.World.Y == 16
                && state.World.RewardLedger.Contains("trainer:FLAG_NATIVE_BIT_1895") && state.World.Flags.Contains("FLAG_NATIVE_BIT_1895")
                && state.Party[0] is { Personality: 100, Experience: 21772 } mon && mon.Moves[0].Pp == 28
                && _session.GameState.RandomState == new Emerald.Core.Sfc32State(1939708072, 1841409568, 119490306, 29, 1)
                && _session.Events!.TrainerBattles!.ActiveSession is null && !_session.Events.IsActive;
            if (!valid)
                throw new InvalidOperationException("Cross-process persistent state or reward/RNG continuity mismatch.");
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            WriteGameSaveProof("read", state, null);
            GD.Print("GAMESAVE_V1_PROCESS_B_LOADED_REINTERACTED_AND_EXITING");
            GetTree().Quit();
        }
        catch (Exception ex) { GD.PushError(ex.ToString()); GetTree().Quit(1); }
    }

    private void WriteGameSaveProof(string phase, GameSaveStateV1 state, GameSaveResult? saved)
    {
        if (_evidence is null)
            throw new InvalidOperationException("A proof requires a fresh evidence directory.");
        Directory.CreateDirectory(_evidence);
        GetViewport().GetTexture().GetImage().SavePng(Path.Combine(_evidence, "gamesave-" + phase + "-window.png"));
        File.WriteAllText(Path.Combine(_evidence, "gamesave-result.json"), JsonSerializer.Serialize(new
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
        }, new JsonSerializerOptions { WriteIndented = true }));
    }
}
