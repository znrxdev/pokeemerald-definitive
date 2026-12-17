using Godot;
using Emerald.Application;
using Emerald.MapImport;
using Emerald.World;
using File = System.IO.File;

public partial class TraversalHost : Control
{
    private OverworldSessionOwner? _overworldOwner;
    private TraversalSession _session = null!;
    private IReadOnlyDictionary<string, MapPlacement> _placements = null!;
    private SubViewport _viewport = null!;
    private Camera2D _camera = null!;
    private Sprite2D _avatar = null!;
    private Node2D _actorLayer = null!;
    private Label _status = null!, _details = null!, _inspect = null!;
    private TextureRect _picture = null!;
    private readonly Dictionary<string, Node2D> _nodes = [];
    private readonly Dictionary<string, ImportedMap> _maps = [];
    private readonly Dictionary<string, Sprite2D> _npcs = [];
    private readonly Dictionary<string, ActorSnapshot> _renderActors = [];
    private readonly HashSet<string> _renderOccupants = [];
    private readonly HashSet<string> _departingActorSprites = [];
    private readonly HashSet<Key> _held = [];
    private GameKeyBindings _productBindings = new();
    private GameOptions? _productOptions;
    private string? _visibleMap;
    private ColorRect _warpShade = null!;
    private PanelContainer _dialoguePanel = null!;
    private Label _dialogueSpeaker = null!, _dialogueText = null!, _dialogueHint = null!;
    private string? _evidence;
    private bool _normalCampaign;
    private ClockOverlay? _clockOverlay;
    private int _truckDoorState = -1;
    private bool _finishing;
    private bool _ready;

    public override void _Ready()
    {
        try
        {
            string[] args = OS.GetCmdlineUserArgs();
            ReadSessionOwner(args);
            if (TryRunAssetTool(args))
                return;

            // La prueba de guardado elige el entrenador antes de cargar el mapa.
            ReadGameSaveArguments(args);
            ReadCampaignPlaytestArguments(args);
            var trainerStart = ReadTrainerDevelopmentStart(args);
            if (TryRunMapTool(args))
                return;

            ReadFieldReplayArguments(args);
            _productBindings = _overworldOwner?.Bindings ?? ProductControls.Load(args);
            _productOptions = _overworldOwner?.Options;

            var entry = SelectFieldEntry();
            _normalCampaign = entry != FieldEntry.Standalone;
            BeginContentReview(args);
            var maps = LoadFieldMaps();
            if (_normalCampaign)
            {
                var campaign = LoadCampaignResources(maps);
                _contentReview?.Loaded();
                StartCampaignSession(entry, campaign, args);
                PlaceFieldMaps(campaign.Maps, campaign.NativePlacements);
            }
            else
            {
                StartStandaloneSession(maps, trainerStart, args);
                PlaceFieldMaps(maps, []);
            }

            GameAudioVolume.Apply(_productOptions ?? _session.EffectiveOptions);
            StartFieldPresentation(args);
            _contentReview?.Ready(_session.Snapshot.Map);
            if (_contentReview is not null && args.Contains("--content-memory"))
                GD.Print($"FIELD_MEMORY retained={GC.GetTotalMemory(true)}");
            RunFieldStartupChecks(args);
        }
        catch (Exception error)
        {
            if (!RecoverPersonalPlayAfterScenarioFailure(error))
                Fail(error);
        }
    }

    private void StartFieldPresentation(string[] args)
    {
        BuildUi();
        BuildWorld();
        SetupTrainerPresentation();
        SetupGameSavePresentation();
        SetupCampaignPresentation();
        if (_normalCampaign)
            SetupDeveloperField(args);

        _ready = true;
        UpdateVisual(0);
        ShowScenarioRecoveryNotice();
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!_ready || _finishing)
            return;
        if (_developerFieldMenu?.Visible == true)
            return;
        if (_worldFixCapturePending)
            return;
        CompletePcMosaicConfirmation();
#if DEBUG
        if (_statItemFramePending || _wallyRecallCapturePending || _ownerFramePending)
            return;
        DrivePokedexProof();
        DriveRunningProof();
        DriveRoute102Proof();
        if (_finishing || _statItemFramePending || _wallyRecallCapturePending || _ownerFramePending)
            return;
#endif
        DriveStartupWorldValidation();
        if (_finishing)
            return;
        try
        {
            if (AdvanceBattlePresentation())
                return;
            if (AdvanceEvolution())
                return;
            if (_productPause)
            {
                AdvanceSourceSave();
                _session.Events?.TickFieldMenuFrame();
                UpdateServicesOverlay();
                AnimatePokedexCry();
                return;
            }
            if (PerformanceEnabled && DrivePerformance())
                return;
            long next = _session.Snapshot.Tick + 1;
            DriveFieldPlaytests(next);
            if (_finishing)
                return;

            long logicStart = PerformanceEnabled ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            _contentReview?.BeforeStep();
            var snapshot = _session.Tick(HeldDirection(), _normalCampaign && _held.Contains(Key.X));
            _contentReview?.AfterStep(snapshot.Map);
            if (logicStart != 0)
                RecordLogic(logicStart);
            long atlasStart = PerformanceEnabled ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            if (_nodes[snapshot.Map].GetNodeOrNull<AmbientMapAnimation>("AmbientAnimation136") is { } ambient)
                ambient.AdvanceTick();
            if (atlasStart != 0)
                RecordAtlas(atlasStart);
            RecordFieldReplayTick(snapshot);
        }
        catch (Exception ex) { Fail(ex); }
    }

    public override void _Process(double delta)
    {
        if (!_ready)
            return;
        long visualStart = PerformanceEnabled ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
#if DEBUG
        long reviewStarted = ReviewEnabled ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
#endif
        float fraction = (float)Engine.GetPhysicsInterpolationFraction();
        UpdateVisual(fraction);
        UpdateDeveloperCollision();
        UpdateDeveloperDiagnostics(delta);
        DriveDeveloperFieldProof();
        if (visualStart != 0)
            RecordFrame(delta, visualStart);
#if DEBUG
        if (reviewStarted != 0 && _reviewCpu.Count < 18000)
        {
            _reviewCpu.Add(System.Diagnostics.Stopwatch.GetElapsedTime(reviewStarted).TotalMilliseconds);
            _reviewDelta.Add(delta);
        }
#endif
        RecordFieldReplayFrame(fraction);
    }

    private void Fail(Exception e)
    {
        GD.PushError(e.ToString());
        if (_evidence is not null)
        {
            System.IO.Directory.CreateDirectory(_evidence);
            File.WriteAllText(System.IO.Path.Combine(_evidence, "failure.txt"), e.ToString());
        }
        GetTree().Quit(1);
    }

    private void OpenDiagnostic(string scene)
    {
        if (_normalCampaign)
            return;
        if (_session.Events?.IsActive == true || _session.WarpSnapshot.InputLocked)
        {
            _inspect.Text = "El evento conserva el control; termina el diálogo antes de cambiar de pantalla.";
            return;
        }
        GetTree().ChangeSceneToFile(scene);
    }
}
