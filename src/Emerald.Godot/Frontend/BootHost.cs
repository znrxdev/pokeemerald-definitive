using System.Text.Json;
using Emerald.Application;
using Godot;

/// <summary>Starts the title screen and hands a new or continued campaign to the field.</summary>
public partial class BootHost : Control
{
    private FrontendSession _session = null!;
    private FrontendCanvas _canvas = null!;
    private OverworldSessionOwner _overworldOwner = null!;
    private FrontendPreferencesStore _preferencesStore = null!;
    private GameKeyBindings _bindings = new();
    private readonly NamingKeyboard _naming = new();
    private FrontendPhase? _previousPhase;
    private bool _preferencesBlocked;
    private bool _ready;
    private bool _finishing;
    private string _notice = "";

    public override void _Ready()
    {
        try
        {
            string[] args = OS.GetCmdlineUserArgs();
            if (OS.HasFeature("standalone_forge"))
                args = ForgeLaunch.InstalledArguments(args, Path.GetDirectoryName(OS.GetExecutablePath())!);
            _evidence = ReadEvidenceDirectory(args);
            if (ForgeLaunch.Requested(args))
            {
                OpenForgePackage(args);
                return;
            }

            if (TryRunStandaloneDiagnostic(args))
                return;

            StartFrontend(args);
        }
        catch (Exception error)
        {
            Fail(error);
        }
    }

    private void StartFrontend(string[] args)
    {
        ConfigureFrontendReplay(args);
        _overworldOwner = OverworldSessionOwner.ForTree(GetTree());
        _overworldOwner.InitializeDeveloperAccess(args.Contains("--developer-mode", StringComparer.Ordinal));
        // Medición separada del recorrido cronometrado. La recolección altera los tiempos de arranque.
        bool profile = args.Contains("--content-memory") && args.Any(arg => arg.StartsWith("--evidence-dir=", StringComparison.Ordinal));
        long retained = profile ? GC.GetTotalMemory(true) : 0;
        long allocated = profile ? GC.GetTotalAllocatedBytes(true) : 0;
        _overworldOwner.ResolveNativeCampaign();
        if (profile)
        {
            long opened = GC.GetTotalAllocatedBytes(true) - allocated;
            GD.Print($"PACKAGE_MEMORY allocated={opened} retained={GC.GetTotalMemory(true) - retained}");
        }
        string? nativeProof = NativeCampaignPlaytest.Read(args, _overworldOwner.NativeCampaign);
        _replay |= nativeProof is not null;

        bool returnToPersonalMenu = _overworldOwner.TakePersonalMenuRequest();
        var storage = GameLaunchStorage.Resolve(ProjectSettings.GlobalizePath("user://"), args,
            enterDeveloperMode: _overworldOwner.DeveloperLauncherFrontend);
        var summary = storage.DeveloperMode ? null : new GameSaveStore(storage.SaveDirectory).ReadSummary(storage.SaveSlot);
        if (nativeProof is not null && summary is null)
            throw new InvalidOperationException("Complete the ordinary private starter sequence before running the native campaign proof.");

        _preferencesStore = new(storage.PreferencesDirectory);
        var preferences = LoadFrontendPreferences(_preferencesStore, out _preferencesBlocked);
        if (_preferencesBlocked)
            _notice = "CONFIG INVALID; KEPT";
        _bindings = preferences.EffectiveBindings;
        GameAudioVolume.Apply(preferences.EffectiveOptions);

        string source = Godot.FileAccess.GetFileAsString("res://Frontend/content.json");
        var content = JsonSerializer.Deserialize<FrontendContent>(source)
            ?? throw new InvalidDataException("Missing frontend content.");
        _session = new(content, preferences.EffectiveOptions, canContinue: summary is not null,
            playOpening: !returnToPersonalMenu, developerLauncher: storage.DeveloperMode,
            readDeveloperAccess: () => _overworldOwner.DeveloperAccessEnabled);
        if (returnToPersonalMenu)
            _session.Confirm();

        _canvas = new() { Session = _session, Naming = _naming, Bindings = _bindings, SaveSummary = summary };
        AddChild(_canvas);
        Resized += Layout;
        Layout();

        InitializeStartupValidation(args);
        InitializeOpening(args);
        InitializeDeveloperFrontend(args);
        DeveloperUnlockPlaytest.Attach(GetTree(), args);
        DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.NoFocus, IsFrontendReplay);
        _ready = true;
        Render();
        GD.Print("FRONTEND_READY native pixel UI; source text; independent configuration; fixed60Hz");
    }

    private void OpenForgePackage(string[] args)
    {
        var forge = ForgeLaunch.Open(args, ProjectSettings.GlobalizePath("user://"));
        if (forge.Standalone)
            GetWindow().Title = forge.Package.Project.Name;
        _overworldOwner = OverworldSessionOwner.ForTree(GetTree());
        _overworldOwner.InitializeDeveloperAccess(commandLineOptIn: !forge.Standalone);
        _overworldOwner.Forge = forge;
        var preferences = LoadFrontendPreferences(new(forge.Storage.PreferencesDirectory), out _);
        _overworldOwner.Options = preferences.EffectiveOptions;
        _overworldOwner.Bindings = preferences.EffectiveBindings;
        OpenTraversalScene();
    }

    private static FrontendPreferences LoadFrontendPreferences(FrontendPreferencesStore store, out bool blocked)
    {
        blocked = false;
        try
        {
            return store.Load();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException
            or JsonException or NotSupportedException)
        {
            blocked = true;
            GD.Print("FRONTEND_CONFIG_REJECTED " + error.Message);
            return new();
        }
    }

    private void SavePreferences()
    {
        if (_preferencesBlocked)
            return;

        _preferencesStore.Save(_preferencesStore.Load() with { Options = _session.Options, Bindings = _bindings });
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!_ready || _finishing || _capturePending)
            return;

        try
        {
            if (ProcessOpening())
                return;

            DriveFrontendPlaytests();
            if (_finishing)
                return;

            _session.Tick();
            Render();
            CheckReplayBudget();

            switch (_session.Snapshot.Phase)
            {
                case FrontendPhase.ContinueRequested when !_capturePending:
                    StartContinue();
                    break;
                case FrontendPhase.ReadyForTruck when !_canvas.BirchInputLocked:
                    StartCampaign();
                    break;
            }
        }
        catch (Exception error)
        {
            Fail(error);
        }
    }

    private void StartCampaign()
    {
        if (_startupValidation is not null)
            FinishStartupProof("READY_FOR_EXISTING_TRUCK", exit: false);

        _finishing = true;
        SavePreferences();
        if (_replay)
            SaveFrontendReplay();

        _overworldOwner.NewGameProfile = _session.Profile;
        _overworldOwner.RequestedContinue = false;
        _overworldOwner.Options = _session.Options;
        _overworldOwner.Bindings = _bindings;
        OpenTraversalScene();
    }

    private void StartContinue()
    {
        _finishing = true;
        _overworldOwner.RequestedContinue = true;
        _overworldOwner.Options = _session.Options;
        _overworldOwner.Bindings = _bindings;
        OpenTraversalScene();
    }

    private void OpenTraversalScene() =>
        GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, "res://TraversalHost.tscn");

    private void Layout()
    {
        if (_canvas is null)
            return;

        _canvas.Scale = Size / FrontendCanvas.LogicalSize;
        _canvas.Position = Vector2.Zero;
    }

    private void Render()
    {
        var snapshot = _session.Snapshot;
        if (snapshot.Phase == FrontendPhase.Options)
            GameAudioVolume.Apply(snapshot.Options);
        bool phaseChanged = _previousPhase != snapshot.Phase;
        if (phaseChanged)
        {
            if (snapshot.Phase == FrontendPhase.NameEntry)
            {
                _naming.Reset(snapshot.Name);
                _notice = "";
            }
            if (IsFrontendReplay)
                _trace.Add(snapshot);
            _previousPhase = snapshot.Phase;
        }

        _canvas.Controls = _controls;
        _canvas.ControlSelection = _controlSelection;
        _canvas.CapturingBinding = _bindingCapture;
        _canvas.Bindings = _bindings;
        _canvas.Notice = _notice;
        _canvas.QueueRedraw();
        _canvas.Visible = snapshot.Phase is not (FrontendPhase.Opening or FrontendPhase.Title);
        RenderOpening(snapshot, phaseChanged);
        if (phaseChanged && snapshot.Phase == FrontendPhase.DeveloperScenarios)
            ShowDeveloperScenarios();
    }

    private void Fail(Exception error)
    {
        GD.PushError(error.ToString());
        GetTree().Quit(1);
    }
}
