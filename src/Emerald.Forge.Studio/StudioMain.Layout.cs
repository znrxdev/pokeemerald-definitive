using Emerald.Content;
using Godot;

namespace Emerald.Forge.Studio;

public sealed partial class StudioMain : Control
{
    private Label _projectLabel = null!;
    private Label _projectKind = null!;
    private Label _mapTitle = null!;
    private Label _mapDetails = null!;
    private Label _pointerLabel = null!;
    private Label _status = null!;
    private Label _dirtyLabel = null!;
    private Label _zoomLabel = null!;
    private Label _paletteTitle = null!;
    private Label _paletteNote = null!;
    private PanelContainer _diagnosticsPanel = null!;
    private RichTextLabel _diagnostics = null!;
    private RichTextLabel _inspector = null!;
    private RichTextLabel _links = null!;
    private LineEdit _mapFilter = null!;
    private ItemList _mapList = null!;
    private Button _newMap = null!;
    private Button _save = null!;
    private Button _undoCommand = null!;
    private Button _redoCommand = null!;
    private Button _validate = null!;
    private Button _buildPackage = null!;
    private Button _play = null!;
    private Button _brush = null!;
    private Button _rectangle = null!;
    private Button _inspect = null!;
    private Button _zoomIn = null!;
    private Button _zoomOut = null!;
    private Button _fit = null!;
    private Button _grid = null!;
    private Button _collision = null!;
    private Button _elevations = null!;
    private Button _markers = null!;
    private Button _trainerSightOverlay = null!;
    private Button _actorMovementOverlay = null!;
    private Button _tiles = null!;
    private Button _terrain = null!;
    private Button _height = null!;
    private Button _erase = null!;
    private Button _initializeProject = null!;
    private LineEdit _tileFilter = null!;
    private HBoxContainer _paletteNavigation = null!;
    private Button _palettePrevious = null!;
    private Button _paletteNext = null!;
    private Label _paletteRange = null!;
    private VBoxContainer _layers = null!;
    private PanelContainer _layerPanel = null!;
    private PanelContainer _materialPanel = null!;
    private HBoxContainer _brushTargets = null!;
    private GridContainer _palette = null!;
    private ScrollContainer _paletteScroll = null!;
    private OptionButton _terrainPicker = null!;
    private SpinBox _heightPicker = null!;
    private Label _welcome = null!;
    private MapCanvas _canvas = null!;
    private FileDialog _projectChooser = null!;
    private FileDialog _legacyChooser = null!;
    private FileDialog _packageChooser = null!;
    private FileDialog _gameChooser = null!;
    private FileDialog _initializeChooser = null!;
    private ConfirmationDialog _discardDialog = null!;
    private ConfirmationDialog _createMapDialog = null!;
    private LineEdit _createId = null!;
    private LineEdit _createName = null!;
    private SpinBox _createWidth = null!;
    private SpinBox _createHeight = null!;
    private OptionButton _createTileset = null!;
    private Label _createError = null!;

    private void BuildInterface()
    {
        Theme = StudioTheme.Create();
        TextureFilter = TextureFilterEnum.Nearest;
        var background = new ColorRect { Color = StudioTheme.Page, MouseFilter = MouseFilterEnum.Ignore };
        AddChild(background);
        background.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var desktop = Column(8);
        AddChild(desktop);
        desktop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        desktop.OffsetLeft = 10;
        desktop.OffsetRight = -10;
        desktop.OffsetTop = 10;
        desktop.OffsetBottom = -10;
        BuildToolbar(desktop);

        var workbench = Row(8);
        workbench.SizeFlagsVertical = SizeFlags.ExpandFill;
        desktop.AddChild(workbench);
        BuildMapBrowser(workbench);
        BuildCanvas(workbench);
        BuildInspector(workbench);
        BuildFooter(desktop);
        BuildDialogs();
    }

    private void BuildToolbar(VBoxContainer desktop)
    {
        var bar = Row(7);
        desktop.AddChild(Panel(bar, StudioTheme.Bar, 12, 8));
        var title = TextLabel("Emerald Forge Studio", 20, StudioTheme.Accent);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        bar.AddChild(title);
        Command(bar, "Open project…", RequestOpenProject, "Open a native Forge project (Ctrl+O)");
        Command(bar, "Open legacy…", RequestOpenLegacy, "Browse integrated maps from a game checkout in read-only mode");
        bar.AddChild(new VSeparator());
        _save = Command(bar, "Save", Save, "Save native project (Ctrl+S)");
        _undoCommand = Command(bar, "Undo", Undo, "Undo the last edit (Ctrl+Z)");
        _redoCommand = Command(bar, "Redo", Redo, "Redo an edit (Ctrl+Shift+Z or Ctrl+Y)");
        _validate = Command(bar, "Validate", Validate, "Check the project with the shared Forge validator");
        _buildPackage = Command(bar, "Build package…", RequestPackage, "Write a package to a folder without launching the game.");
        _play = Command(bar, "Build & Play", RequestPlaytest, "Build and launch this map with a separate playtest save.");
        _play.AddThemeColorOverride("font_color", StudioTheme.Accent);
    }

    private void BuildMapBrowser(HBoxContainer workbench)
    {
        var content = Column(9);
        var panel = Panel(content, StudioTheme.Panel, 11, 12);
        panel.CustomMinimumSize = new Vector2(214, 0);
        workbench.AddChild(panel);
        _projectLabel = TextLabel("Project", 17);
        content.AddChild(_projectLabel);
        _projectKind = TextLabel("No project open", 12, StudioTheme.Muted);
        content.AddChild(_projectKind);
        content.AddChild(new HSeparator());
        content.AddChild(TextLabel("Maps", 14));
        _mapFilter = new LineEdit { PlaceholderText = Tr("Filter by name or ID"), ClearButtonEnabled = true };
        _mapFilter.TextChanged += _ => RefreshMapList();
        content.AddChild(_mapFilter);
        _mapList = new ItemList { SizeFlagsVertical = SizeFlags.ExpandFill };
        _mapList.ItemSelected += index => OpenMap(_mapList.GetItemMetadata((int)index).AsString());
        content.AddChild(_mapList);
        _newMap = Command(content, "New map…", ShowCreateMap, "Create a native map in this project (Ctrl+N)");
        _linkSection = Column(7);
        content.AddChild(_linkSection);
        _linkSection.AddChild(new HSeparator());
        _linkSection.AddChild(TextLabel("Connections", 14));
        _links = PlainText(12, 104, StudioTheme.Muted);
        _linkSection.AddChild(_links);
        var commands = Row(5);
        _linkSection.AddChild(commands);
        _editLinks = Command(commands, "Links…", ShowLinks, "Pair map edges or place and link two door cells.");
        Command(commands, "Variants", EditCellVariants, "Edit flag-driven terrain and layer variants.");
        _editCycling = Command(commands, "Cycling…", EditCycling, "Set the map's bicycle permission.");
        BuildMusicCommands(commands);
        _lightingButton = Command(commands, "Light…", EditLighting, "Set ambient darkness, Flash and growth per sight trainer.");
    }

    private void BuildCanvas(HBoxContainer workbench)
    {
        var center = Column(0);
        center.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        workbench.AddChild(center);
        BuildWorkspaces(center);

        var heading = Row(10);
        var mapHeading = Column(2);
        mapHeading.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _mapTitle = TextLabel("Map canvas", 17);
        _mapDetails = TextLabel("", 12, StudioTheme.Muted);
        mapHeading.AddChild(_mapTitle);
        mapHeading.AddChild(_mapDetails);
        heading.AddChild(mapHeading);
        _zoomOut = Command(heading, "−", () => _canvas.StepZoom(-1), "Zoom out");
        _zoomLabel = TextLabel("100%", 12, StudioTheme.Muted);
        _zoomLabel.CustomMinimumSize = new Vector2(44, 0);
        _zoomLabel.HorizontalAlignment = HorizontalAlignment.Center;
        heading.AddChild(_zoomLabel);
        _zoomIn = Command(heading, "+", () => _canvas.StepZoom(1), "Zoom in");
        _fit = Command(heading, "Fit", () => _canvas.Fit(), "Fit map to canvas");
        center.AddChild(Panel(heading, StudioTheme.Panel, 12, 8));

        var tools = new HFlowContainer();
        tools.AddThemeConstantOverride("h_separation", 5);
        tools.AddThemeConstantOverride("v_separation", 4);
        var modes = new ButtonGroup();
        _brush = Toggle(tools, "Brush", pressed: true, "Paint along a stroke", modes);
        _rectangle = Toggle(tools, "Rectangle", pressed: false, "Paint a filled rectangle", modes);
        _inspect = Toggle(tools, "Inspect", pressed: false, "Select a cell to inspect its contents", modes);
        _brush.Pressed += () => SelectTool(CanvasTool.Brush);
        _rectangle.Pressed += () => SelectTool(CanvasTool.Rectangle);
        _inspect.Pressed += () =>
        {
            _moveInstance = null;
            _selectExtraction = false;
            SelectTool(CanvasTool.Inspect);
            UpdateCommands();
        };
        _paintSeparator = new VSeparator();
        tools.AddChild(_paintSeparator);
        _grid = Overlay(tools, "Grid", pressed: false, "Show tile boundaries");
        _collision = Overlay(tools, "Collision", pressed: false, "Show terrain and collision overlays");
        _elevations = Overlay(tools, "Elevation", pressed: false, "Color each cell by elevation");
        _markers = Overlay(tools, "Objects", pressed: true, "Show spawn, actor and warp markers");
        _trainerSightOverlay = Overlay(tools, "Trainer sight", pressed: false, "Show each trainer's facing and sight range");
        _actorMovementOverlay = Overlay(tools, "Movement", pressed: false,
            "Show wandering bounds and patrol directions. Red outlines mark patrols that extend outside the map.");
        _toolsPanel = Panel(tools, StudioTheme.Bar, 9, 6);
        center.AddChild(_toolsPanel);

        var clip = new Control { ClipContents = true, SizeFlagsVertical = SizeFlags.ExpandFill };
        center.AddChild(clip);
        _canvas = new MapCanvas();
        clip.AddChild(_canvas);
        _canvas.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _canvas.PointHovered += UpdatePointer;
        _canvas.PointSelected += InspectPoint;
        _canvas.StrokeFinished += ApplyStroke;
        _canvas.ZoomChanged += () => _zoomLabel.Text = $"{_canvas.Zoom * 100:0}%";
        _welcome = TextLabel("Open a Forge project or browse legacy maps.", 16, StudioTheme.Muted);
        _welcome.HorizontalAlignment = HorizontalAlignment.Center;
        _welcome.VerticalAlignment = VerticalAlignment.Center;
        _welcome.MouseFilter = MouseFilterEnum.Ignore;
        clip.AddChild(_welcome);
        _welcome.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var viewStatus = Row(8);
        _pointerLabel = TextLabel("", 12, StudioTheme.Accent);
        _pointerLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        viewStatus.AddChild(_pointerLabel);
        var viewHint = TextLabel("Wheel to zoom  ·  Middle drag to pan", 12, StudioTheme.Muted);
        viewHint.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
        viewStatus.AddChild(viewHint);
        center.AddChild(Panel(viewStatus, StudioTheme.Bar, 11, 5));
    }

    private void BuildInspector(HBoxContainer workbench)
    {
        var side = Column(8);
        side.CustomMinimumSize = new Vector2(270, 0);
        workbench.AddChild(side);

        var content = Column(9);
        side.AddChild(Panel(content, StudioTheme.Panel, 11, 10));
        _inspectorHeading = TextLabel("Cell inspector", 15);
        content.AddChild(_inspectorHeading);
        _inspector = PlainText(13, 106, StudioTheme.Muted);
        content.AddChild(_inspector);
        _cellCommands = Column(5);
        content.AddChild(_cellCommands);
        BuildCellCommands(_cellCommands);
        BuildWorkspaceCommands(content, side);

        _layers = Column(5);
        var layerSection = Column(7);
        layerSection.AddChild(TextLabel("Layers", 15));
        var layerScroll = new ScrollContainer { CustomMinimumSize = new Vector2(0, 105), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        _layers.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        layerScroll.AddChild(_layers);
        layerSection.AddChild(layerScroll);
        _layerPanel = Panel(layerSection, StudioTheme.Panel, 11, 10);
        side.AddChild(_layerPanel);

        var paletteSection = Column(7);
        _brushTargets = Row(5);
        var targets = new ButtonGroup();
        _tiles = Toggle(_brushTargets, "Tiles", pressed: true, "Paint the active visual layer", targets);
        _terrain = Toggle(_brushTargets, "Terrain", pressed: false, "Paint terrain and collision data", targets);
        _height = Toggle(_brushTargets, "Elevation", pressed: false, "Paint elevation data", targets);
        _tiles.Pressed += () => SetTarget(PaintTarget.Tiles);
        _terrain.Pressed += () => SetTarget(PaintTarget.Terrain);
        _height.Pressed += () => SetTarget(PaintTarget.Elevation);
        paletteSection.AddChild(_brushTargets);
        var paletteHeading = Row(5);
        _paletteTitle = TextLabel("Tileset", 15);
        _paletteTitle.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        paletteHeading.AddChild(_paletteTitle);
        _erase = Command(paletteHeading, "Erase", () => SelectTile(null), "Erase tiles from the active layer");
        _erase.ToggleMode = true;
        paletteSection.AddChild(paletteHeading);
        _paletteNote = TextLabel("", 12, StudioTheme.Muted);
        paletteSection.AddChild(_paletteNote);
        BuildResourcePalette(paletteSection);

        _initializeProject = Command(paletteSection, "New project using this tileset…", RequestInitializeProject,
            "Copy this atlas into a new local Forge project.");
        _tileFilter = new LineEdit { PlaceholderText = Tr("Filter tiles by ID"), ClearButtonEnabled = true };
        _tileFilter.TextChanged += _ => ShowPalettePage(0);
        paletteSection.AddChild(_tileFilter);

        _terrainPicker = new OptionButton();
        foreach (NativeTerrain terrain in Enum.GetValues<NativeTerrain>())
            _terrainPicker.AddItem(TerrainName(terrain), (int)terrain);
        _terrainPicker.SetItemTooltip(_terrainPicker.GetItemIndex((int)NativeTerrain.BridgeDeck), Tr("A walkable bridge deck requires elevation 3."));
        _terrainPicker.ItemSelected += _ => UpdatePaletteControls(ActiveMap is not null);
        paletteSection.AddChild(_terrainPicker);
        _heightPicker = new SpinBox { MinValue = 0, MaxValue = 15, Value = 3, Step = 1 };
        paletteSection.AddChild(_heightPicker);

        _paletteScroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        _palette = new GridContainer { Columns = 4, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _palette.AddThemeConstantOverride("h_separation", 5);
        _palette.AddThemeConstantOverride("v_separation", 5);
        _paletteScroll.AddChild(_palette);
        paletteSection.AddChild(_paletteScroll);

        _paletteNavigation = Row(5);
        _palettePrevious = Command(_paletteNavigation, "‹", () => ShowPalettePage(_palettePage - 1), "Previous tiles");
        _paletteRange = TextLabel("", 12, StudioTheme.Muted);
        _paletteRange.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _paletteRange.HorizontalAlignment = HorizontalAlignment.Center;
        _paletteNavigation.AddChild(_paletteRange);
        _paletteNext = Command(_paletteNavigation, "›", () => ShowPalettePage(_palettePage + 1), "More tiles");
        paletteSection.AddChild(_paletteNavigation);
        _materialPanel = Panel(paletteSection, StudioTheme.Panel, 11, 10);
        _materialPanel.SizeFlagsVertical = SizeFlags.ExpandFill;
        side.AddChild(_materialPanel);
    }

    private void BuildFooter(VBoxContainer desktop)
    {
        var section = Column(4);
        var heading = Row(5);
        _validationTitle = TextLabel("Validation", 13);
        _validationTitle.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        heading.AddChild(_validationTitle);
        _locateIssue = Command(heading, "Locate issue", LocateIssue, "Open the next affected map and workspace.");
        Command(heading, "Hide", () => _diagnosticsPanel.Hide(), "Hide validation results");
        section.AddChild(heading);
        _diagnostics = PlainText(13, 48);
        section.AddChild(_diagnostics);
        _diagnosticsPanel = Panel(section, StudioTheme.Panel, 11, 8);
        desktop.AddChild(_diagnosticsPanel);
        _diagnosticsPanel.Hide();

        var status = Row(8);
        _status = TextLabel("Ready", 12, StudioTheme.Muted);
        _status.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _dirtyLabel = TextLabel("", 12, StudioTheme.Accent);
        _dirtyLabel.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
        status.AddChild(_status);
        status.AddChild(_dirtyLabel);
        desktop.AddChild(Panel(status, StudioTheme.Bar, 11, 5));
    }

    private void BuildDialogs()
    {
        _projectChooser = new FileDialog
        {
            Title = Tr("Open Forge Project"), FileMode = FileDialog.FileModeEnum.OpenFile,
            Access = FileDialog.AccessEnum.Filesystem, UseNativeDialog = false, Filters = ["*.json; Forge project"]
        };
        _projectChooser.FileSelected += OpenProjectFromPath;
        AddChild(_projectChooser);
        _legacyChooser = new FileDialog
        {
            Title = Tr("Select a game checkout or legacy Godot project"), FileMode = FileDialog.FileModeEnum.OpenDir,
            Access = FileDialog.AccessEnum.Filesystem, UseNativeDialog = false
        };
        _legacyChooser.DirSelected += OpenLegacyFromPath;
        AddChild(_legacyChooser);

        _initializeChooser = new FileDialog
        {
            Title = Tr("Choose an empty folder for the new Forge project"), FileMode = FileDialog.FileModeEnum.OpenDir,
            Access = FileDialog.AccessEnum.Filesystem, UseNativeDialog = false
        };
        _initializeChooser.DirSelected += InitializeProject;
        AddChild(_initializeChooser);

        _packageChooser = new FileDialog
        {
            Title = Tr("Choose a Forge package output folder"), FileMode = FileDialog.FileModeEnum.OpenDir,
            Access = FileDialog.AccessEnum.Filesystem, UseNativeDialog = false
        };
        _packageChooser.DirSelected += BuildPackage;
        AddChild(_packageChooser);

        _gameChooser = new FileDialog
        {
            Title = Tr("Choose the game to launch for this playtest"),
            FileMode = FileDialog.FileModeEnum.OpenFile,
            Access = FileDialog.AccessEnum.Filesystem,
            UseNativeDialog = false,
            Filters = ["*.exe; Windows game"]
        };
        _gameChooser.FileSelected += PlaySavedMap;
        AddChild(_gameChooser);

        _discardDialog = new ConfirmationDialog
        {
            Title = Tr("Unsaved changes"), DialogText = Tr("Discard changes to the current project?"),
            OkButtonText = Tr("Discard changes"), CancelButtonText = Tr("Keep editing")
        };
        _discardDialog.Confirmed += () =>
        {
            Action? transition = _afterDiscard;
            _afterDiscard = null;
            transition?.Invoke();
        };
        _discardDialog.Canceled += () => _afterDiscard = null;
        AddChild(_discardDialog);

        _createMapDialog = new ConfirmationDialog
        {
            Title = Tr("Create native map"), OkButtonText = Tr("Create map"), DialogHideOnOk = false
        };
        var form = Column(8);
        _createId = new LineEdit { PlaceholderText = "MAP_NEW_PLACE", MaxLength = 64 };
        _createName = new LineEdit { PlaceholderText = Tr("New Place"), MaxLength = 90 };
        _createWidth = new SpinBox { MinValue = 3, MaxValue = NativeContentValidation.MaxMapExtent, Value = 16, Step = 1 };
        _createHeight = new SpinBox { MinValue = 3, MaxValue = NativeContentValidation.MaxMapExtent, Value = 12, Step = 1 };
        _createTileset = new OptionButton();
        AddField(form, "Map ID", _createId);
        AddField(form, "Name", _createName);
        AddField(form, "Width in tiles", _createWidth);
        AddField(form, "Height in tiles", _createHeight);
        AddField(form, "Tileset", _createTileset);
        _createError = TextLabel("", 12, StudioTheme.Error);
        form.AddChild(_createError);
        _createMapDialog.AddChild(form);
        _createMapDialog.Confirmed += CreateMap;
        AddChild(_createMapDialog);
        BuildActorDialog();
        BuildLinksDialog();
        BuildEventDialog();
        BuildCombatContentDialogs();
        BuildMusicDialog();
    }

    private void AddField(VBoxContainer form, string name, Control field)
    {
        var row = Row(8);
        var label = TextLabel(name, 13, StudioTheme.Muted);
        label.CustomMinimumSize = new Vector2(118, 0);
        field.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(label);
        row.AddChild(field);
        form.AddChild(row);
    }

    private Button Overlay(Container parent, string caption, bool pressed, string hint)
    {
        Button button = Toggle(parent, caption, pressed, hint);
        button.Toggled += _ => RenderCurrent();
        return button;
    }

    private Button Command(Container parent, string caption, Action action, string hint)
    {
        var button = new Button { Text = Tr(caption), TooltipText = Tr(hint) };
        button.Pressed += action;
        parent.AddChild(button);
        return button;
    }

    private Button Toggle(Container parent, string caption, bool pressed, string hint, ButtonGroup? group = null)
    {
        var button = new Button { Text = Tr(caption), TooltipText = Tr(hint), ToggleMode = true, ButtonGroup = group, ButtonPressed = pressed };
        parent.AddChild(button);
        return button;
    }

    private Label TextLabel(string caption, int fontSize, Color? color = null)
    {
        var label = new Label
        {
            Text = Tr(caption), VerticalAlignment = VerticalAlignment.Center,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
        };
        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.AddThemeColorOverride("font_color", color ?? StudioTheme.Text);
        return label;
    }

    private static RichTextLabel PlainText(int fontSize, int height, Color? color = null)
    {
        var label = new RichTextLabel { CustomMinimumSize = new Vector2(0, height), SelectionEnabled = true };
        label.AddThemeFontSizeOverride("normal_font_size", fontSize);
        label.AddThemeColorOverride("default_color", color ?? StudioTheme.Text);
        return label;
    }

    private static PanelContainer Panel(Control child, Color fill, int horizontal = 10, int vertical = 10)
    {
        var panel = new PanelContainer();
        panel.AddThemeStyleboxOverride("panel", StudioTheme.Surface(fill, StudioTheme.Line, 6, horizontal, vertical));
        panel.AddChild(child);
        return panel;
    }

    private static HBoxContainer Row(int separation)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", separation);
        return row;
    }

    private static VBoxContainer Column(int separation)
    {
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", separation);
        return column;
    }

    private static Control Spacer() => new() { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
}
