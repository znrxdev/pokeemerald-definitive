using Emerald.Application;
using Godot;

public partial class TraversalHost
{
    private GameLaunchStorage _launchStorage = null!;
    private GameSaveStore _saveStore = null!;
    private string _saveDirectory = "";
    private string _saveSlot = "gamesave-v1.json";
    private string? _requestedLoad;

    private string SaveFile => Path.Combine(_saveDirectory, _saveSlot);

    // Esta etiqueta histórica distingue si la sesión tiene identidad de entrenador.
    // La versión del archivo la determina el códec al guardar.
    private string GameSaveVersionLabel => _session.GameState.PlayerIdentity is null ? "V1" : "V2";

    private void ReadGameSaveArguments(string[] args)
    {
        ReadGameSavePlaytestArguments(args);
        // Las entradas directas siguen los argumentos. Desde el menú solo un escenario
        // cambia de carpeta, aunque el usuario haya desbloqueado las herramientas.
        bool? developerProfile = _overworldOwner switch
        {
            null => null,
            { DeveloperScenario: not null } => true,
            _ => false
        };
        _launchStorage = _forgeLaunch?.Storage ?? GameLaunchStorage.Resolve(
            ProjectSettings.GlobalizePath("user://"), args, enterDeveloperMode: developerProfile);

        _saveDirectory = _launchStorage.SaveDirectory;
        _saveSlot = _developerScenario?.SaveSlot ?? _launchStorage.SaveSlot;
        _requestedLoad = _launchStorage.DeveloperMode
            ? null
            : args.FirstOrDefault(arg => arg.StartsWith("--load-save="))?.Split('=', 2)[1];
        if (GameSavePlaytestRequestsLoad)
            _requestedLoad = _saveSlot;

        _saveStore = new(_saveDirectory);
    }

    // El arranque enlaza la sesión con el mundo después de resolver la carga y el punto de entrada.
    private void ApplyGameSaveStartup()
    {
        if (_requestedLoad is null)
            return;

        var result = _saveStore.Load(_requestedLoad, _session);
        if (!result.Success)
            throw new InvalidDataException("GameSave startup load rejected: " + result.Reason);

        _session = result.Candidate!;
        CaptureGameSavePlaytestBaseline();
        GD.Print($"GAMESAVE_{GameSaveVersionLabel}_LOADED " + Path.Combine(_saveDirectory, _requestedLoad));
    }

    private void SetupGameSavePresentation()
    {
        string version = GameSaveVersionLabel;
        var label = new Label
        {
            Text = $"F5: guardar {version} · F9: cargar {version} (solo mundo estable)",
            Position = new(24, 844)
        };
        label.AddThemeFontSizeOverride("font_size", 14);
        AddChild(label);
        GD.Print($"GAMESAVE_{version}_STORAGE " + _saveDirectory);
    }

    private bool HandleGameSaveKey(Key key)
    {
        switch (key)
        {
            case Key.F5:
                SaveCurrentGame();
                return true;
            case Key.F9:
                ReloadCurrentGame();
                return true;
            default:
                return false;
        }
    }

    private void SaveCurrentGame()
    {
        var saved = _saveStore.Save(_saveSlot, _session);
        _inspect.Text = saved.Success
            ? $"GameSave {GameSaveVersionLabel} guardado: " + SaveFile
            : "Guardado rechazado: " + saved.Reason;
        if (_normalCampaign && _campaignSaveStatus is not null)
        {
            _campaignSaveStatus.Text = saved.Success
                ? "Partida guardada · F5: guardar · F9: cargar"
                : "No se pudo guardar: " + saved.Reason;
        }
    }

    private void ReloadCurrentGame()
    {
        var loaded = _saveStore.Load(_saveSlot, _session);
        if (!loaded.Success)
        {
            _inspect.Text = "Carga rechazada: " + loaded.Reason;
            if (_normalCampaign && _campaignSaveStatus is not null)
                _campaignSaveStatus.Text = _inspect.Text;
            return;
        }

        // F9 reutiliza el host. Los controles y la presentación deben seguir al nuevo candidato.
        _session = loaded.Candidate!;
        _departingActorSprites008.Clear();
        BindActiveSession(_overworldOwner!);
        _trainerMenu = _session.Events is null
            ? null
            : new(_session.Events, _session.GameState.PlayerIdentity, _session.PlayerName, (PlayerAvatar)_session.PlayerGender);
        _trainerOverlay?.Present(null);
        _held.Clear();
        _lastMap = null;
        _shownExecution = null;
        _shownRevision = -1;

        _inspect.Text = $"GameSave {GameSaveVersionLabel} cargado: " + SaveFile;
        if (_normalCampaign && _campaignSaveStatus is not null)
            _campaignSaveStatus.Text = "Partida cargada · F5: guardar · F9: cargar";
    }
}
