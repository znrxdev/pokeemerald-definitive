using Godot;
using Emerald.Application;
using Emerald.Content;
using Emerald.MapImport;
using Emerald.World;
using System.Text.Json;
using File = System.IO.File;

public partial class TraversalHost : Control
{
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
    private readonly Dictionary<string, ActorSnapshot> _renderActors102 = [];
    private readonly HashSet<string> _renderOccupants102 = [];
    private readonly HashSet<string> _departingActorSprites008 = [];
    private readonly HashSet<Key> _held = [];
    private GameKeyBindings001 _productBindings = new();
    private GameOptions? _productOptions;
    private readonly List<TraversalSnapshot> _frames = [];
    private readonly List<object> _inputEvents = [];
    private readonly List<object> _visualChecks = [];
    private readonly List<object> _renderFrames = [];
    private string? _lastMap;
    private string? _visibleMap;
    private MovementReplayDefinition? _movementReplay;
    private readonly List<MovementReplayFrame> _movementFrames = [];
    private readonly List<object> _movementVisualFrames = [];
    private EventReplayDefinition? _interiorReplay;
    private readonly List<object> _interiorFrames = [];
    private ColorRect _warpShade = null!;
    private static string[] RegisteredMaps() => JsonSerializer.Deserialize<string[]>(Godot.FileAccess.GetFileAsString("res://WorldMaps.json"))!;
    private TraversalReplay? _replay;
    private EventReplayDefinition? _eventReplay;
    private readonly List<EventReplayFrame> _eventFrames = [];
    private PanelContainer _dialoguePanel = null!;
    private Label _dialogueSpeaker = null!, _dialogueText = null!, _dialogueHint = null!;
    private long _shownRevision = -1;
    private string? _shownExecution;
    private string? _evidence;
    private string? _replayDirection;
    private bool _normalCampaign;
    private ClockOverlay066? _clockOverlay;
    private int _truckDoorState = -1;
    private bool _finishing, _ready;
    public override void _Ready()
    {
        try
        {
            var args = OS.GetCmdlineUserArgs();
            var menuOwner = GetTree().Root.GetNodeOrNull<OverworldSessionOwner>("OverworldSessionOwner");
            _forgeLaunch = menuOwner?.Forge;
            _installedNativeCampaign = menuOwner?.NativeCampaign;
            if (_forgeLaunch is null && ForgeLaunch.Requested(args))
                throw new InvalidOperationException("Start Forge packages through BootHost.");
            _developerScenario = menuOwner?.DeveloperScenario;
            if (args.FirstOrDefault(a => a.StartsWith("--build-world-presentation001=")) is { } worldAssets)
            {
                WorldPresentationAssets001.Build(worldAssets.Split('=', 2)[1]);
                GetTree().Quit();
                return;
            }
            if (args.FirstOrDefault(a => a.StartsWith("--build-battle-visual-assets003=")) is { } visualAssets)
            {
                BattleVisualAssets003.Build(visualAssets.Split('=', 2)[1]);
                GetTree().Quit();
                return;
            }
            if (args.Contains("--startup-art-proof"))
            {
                var gallery = new HeroArtGallery001();
                AddChild(gallery);
                gallery.Run(args.First(a => a.StartsWith("--evidence-dir="))[15..]);
                return;
            }
            if (args.FirstOrDefault(a => a.StartsWith("--build-original-heroes004=")) is { } originalHeroes)
            {
                StartupAssets001.Build(originalHeroes.Split('=', 2)[1], originalHeroesOnly: true);
                GetTree().Quit();
                return;
            }
            if (args.FirstOrDefault(a => a.StartsWith("--build-startup-assets=")) is { } startupAssets)
            {
                StartupAssets001.Build(startupAssets.Split('=', 2)[1]);
                GetTree().Quit();
                return;
            }
            if (args.Contains("--build-battle-cards001"))
            {
                BattleArtAssets001.BuildOriginalCards(args.FirstOrDefault(a => a.StartsWith("--card-output="))?[14..]);
                GetTree().Quit();
                return;
            }
            if (args.Contains("--build-battle-art001"))
            {
                BattleArtAssets001.Build(args.First(a => a.StartsWith("--art-source="))[13..]);
                GetTree().Quit();
                return;
            }
            ReadGameSaveArguments(args, menuOwner is null ? null : _developerScenario is not null);
            ReadCampaignPlaytestArguments(args);
            var development = ReadTrainerDevelopmentStart(args);
            if (args.Contains("--map-replay"))
            {
                GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, "res://MapHost.tscn");
                return;
            }
            if (args.Contains("--poc-replay"))
            {
                GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, "res://Main.tscn");
                return;
            }
            if (args.FirstOrDefault(a => a.StartsWith("--build-map=", StringComparison.Ordinal)) is { } mapBuild)
            {
                MapResourceBuilder.Build(mapBuild.Split('=', 2)[1]);
                GetTree().Quit();
                return;
            }
            if (args.Contains("--build-map-resources"))
            {
                foreach (var name in new[] { "LittlerootTown", "Route101", "OldaleTown" })
                    MapResourceBuilder.Build(name);
                GetTree().Quit();
                return;
            }
            if (args.Contains("--build-interior-resources"))
            {
                foreach (var name in RegisteredMaps().Skip(3))
                    MapResourceBuilder.Build(name);
                GetTree().Quit();
                return;
            }
            if (args.Contains("--interior-visuals"))
            {
                var oracle = new InteriorVisualCapture();
                AddChild(oracle);
                oracle.Run(RegisteredMaps().Skip(3).ToArray(), args.First(a => a.StartsWith("--evidence-dir="))[15..]);
                return;
            }
            bool replay = args.Contains("--movement-replay") || args.Contains("--interiors-replay") || args.Contains("--traversal-replay") || args.Contains("--events-replay");
            DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.NoFocus, replay);
            _evidence = args.FirstOrDefault(a => a.StartsWith("--evidence-dir=", StringComparison.Ordinal))?[15..];
            if (args.Contains("--traversal-replay"))
                _replay = JsonSerializer.Deserialize<TraversalReplay>(Godot.FileAccess.GetFileAsString("res://Fixtures/traversal-replay.json"))!;
            if (args.Contains("--events-replay"))
                _eventReplay = JsonSerializer.Deserialize<EventReplayDefinition>(Godot.FileAccess.GetFileAsString("res://Fixtures/events-052-replay.json"))!;
            if (args.Contains("--interiors-replay"))
                _interiorReplay = JsonSerializer.Deserialize<EventReplayDefinition>(Godot.FileAccess.GetFileAsString("res://Fixtures/interiors-054-replay.json"))!;
            if (args.Contains("--movement-replay"))
                _movementReplay = JsonSerializer.Deserialize<MovementReplayDefinition>(Godot.FileAccess.GetFileAsString("res://Fixtures/movement-057-replay.json"))!;
            _productBindings = menuOwner?.Bindings ?? ProductControls001.Load(args);
            _productOptions = menuOwner?.Options;
            _normalCampaign = _forgeLaunch is not null || menuOwner?.NewGameProfile is not null || menuOwner?.RequestedContinue == true || menuOwner?.Session?.IsCampaign == true || _developerScenario is not null;
            var extensions = _normalCampaign
                ? ProjectWorldExtensions.Read(Godot.FileAccess.GetFileAsString("res://WorldExtensions.json"))
                : null;
            var mapNames = _replay is not null || _eventReplay is not null
                ? new[] { "LittlerootTown", "Route101", "OldaleTown" }
                : RegisteredMaps().Concat(extensions?.Maps.Select(map => map.Name) ?? []);
            foreach (string name in mapNames)
            {
                try
                {
                    var map = MapResourceBuilder.Read(name);
                    _ = ImportedWorldAdapter.Adapt(map);
                    _maps.Add(map.Header.GetProperty("id").GetString()!, map);
                }
                catch (Exception ex) when (name != "LittlerootTown" && _replay is null && _eventReplay is null)
                {
                    GD.Print($"REGISTERED_MAP_UNAVAILABLE {name}: {ex.Message}");
                }
            }
            var maps = _maps.Values.Select(ImportedWorldAdapter.Adapt)
                .Select(map => _normalCampaign ? PokemonCenterMaintenance001.Apply(map) : map);
            var catalogue = extensions?.Apply(maps) ?? new WorldMapCatalogue(maps);
            var validateWarpResources = CaptureWarpResourceValidator(_maps);
            var content = _replay is null ? EventContentCatalog.Read(Godot.FileAccess.GetFileAsString("res://Events/source-events.json")) : null;
            InteriorStartupState? startup = null;
            if (_replay is null && _eventReplay is null)
            {
                var original = JsonSerializer.Deserialize<SourceEventBundle>(Godot.FileAccess.GetFileAsString("res://Events/source-events.json"), EventContentCatalog.JsonOptions)!;
                var interiors = JsonSerializer.Deserialize<SourceEventBundle>(Godot.FileAccess.GetFileAsString("res://Events/interior-events-054.json"), EventContentCatalog.JsonOptions)!;
                content = new EventContentCatalog(new(1, original.Events.Concat(interiors.Events).ToArray(), original.Dialogues.Concat(interiors.Dialogues).DistinctBy(d => d.Id).ToArray(), original.MacroSourceSha256));
                startup = JsonSerializer.Deserialize<InteriorStartupState>(Godot.FileAccess.GetFileAsString("res://InteriorVisibility.json"))!;
            }
            if (_replay is null && _eventReplay is null && _interiorReplay is null)
            {
                var original = JsonSerializer.Deserialize<SourceEventBundle>(Godot.FileAccess.GetFileAsString("res://Events/source-events.json"), EventContentCatalog.JsonOptions)!;
                var interiors = JsonSerializer.Deserialize<SourceEventBundle>(Godot.FileAccess.GetFileAsString("res://Events/interior-events-054.json"), EventContentCatalog.JsonOptions)!;
                var movements = JsonSerializer.Deserialize<SourceEventBundle>(Godot.FileAccess.GetFileAsString("res://Events/movement-events-057.json"), EventContentCatalog.JsonOptions)!;
                var replacement = movements.Events.Select(e => e.Id).ToHashSet();
                content = new(new(1, original.Events.Concat(interiors.Events).Where(e => !replacement.Contains(e.Id)).Concat(movements.Events).ToArray(),
                    original.Dialogues.Concat(interiors.Dialogues).Concat(movements.Dialogues).DistinctBy(d => d.Id).ToArray(), original.MacroSourceSha256), movementEnabled: true, trainerBattlesEnabled: true);
            }
            var start = _movementReplay?.Start;
            var existingOwner = menuOwner;
            SourceEventBundle[] campaignBundles = [];
            SourceMapScriptDefinition[] campaignScripts = [];
            IReadOnlyList<IReadOnlyDictionary<string, NativePoint>> nativePlacements = [];
            if (_normalCampaign)
            {
                campaignBundles = ReadCampaignBundles();
                var centers = ProjectPokemonCenters.Bind(catalogue,
                    Godot.FileAccess.GetFileAsString("res://Events/center-bindings.json"), campaignBundles);
                content = ReadCampaignContent([.. campaignBundles, centers.Bundle, PokemonCenterMaintenance001.Content()]);
                campaignScripts = [.. ReadCampaignScripts(), .. centers.MapScripts];
                startup = null;
            }
            if (_normalCampaign && _forgeLaunch is { } activeForge)
            {
                var package = activeForge.Package;
                var native = NativeWorldAdapter.Adapt(package.Project, package.Fingerprint, catalogue.Maps, content, NativeDialogueFormatter());
                catalogue = native.Maps;
                content = native.Events;
                _nativePackages = [package];
                nativePlacements = NativeLayout.Place(package.Project);
            }
            else if (_normalCampaign && _installedNativeCampaign is { } deployment)
            {
                var native = NativeCampaignWorld.Mount(catalogue, content!, deployment, NativeDialogueFormatter());
                catalogue = native.Maps;
                content = native.Events;
                _nativePackages = deployment.Packages;
                nativePlacements = native.ConnectedComponents;
            }
            if (_nativePackages.Count != 0)
            {
                var legacyResources = validateWarpResources;
                validateWarpResources = map => map.AuthoredPackageId is not null ? WarpResourceStatus.Available : legacyResources(map);
            }
            if (_forgeLaunch is { } forge)
            {
                if (File.Exists(SaveFile))
                {
                    _session = CreateCampaignLoadTemplate(catalogue, content!, campaignScripts, validateWarpResources, existingOwner!.Options);
                    _requestedLoad = _saveSlot;
                }
                else
                {
                    var reset = campaignBundles.SelectMany(bundle => bundle.Events)
                        .Last(entry => entry.Id == "EventScript_ResetAllMapFlags").Program!;
                    _session = NewGameSessionFactory.Create(catalogue, content!, new("FORGE", PlayerAvatar.Brendan), reset,
                        campaignScripts, ReadCampaignDoors(), validateWarpResources, existingOwner!.Options, 87453);
                    _session.PrepareForgeCampaign(forge.Spawn, member => FindFollowerArt(member) is not null);
                }
            }
            else if (_developerScenario is { } scenario && (existingOwner!.RestoreDeveloperScenario || !File.Exists(SaveFile)))
            {
                var reset = campaignBundles.SelectMany(bundle => bundle.Events)
                    .Last(entry => entry.Id == "EventScript_ResetAllMapFlags").Program!;
                var prepared = NewGameSessionFactory.Create(catalogue, content!, new("PRUEBA", PlayerAvatar.Brendan), reset,
                    campaignScripts, ReadCampaignDoors(), validateWarpResources, existingOwner.Options, 87453);
                PublishDeveloperStart(prepared, scenario, existingOwner.RestoreDeveloperScenario);
                existingOwner.RestoreDeveloperScenario = false;
            }
            else if (_normalCampaign && existingOwner?.NewGameProfile is { } profile)
            {
                var reset = campaignBundles.SelectMany(bundle => bundle.Events)
                    .Last(entry => entry.Id == "EventScript_ResetAllMapFlags").Program!;
                _session = NewGameSessionFactory.Create(catalogue, content!, profile, reset, campaignScripts, ReadCampaignDoors(), validateWarpResources, existingOwner.Options);
                existingOwner.NewGameProfile = null;
            }
            else if (_normalCampaign)
            {
#if DEBUG
                var clock = CreateBerryProofClock002(args);
#else
                WorldClock? clock = null;
#endif
                _session = existingOwner?.Session ??
                    CreateCampaignLoadTemplate(catalogue, content!, campaignScripts, validateWarpResources, existingOwner?.Options, clock);
                if (existingOwner?.RequestedContinue == true)
                {
                    _requestedLoad = _saveSlot;
                    existingOwner.RequestedContinue = false;
                }
                if (_developerScenario is not null)
                    _requestedLoad = _saveSlot;
            }
            else
                _session = new(catalogue, start?.Map ?? development?.Map ?? "MAP_LITTLEROOT_TOWN", start?.X ?? development?.X ?? 10, start?.Y ?? development?.Y ?? 10, start?.Facing ?? development?.Facing ?? Facing.Down, eventContent: content,
                    warpResources: _replay is null && _eventReplay is null ? validateWarpResources : null, startup: startup,
                    gameState: PrepareBreakthroughIdentity(existingOwner?.Session?.GameState ?? development?.CreateState(), args), trainers: BreakthroughTrainerConfiguration(args, development));
            ApplyGameSaveStartup();
            if (_forgeLaunch is { OverrideSpawn: true } explicitForge && _requestedLoad is not null)
                _session.ApplyForgeSpawn(explicitForge.Spawn);
            if (_replay is null)
            {
                var owner = menuOwner ?? OverworldSessionOwner.ForTree(GetTree());
                _overworldOwner = owner;
                owner.InitializeDeveloperAccess(args.Contains("--developer-mode", StringComparer.Ordinal));
                if (owner.Session is not null && !_normalCampaign && _requestedLoad is null && development is null && _movementReplay is null && _interiorReplay is null && _eventReplay is null)
                    _session = owner.Session;
                else
                    owner.Session = _session;
                if (_session.IsCampaign)
                    _session.BindDeveloperAccess(() => owner.DeveloperAccessEnabled);
            }
            var placements = new Dictionary<string, MapPlacement>(ConnectedMapLayout.Place(catalogue, "MAP_LITTLEROOT_TOWN"));
            if (nativePlacements.Count > 0)
                AddNativePlacements(nativePlacements, placements);
            foreach (var map in catalogue.Maps)
                placements.TryAdd(map.Id, new(map.Id, 0, 0));
            _placements = placements;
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
            if (args.Contains("--world-fixes-validation=depth"))
            {
                RunActorDepthProof001();
                return;
            }
            if (args.Contains("--battle-presentation-proof"))
            {
                RunBattlePresentationProof001();
                return;
            }
            GD.Print($"TRAVERSAL_READY original avatar; Application→World; maps={_maps.Count}; fixed ticks=60; no Godot collision authority");
            if (_forgeLaunch?.Proof is { } forgeProof)
                RunForgeProof(forgeProof);
            if (NativeCampaignPlaytest.Read(args, _installedNativeCampaign) is { } nativeProof)
                RunNativeCampaignProof(nativeProof);
        }
        catch (Exception ex) { if (!RecoverPersonalPlayAfterScenarioFailure(ex)) Fail(ex); }
    }
    // The load boundary requires a settled template. It never publishes a starting party or trainer ID.
    private static TraversalSession CreateCampaignLoadTemplate(WorldMapCatalogue catalogue, EventContentCatalog content,
        SourceMapScriptDefinition[] scripts, Func<WorldMap, WarpResourceStatus> resources, GameOptions? options,
        WorldClock? clock = null) =>
        new(catalogue, "MAP_INSIDE_OF_TRUCK", 2, 2, eventContent: content, warpResources: resources,
            gameState: ApplicationGameState.Empty(0), mapScripts: scripts, doors: ReadCampaignDoors(), options: options,
            deferLifecycle: true, clockState: clock);

    private static Label Text(string text, int size = 16)
    {
        var l = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", new Color("dcebe4"));
        return l;
    }
    private void BuildUi()
    {
        var bg = new ColorRect { Color = new Color("101e23"), MouseFilter = MouseFilterEnum.Ignore };
        bg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(bg);
        var margin = new MarginContainer();
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        foreach (string edge in new[] { "left", "right", "top", "bottom" })
            margin.AddThemeConstantOverride("margin_" + edge, 24);
        AddChild(margin);
        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 12);
        margin.AddChild(root);
        root.AddChild(Text("POKÉMON ESMERALDA · EDICIÓN DEFINITIVA", 26));
        root.AddChild(Text("Overworld 049 · recorrido lógico C# · Villa Raíz ↔ Ruta 101 ↔ Pueblo Escaso", 17));
        var body = new HBoxContainer();
        body.AddThemeConstantOverride("separation", 24);
        root.AddChild(body);
        var visual = new VBoxContainer();
        body.AddChild(visual);
        BuildWorldViewport();
        _picture = new TextureRect { CustomMinimumSize = new Vector2(720, 480), Texture = _viewport.GetTexture(), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, TextureFilter = TextureFilterEnum.Nearest };
        visual.AddChild(_picture);
        _picture.GuiInput += Inspect;
        _dialoguePanel = new PanelContainer { Position = new Vector2(12, 306), Size = new Vector2(696, 162), Visible = false, MouseFilter = MouseFilterEnum.Ignore };
        _picture.AddChild(_dialoguePanel);
        var dialogueStyle = new StyleBoxFlat { BgColor = new Color("f8f8e8"), BorderColor = new Color("526578"), BorderWidthLeft = 4, BorderWidthRight = 4, BorderWidthTop = 4, BorderWidthBottom = 4, ContentMarginLeft = 12, ContentMarginRight = 12, ContentMarginTop = 8, ContentMarginBottom = 8 };
        _dialoguePanel.AddThemeStyleboxOverride("panel", dialogueStyle);
        var dialogueBox = new VBoxContainer();
        _dialoguePanel.AddChild(dialogueBox);
        _dialogueSpeaker = Text("", 14);
        _dialogueText = Text("", 17);
        _dialogueHint = Text("", 13);
        foreach (var label in new[] { _dialogueSpeaker, _dialogueText, _dialogueHint })
        {
            label.AddThemeColorOverride("font_color", new Color("263b50"));
            dialogueBox.AddChild(label);
        }
        visual.AddChild(Text("Flechas / WASD: caminar · F2: visor de mapas 044 · F3: estadísticas 043", 14));
        visual.AddChild(Text("Vista original 240 × 160 a escala 3× · clic: inspeccionar celda visible", 14));
        var side = new VBoxContainer { CustomMinimumSize = new Vector2(390, 0), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        side.AddThemeConstantOverride("separation", 10);
        body.AddChild(side);
        _status = Text("");
        side.AddChild(_status);
        _details = Text("");
        side.AddChild(_details);
        side.AddChild(Text("CAPAS DE PRESENTACIÓN", 14));
        foreach (int bgIndex in new[] { 3, 2, 1 })
        {
            int layer = bgIndex;
            var check = new CheckButton { Text = "BG" + layer, ButtonPressed = true, FocusMode = FocusModeEnum.None };
            check.Toggled += v => { foreach (var n in _nodes.Values) n.GetNode<TileMapLayer>("BG" + layer).Visible = v; };
            side.AddChild(check);
        }
        var viewer = new Button { Text = "Abrir visor diagnóstico 044", FocusMode = FocusModeEnum.None };
        viewer.Pressed += () => OpenDiagnostic("res://MapHost.tscn");
        side.AddChild(viewer);
        var stats = new Button { Text = "Abrir POC de estadísticas 043", FocusMode = FocusModeEnum.None };
        stats.Pressed += () => OpenDiagnostic("res://Main.tscn");
        side.AddChild(stats);
        _inspect = Text("Selecciona una celda.", 14);
        root.AddChild(_inspect);
        root.AddChild(Text("Z / Enter / Espacio: interactuar o continuar · X / Escape: solicitar cancelación.\nEventos originales 052: niño y carteles. Los servicios narrativos ausentes se diagnostican al completar el paso.\nNPC sin sprite: marcador diagnóstico · Villa Raíz conserva 8 SourceGaps (magenta).", 14));
    }
    private void BuildWorldViewport()
    {
        _viewport = new SubViewport
        {
            Size = new(240, 160),
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
            RenderTargetClearMode = SubViewport.ClearMode.Always,
            CanvasItemDefaultTextureFilter = Viewport.DefaultCanvasItemTextureFilter.Nearest
        };
        AddChild(_viewport);
        _warpShade = new ColorRect { Size = new(240, 160), Color = Colors.Transparent, MouseFilter = MouseFilterEnum.Ignore };
        var fade = new CanvasLayer { Layer = 90 };
        _viewport.AddChild(fade);
        fade.AddChild(_warpShade);
    }
    private void BuildWorld()
    {
        _actorLayer = new Node2D { Name = "WorldActors", ZIndex = 15, YSortEnabled = true };
        _viewport.AddChild(_actorLayer);
        foreach (var pair in _placements)
        {
            if (!_maps.TryGetValue(pair.Key, out var map))
                continue;
            if (!ResourceLoader.Exists($"res://Imported/{map.Name}/{map.Name}.tscn") || !ResourceLoader.Exists(MapResourceBuilder.AtlasTexturePath(map)))
            {
                GD.Print($"MAP_PRESENTATION_UNAVAILABLE {map.Name}; warps will reject before commit");
                continue;
            }
            var node = GD.Load<PackedScene>($"res://Imported/{map.Name}/{map.Name}.tscn").Instantiate<Node2D>();
            node.Position = new(pair.Value.X, pair.Value.Y);
            _viewport.AddChild(node);
            _nodes[pair.Key] = node;
            node.GetNodeOrNull<AmbientMapAnimation136>("AmbientAnimation136")?.SetPhysicsProcess(false);
            var gaps = new Node2D { Name = "SourceGapOverlay", ZIndex = 100, Visible = !_normalCampaign };
            node.AddChild(gaps);
            gaps.Draw += () => { var ids = map.SourceGaps.Select(g => g.AtlasIndex).ToHashSet(); foreach (var c in map.DrawCells.Where(c => ids.Contains(c.AtlasIndex))) gaps.DrawRect(new Rect2(c.X * 8, c.Y * 8, 8, 8), new Color(1, .1f, .8f, .75f)); };
            gaps.QueueRedraw();
            foreach (var obj in _session.Catalogue.Find(pair.Key)!.Objects)
            {
                string? asset = obj.GraphicsId switch
                {
                    "OBJ_EVENT_GFX_BOY_2" => "boy2",
                    "OBJ_EVENT_GFX_TWIN" => "twin",
                    "OBJ_EVENT_GFX_YOUNGSTER" => "youngster",
                    "OBJ_EVENT_GFX_BUG_CATCHER" => "bug_catcher",
                    _ => null
                };
                var npc = new Sprite2D { Position = node.Position + new Vector2(obj.X * 16 + 8, obj.Y * 16 + 16), Offset = new Vector2(0, -16), TextureFilter = TextureFilterEnum.Nearest };
                if (asset is not null)
                {
                    npc.Texture = GD.Load<Texture2D>($"res://Actors/{asset}.png");
                    npc.RegionEnabled = true;
                    npc.RegionRect = new Rect2(0, 0, 16, 32);
                }
                else
                {
                    var marker = new Polygon2D { Polygon = [new(-4, -8), new(0, -12), new(4, -8), new(0, -4)], Color = new Color("e8b765") };
                    npc.AddChild(marker);
                }
                _actorLayer.AddChild(npc);
                _npcs[$"{pair.Key}:{obj.LocalId}"] = npc;
            }
        }
        BuildWorldBorders();
        foreach (var package in _nativePackages)
            BuildForgeLayers(package);
        AddWorldAvatar();
        _camera = new Camera2D { Enabled = true, PositionSmoothingEnabled = false };
        _viewport.AddChild(_camera);
    }
    private void AddWorldAvatar()
    {
        _avatar = new Sprite2D
        {
            Texture = GD.Load<Texture2D>("res://Actors/brendan.png"),
            RegionEnabled = true,
            RegionRect = new(0, 0, 16, 32),
            Offset = new(0, -16),
            TextureFilter = TextureFilterEnum.Nearest
        };
        _actorLayer.AddChild(_avatar);
    }
    public override void _Input(InputEvent input)
    {
        if (!_ready || _finishing || input is not InputEventKey key)
            return;
        if (_fieldCodeDialog is { Visible: true } dialog)
        {
            dialog.HandleEscape(key);
            return;
        }
        Key physical = key.PhysicalKeycode != Key.None ? key.PhysicalKeycode : key.Keycode;
        if (_developerFieldMenu?.AcceptingText != true && ProductControls001.HandleWindowShortcut(key))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (HandleFieldOptions008(key, physical))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        Key code = ProductControls001.Normalize(_productBindings, physical, _productOptions);
        if (_developerFieldMenu is { Visible: true } developer)
        {
            if (physical == Key.F10 && !developer.AcceptingText)
            {
                if (key is { Pressed: true, Echo: false })
                    CloseDeveloperField();
                GetViewport().SetInputAsHandled();
            }
            else if (developer.HandleKey(key, physical, DeveloperMenuAction(physical, code)))
                GetViewport().SetInputAsHandled();
            return;
        }
        if (_evolutionPlayback105.HandleInput(_session, _battleVisual003.Busy, key, code))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (HandleEasyChatInput002(key, code))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (HandleFieldRegionMap008(code, key.Pressed))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (HandlePcPresentationInput005(key, code))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (HandleNicknameKey005(key))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (key.Echo && (_session.Events?.Menus001?.StorageGroupActive005 != true ||
            code is not (Key.Up or Key.Down or Key.Left or Key.Right)))
            return;
        if (key.Pressed && HandleBattleMoveMenuShortcut(physical, code))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (_battleVisual003.Busy)
        {
            _held.Clear();
            if (key.Pressed && !key.Echo && code == Key.Z && _battleVisual003.TrySkipEntrance101())
            {
                GetViewport().SetInputAsHandled();
                PresentBattle003();
            }
            else if (key.Pressed && !key.Echo && code is Key.Z or Key.X or Key.Escape or Key.Enter or Key.Space && _battleVisual003.ConfirmMessage())
            {
                _sourceSounds005?.PlayCaptureCue006("SE_SELECT");
                PresentBattle003();
            }
            return;
        }
        if (_session.Events?.WallyTutorial002 is { Snapshot: not null })
            return;
        if (HandleSourceSave008(code, key.Pressed))
            return;
        if (HandleDeveloperShortcut(key, physical))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (HandleProductPause(code, key.Pressed))
            return;
        if (key.Pressed)
            _held.Add(code);
        else
            _held.Remove(code);
        _inputEvents.Add(new
        {
            tick = _session.Snapshot.Tick + 1,
            key = code.ToString(),
            physical = physical.ToString(),
            pressed = key.Pressed,
            origin = _replay is null && _eventReplay is null && _interiorReplay is null && _movementReplay is null ? "product keyboard" : "Godot Input.ParseInputEvent → _Input"
        });
        if (key.Pressed && HandleGameSaveKey(code))
            return;
        if (key.Pressed && HandleTrainerKey(code))
            return;
        if (key.Pressed && code is Key.Z or Key.Enter or Key.Space)
            EventProductCommands.Activate(_session);
        if (key.Pressed && code is Key.X or Key.Escape)
            _session.Events?.CancelDialogue();
        if (_forgeLaunch is null && key.Pressed && code == Key.F2)
            OpenDiagnostic("res://MapHost.tscn");
        if (_forgeLaunch is null && key.Pressed && code == Key.F3)
            OpenDiagnostic("res://Main.tscn");
    }
    private Facing? HeldDirection()
    {
        if (_held.Contains(Key.Up) || _held.Contains(Key.W))
            return Facing.Up;
        if (_held.Contains(Key.Down) || _held.Contains(Key.S))
            return Facing.Down;
        if (_held.Contains(Key.Left) || _held.Contains(Key.A))
            return Facing.Left;
        if (_held.Contains(Key.Right) || _held.Contains(Key.D))
            return Facing.Right;
        return null;
    }
    private static Key KeyFor(string d) => d switch { "Up" => Key.Up, "Down" => Key.Down, "Left" => Key.Left, _ => Key.Right };
    private void Inject(string? d)
    {
        InputEventKey Create(string direction, bool pressed)
        {
            var code = ProductControls001.Physical(_productBindings, KeyFor(direction));
            return new InputEventKey { PhysicalKeycode = code, Keycode = code, Pressed = pressed };
        }
        using var released = _replayDirection is { } previous ? Create(previous, false) : null;
        using var held = d is not null ? Create(d, true) : null;
        if (released is not null)
            Input.ParseInputEvent(released);
        if (held is not null)
            Input.ParseInputEvent(held);
        Input.FlushBufferedEvents();
        _replayDirection = d;
    }
    public override void _PhysicsProcess(double delta)
    {
        if (!_ready || _finishing)
            return;
        if (_developerFieldMenu?.Visible == true)
            return;
        if (_worldFixCapturePending)
            return;
        CompletePcMosaicConfirmation005();
#if DEBUG
        if (_statItemFramePending002 || _wallyRecallCapturePending002 || _ownerFramePending101)
            return;
        DrivePokedexProof002();
        DriveRunningProof002();
        DriveRoute102Proof002();
        if (_finishing || _statItemFramePending002 || _wallyRecallCapturePending002 || _ownerFramePending101)
            return;
#endif
        DriveStartupWorldValidation();
        if (_finishing)
            return;
        try
        {
            if (AdvanceBattleVisual003())
                return;
            if (AdvanceEvolution105())
                return;
            if (_productPause)
            {
                AdvanceSourceSave008();
                _session.Events?.TickFieldMenuFrame005();
                UpdateServicesOverlay001();
                AnimatePokedexCry002();
                return;
            }
            if (PerformanceEnabled103 && DrivePerformance103())
                return;
            long next = _session.Snapshot.Tick + 1;
            DriveWorldFixes001(next);
            if (_finishing)
                return;
            DriveWildCampaignValidation(next);
            DriveNewGameValidation(next);
            if (_finishing)
                return;
            DriveBreakthroughProof(next);
            DriveGameSaveReadProof(next);
            DriveTrainerIntegrationProof(next);
            if (_replay is not null)
            foreach (var i in _replay.Inputs.Where(i => i.Tick == next))
                Inject(i.Direction);
            if (_movementReplay is not null)
            foreach (var i in _movementReplay.Inputs.Where(i => i.Tick == next))
            {
                var code = Enum.Parse<Key>(i.Key);
                Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = code, Keycode = code, Pressed = i.Pressed });
                Input.FlushBufferedEvents();
            }
            if (_eventReplay is not null)
            foreach (var i in _eventReplay.Inputs.Where(i => i.Tick == next))
            {
                var code = Enum.Parse<Key>(i.Key);
                Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = code, Keycode = code, Pressed = i.Pressed });
                Input.FlushBufferedEvents();
            }
            if (_interiorReplay is not null)
            foreach (var i in _interiorReplay.Inputs.Where(i => i.Tick == next))
            {
                var code = Enum.Parse<Key>(i.Key);
                Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = code, Keycode = code, Pressed = i.Pressed });
                Input.FlushBufferedEvents();
            }
            long logicStart103 = PerformanceEnabled103 ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            var snapshot = _session.Tick(HeldDirection(), _normalCampaign && _held.Contains(Key.X));
            if (_replay is not null)
                _frames.Add(snapshot);
            if (logicStart103 != 0)
                RecordLogic103(logicStart103);
            long atlasStart103 = PerformanceEnabled103 ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            if (_nodes[snapshot.Map].GetNodeOrNull<AmbientMapAnimation136>("AmbientAnimation136") is { } ambient)
                ambient.AdvanceTick();
            if (atlasStart103 != 0)
                RecordAtlas103(atlasStart103);
            if (_eventReplay is not null)
            {
                _eventFrames.Add(new(snapshot, _session.Events!.Snapshot));
                var dialog = _session.Events.Snapshot.Dialogue;
                if (dialog is not null && (dialog.Revision != _shownRevision || dialog.ExecutionId != _shownExecution))
                {
                    CaptureEvent($"dialogue-{dialog.ExecutionId}-page-{dialog.Page}");
                    _shownRevision = dialog.Revision;
                    _shownExecution = dialog.ExecutionId;
                }
                if (snapshot.Tick == _eventReplay.TotalTicks)
                {
                    _finishing = true;
                    FinishEventReplay();
                }
            }
            if (_replay is not null && (snapshot.Map != _lastMap || snapshot.Tick == 4 || snapshot.Tick == 24 || snapshot.Tick == 160 || snapshot.Tick % 400 == 0 || snapshot.Tick == _replay.TotalTicks))
                Capture("tick-" + snapshot.Tick);
            if (_interiorReplay is not null)
            {
                UpdateVisual(0);
                _interiorFrames.Add(new
                {
                    world = snapshot,
                    warp = _session.WarpSnapshot,
                    events = _session.Events!.Snapshot,
                    actors = _session.Actors,
                    camera = new[] { _camera.GetScreenCenterPosition().X, _camera.GetScreenCenterPosition().Y },
                    avatar = new[] { _avatar.Position.X, _avatar.Position.Y }
                });
                if (snapshot.Map != _lastMap || snapshot.Tick % 200 == 0 || snapshot.Tick == _interiorReplay.TotalTicks)
                    Capture("interior-tick-" + snapshot.Tick);
                if (snapshot.Tick >= _interiorReplay.TotalTicks)
                {
                    _finishing = true;
                    FinishInteriorReplay();
                }
            }
            if (_movementReplay is not null)
            {
                _movementFrames.Add(new(snapshot, _session.Events!.Snapshot, _session.Actors, _session.Events.MovementPoses, _session.Events.ProgramCounter));
                if (snapshot.Tick is 16 or 24 or 40 or 45 or 46 or 68 or 83 or 99 or 139 or 169 or 188 or 219 or 280)
                    Capture("movement-tick-" + snapshot.Tick);
                if (snapshot.Tick >= _movementReplay.TotalTicks)
                {
                    _finishing = true;
                    FinishMovementReplay();
                }
            }
            _lastMap = snapshot.Map;
            if (_replay is not null && snapshot.Tick >= _replay.TotalTicks)
            {
                _finishing = true;
                FinishReplay();
            }
        }
        catch (Exception ex) { Fail(ex); }
    }
    public override void _Process(double delta)
    {
        if (!_ready)
            return;
        long visualStart103 = PerformanceEnabled103 ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
#if DEBUG
        long reviewStarted102 = ReviewEnabled102 ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
#endif
        float fraction = (float)Engine.GetPhysicsInterpolationFraction();
        UpdateVisual(fraction);
        UpdateDeveloperCollision();
        UpdateDeveloperDiagnostics(delta);
        DriveDeveloperFieldProof();
        if (visualStart103 != 0)
            RecordFrame103(delta, visualStart103);
#if DEBUG
        if (reviewStarted102 != 0 && _reviewCpu102.Count < 18000)
        {
            _reviewCpu102.Add(System.Diagnostics.Stopwatch.GetElapsedTime(reviewStarted102).TotalMilliseconds);
            _reviewDelta102.Add(delta);
        }
#endif
        if (_replay is not null)
            _renderFrames.Add(new
            {
                tick = _session.Snapshot.Tick,
                map = _session.Snapshot.Map,
                avatar = new[] { _avatar.Position.X, _avatar.Position.Y },
                camera = new[] { _camera.GetScreenCenterPosition().X, _camera.GetScreenCenterPosition().Y },
                frame = (int)(_avatar.RegionRect.Position.X / 16)
            });
        if (_movementReplay is not null)
            _movementVisualFrames.Add(new
            {
                tick = _session.Snapshot.Tick,
                fraction,
                avatar = new[] { _avatar.Position.X, _avatar.Position.Y },
                camera = new[] { _camera.GetScreenCenterPosition().X, _camera.GetScreenCenterPosition().Y },
                actors = _npcs.Where(p => p.Value.Visible).Select(p => new { id = p.Key, position = new[] { p.Value.Position.X, p.Value.Position.Y }, diagnostic_marker = p.Value.Texture is null }).ToArray()
            });
    }
    private Vector2 Pixel(MapFramePoint p)
    {
        var place = _placements[p.Map];
        return new(place.X + p.X * 16 + 8, place.Y + p.Y * 16 + 16);
    }
    private void UpdateVisual(float fraction)
    {
        var s = _session.Snapshot;
        _renderActors102.Clear();
        foreach (var actor in _session.Actors)
            _renderActors102.Add(actor.Map + ":" + actor.LocalId, actor);
        _renderOccupants102.Clear();
        foreach (var occupant in _session.Occupants)
        {
            _renderOccupants102.Add(occupant.Map + ":" + occupant.LocalId);
            _renderOccupants102.Add(occupant.LocalId);
        }
        if (_visibleMap != s.Map)
        {
            _departingActorSprites008.Clear();
            // Walking across a connected edge does not replace the whole camera view.
            // Keep the outgoing poses as presentation only while that map scrolls away.
            if (_normalCampaign && s.Phase == "Transition" && s.From.Map == _visibleMap && s.To.Map == s.Map)
                foreach (var npc in _npcs)
                    if (npc.Value.Visible && npc.Key.StartsWith(s.From.Map + ":", StringComparison.Ordinal))
                        _departingActorSprites008.Add(npc.Key);
            var component = _forgeComponents?.GetValueOrDefault(s.Map) ?? ConnectedMapLayout.Place(_session.Catalogue, s.Map);
            foreach (var pair in _nodes)
            {
                pair.Value.Visible = component.ContainsKey(pair.Key);
                if (pair.Value.GetNodeOrNull<AmbientMapAnimation136>("AmbientAnimation136") is { } animation)
                {
                    animation.SetPhysicsProcess(false);
                    if (pair.Key == s.Map)
                        animation.ResetAnimation();
                }
            }
            int left = component.Min(p => _placements[p.Key].X), top = component.Min(p => _placements[p.Key].Y);
            int width = component.Max(p => _placements[p.Key].X + _session.Catalogue.Find(p.Key)!.Width * 16) - left;
            int height = component.Max(p => _placements[p.Key].Y + _session.Catalogue.Find(p.Key)!.Height * 16) - top;
            // Los interiores menores que la pantalla se centran sobre fondo negro, sin estirar sus tiles.
            _camera.LimitLeft = left - Math.Max(0, (240 - width) / 2);
            _camera.LimitRight = left + width + Math.Max(0, (240 - width) / 2);
            _camera.LimitTop = top - Math.Max(0, (160 - height) / 2);
            _camera.LimitBottom = top + height + Math.Max(0, (160 - height) / 2);
            if (_maps.TryGetValue(s.Map, out var imported) && IsOutdoor(imported))
            {
                _camera.LimitLeft = left - 120;
                _camera.LimitRight = left + width + 120;
                _camera.LimitTop = top - 80;
                _camera.LimitBottom = top + height + 80;
            }
            _visibleMap = s.Map;
        }
        _warpShade.Color = new Color(0, 0, 0, _session.WarpSnapshot.InputLocked ? .7f : 0);
        bool surfJump = s.Phase is "SurfMount" or "SurfDismount";
        int stepElapsed = s.DurationTicks - s.RemainingTicks;
        float progress = s.Phase is "Walking" or "Transition" or "LedgeJump"
            ? Math.Clamp((stepElapsed + fraction) / s.DurationTicks, 0, 1) : 1;
        _avatar.Position = surfJump
            ? Pixel(s.From).MoveToward(Pixel(s.To), SourceMovementRules.SpecialJumpPixels(stepElapsed))
            : Pixel(s.From).Lerp(Pixel(s.To), progress).Round();
        var playerMotion = _session.Events?.MovementPoses.FirstOrDefault(p => p.ObjectId == "PLAYER");
        if (playerMotion is not null)
            _avatar.Position = MotionPixel(playerMotion, fraction);
        int stand = s.Facing == Facing.Down ? 0 : s.Facing == Facing.Up ? 1 : 2;
        int frame = stand;
        if (s.Phase is "Walking" or "Transition")
        {
            int elapsed = s.DurationTicks - s.RemainingTicks;
            int foot = s.Facing == Facing.Down ? 3 : s.Facing == Facing.Up ? 5 : 7;
            frame = elapsed < 8 ? foot + (s.CompletedSteps % 2) : stand;
        }
        if (playerMotion is not null && playerMotion.Command.StartsWith("walk", StringComparison.Ordinal))
            frame = (playerMotion.Facing == Facing.Down ? 3 : playerMotion.Facing == Facing.Up ? 5 : 7) + (playerMotion.ElapsedTicks < playerMotion.DurationTicks / 2 ? 0 : 1);
        _camera.Position = _avatar.Position;
        _camera.ForceUpdateScroll();
        if (s.Phase == "LedgeJump" || surfJump && stepElapsed > 0)
        {
            _avatar.Position += new Vector2(0, SourceMovementRules.FarJumpOffsetY(
                Math.Max(1, s.DurationTicks - s.RemainingTicks)));
        }
        _avatar.RegionRect = new Rect2(frame * 16, 0, 16, 32);
        _avatar.FlipH = s.Facing == Facing.Right;
        foreach (var pair in _npcs)
        {
            if (_departingActorSprites008.Contains(pair.Key))
                continue;
            bool activeMap = pair.Key.StartsWith(s.Map + ":", StringComparison.Ordinal) ||
                _session.Events?.RetainedConnectedActors002.Contains(pair.Key) == true;
            pair.Value.Visible = activeMap && _renderOccupants102.Contains(pair.Key);
            if (!activeMap)
                continue;
            _renderActors102.TryGetValue(pair.Key, out var actor);
            if (actor is not null)
            {
                var motion = ActorMovementPose008(actor.LocalId);
                pair.Value.Visible = pair.Value.Visible && !actor.IsInvisible;
                pair.Value.Position = motion is null ? Pixel(new(actor.Map, actor.X, actor.Y)) : MotionPixel(motion, fraction);
            }
            if (actor is not null && pair.Value.Texture is not null && !_forgeStillActors.Contains(pair.Value))
            {
                int standing = actor.Facing == Facing.Up ? 1 : actor.Facing is Facing.Left or Facing.Right ? 2 : 0;
                pair.Value.RegionRect = new Rect2(standing * 16, 0, 16, 32);
                pair.Value.FlipH = actor.Facing == Facing.Right;
            }
        }
        if (!_normalCampaign)
        {
            _status.Text = $"{_maps[s.Map].Name}\nCelda ({s.X}, {s.Y}) · {s.Facing}\nElevación {s.Elevation} · {s.Phase}";
            _details.Text = $"Tick {s.Tick} · paso {s.StepId}\nPasos completos {s.CompletedSteps}\nTransiciones {s.Transitions}\nResultado: {s.LastOutcome}\n\nPosición: Emerald.World\nCámara: presentación\nTriggers detectados: {_session.Signals.Count(e => e.Kind == "CoordTriggerRecognized")}";
        }
        PresentBattle003();
        if (_session.Events is { } events)
        {
            var e = events.Snapshot;
            if (!_normalCampaign)
                _details.Text += $"\n\nEvento: {e.Phase}\nControl: {(e.InputLocked ? "bloqueado" : "libre")}\n{e.LastResult}";
            var d = e.Dialogue;
            _dialoguePanel.Visible = d is not null;
            if (d is not null)
            {
                _dialogueSpeaker.Text = d.Speaker == "LOCALID_3" ? "Niño de Villa Raíz" : d.Speaker == "Sign" ? "Cartel" : d.Speaker;
                _dialogueText.Text = d.VisibleText ?? d.Text;
                _dialogueHint.Text = $"Z / Enter: continuar     {d.Page} / {d.PageCount}";
            }
        }
        UpdateCampaignPresentation();
        UpdateFollowerPresentation(s, progress);
        ObserveWorldFixes001();
    }
    private void Inspect(InputEvent input)
    {
        if (input is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mouse)
            return;
        var pixel = _camera.GetScreenCenterPosition() - new Vector2(120, 80) + mouse.Position / 3;
        foreach (var pair in _placements)
        {
            var map = _session.Catalogue.Find(pair.Key)!;
            int x = (int)Math.Floor((pixel.X - pair.Value.X) / 16), y = (int)Math.Floor((pixel.Y - pair.Value.Y) / 16);
            if (map.Cell(x, y) is { } c)
            {
                _inspect.Text = $"{map.Name} ({x},{y}) · raw 0x{c.Raw:X4} · metatile {c.MetatileId} · colisión {c.Collision} · elevación {c.Elevation} · behavior {c.Behavior} · atributos 0x{c.RawAttributes:X4}";
                break;
            }
        }
    }
    private async void Capture(string label)
    {
        if (_evidence is null)
            return;
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        System.IO.Directory.CreateDirectory(_evidence);
        using var view = _viewport.GetTexture().GetImage();
        view.SavePng(System.IO.Path.Combine(_evidence, label + "-view.png"));
        if (_trainerProofMode is not null || _gameSaveProof is not null)
        {
            using var window = GetViewport().GetTexture().GetImage();
            window.SavePng(System.IO.Path.Combine(_evidence, label + "-window.png"));
        }
        _visualChecks.Add(new
        {
            tick = _session.Snapshot.Tick,
            map = _session.Snapshot.Map,
            avatar = new[] { _avatar.Position.X, _avatar.Position.Y },
            camera = new[] { _camera.GetScreenCenterPosition().X, _camera.GetScreenCenterPosition().Y },
            frame = (int)(_avatar.RegionRect.Position.X / 16),
            visible = _avatar.Visible
        });
    }
    private async void FinishReplay()
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (_evidence is null)
            throw new InvalidOperationException("Evidence directory required.");
        System.IO.Directory.CreateDirectory(_evidence);
        var options = new JsonSerializerOptions { WriteIndented = true };
        File.WriteAllText(System.IO.Path.Combine(_evidence, "replay.json"), JsonSerializer.Serialize(new
        {
            method = "Godot Input.ParseInputEvent keyboard events → product _Input → Application.Tick → historical WorldState",
            frames = _frames,
            signals = _session.Signals,
            checkpoints = _session.Checkpoints,
            final = _session.Snapshot,
            input_events = _inputEvents,
            visual_checks = _visualChecks,
            render_frames = _renderFrames
        }, options));
        GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_evidence, "final-window.png"));
        GD.Print($"TRAVERSAL_REPLAY_COMPLETE ticks={_frames.Count} steps={_session.Snapshot.CompletedSteps} transitions={_session.Snapshot.Transitions} input_events={_inputEvents.Count}");
        GetTree().Quit();
    }
    private Vector2 MotionPixel(TimedMovementPose motion, float fraction)
    {
        float progress = Math.Clamp((motion.ElapsedTicks + fraction) / motion.DurationTicks, 0, 1);
        return Pixel(motion.From).Lerp(Pixel(motion.To), progress).Round() + new Vector2(0, motion.OffsetY);
    }
    private TimedMovementPose? ActorMovementPose008(string localId) =>
        _session.Events?.MovementPoses.FirstOrDefault(p => p.ObjectId == localId) ??
        (_session.Events?.IsActive != true ? _session.AmbientActorPose008(localId) : null);
    private async void FinishMovementReplay()
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        if (_evidence is null)
            throw new InvalidOperationException("Evidence directory required.");
        System.IO.Directory.CreateDirectory(_evidence);
        File.WriteAllText(System.IO.Path.Combine(_evidence, "movement-replay.json"), JsonSerializer.Serialize(new
        {
            frames = _movementFrames,
            visual_frames = _movementVisualFrames,
            signals = _session.Events!.Signals,
            movement_signals = _session.Events.MovementSignals,
            input_events = _inputEvents,
            final = _movementFrames[^1],
            method = "Godot keyboard input → product _Input → existing Application clock → existing source executor/scheduler/World"
        }, new JsonSerializerOptions { WriteIndented = true }));
        GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_evidence, "movement-final.png"));
        GD.Print($"MOVEMENT_REPLAY_COMPLETE ticks={_movementFrames.Count} locks={_session.Events.Snapshot.LockCount} releases={_session.Events.Snapshot.ReleaseCount}");
        GetTree().Quit();
    }
    private static Func<WorldMap, WarpResourceStatus> CaptureWarpResourceValidator(
        IReadOnlyDictionary<string, ImportedMap> maps)
    {
        var paths = maps.ToDictionary(entry => entry.Key, entry =>
            (Scene: $"res://Imported/{entry.Value.Name}/{entry.Value.Name}.tscn",
             Atlas: MapResourceBuilder.AtlasTexturePath(entry.Value)));
        return map =>
        {
            if (!paths.TryGetValue(map.Id, out var resource))
                return new(false, "PresentationMapMissing");
            if (!ResourceLoader.Exists(resource.Scene) || !ResourceLoader.Exists(resource.Atlas))
                return new(false, "PresentationResourceMissing");
            return WarpResourceStatus.Available;
        };
    }
    private async void FinishInteriorReplay()
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        if (_evidence is null)
            throw new InvalidOperationException("Evidence directory required.");
        System.IO.Directory.CreateDirectory(_evidence);
        File.WriteAllText(System.IO.Path.Combine(_evidence, "interior-replay.json"), JsonSerializer.Serialize(new
        {
            frames = _interiorFrames,
            signals = _session.Signals,
            event_signals = _session.Events!.Signals,
            input_events = _inputEvents,
            final = _session.Snapshot,
            warp = _session.WarpSnapshot,
            method = "Godot Input.ParseInputEvent → product _Input → Application.Tick → World; source-authentic door/arrow rules"
        }, new JsonSerializerOptions { WriteIndented = true }));
        GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_evidence, "interior-final.png"));
        GD.Print($"INTERIOR_REPLAY_COMPLETE ticks={_interiorFrames.Count} steps={_session.Snapshot.CompletedSteps} transitions={_session.Snapshot.Transitions}");
        GetTree().Quit();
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
    private async void CaptureEvent(string label)
    {
        if (_evidence is null)
            return;
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        System.IO.Directory.CreateDirectory(_evidence);
        GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_evidence, label + ".png"));
    }
    private async void FinishEventReplay()
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        if (_evidence is null)
            throw new InvalidOperationException("Evidence directory required.");
        System.IO.Directory.CreateDirectory(_evidence);
        File.WriteAllText(System.IO.Path.Combine(_evidence, "event-replay.json"), JsonSerializer.Serialize(new
        {
            frames = _eventFrames,
            signals = _session.Events!.Signals,
            input_events = _inputEvents,
            final = _eventFrames[^1],
            method = "Godot input events → unchanged product controls → Application → historical executor"
        }, new JsonSerializerOptions { WriteIndented = true }));
        GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_evidence, "event-final.png"));
        GD.Print($"EVENT_REPLAY_COMPLETE ticks={_eventFrames.Count} locks={_session.Events.Snapshot.LockCount} releases={_session.Events.Snapshot.ReleaseCount}");
        GetTree().Quit();
    }
}
