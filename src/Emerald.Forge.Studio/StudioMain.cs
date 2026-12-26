using System.Text.Json;
using Emerald.Content;
using Emerald.Forge.Core;
using Godot;

namespace Emerald.Forge.Studio;

public sealed partial class StudioMain : Control
{
    private enum PaintTarget { Tiles, Terrain, Elevation }

    private const int UndoLimit = 32;
    private readonly List<NativeProject> _undo = [];
    private readonly List<NativeProject> _redo = [];
    private readonly HashSet<string> _hiddenLayers = new(StringComparer.Ordinal);
    private ForgeProjectFile? _source;
    private NativeProject? _savedProject;
    private string? _legacyRoot;
    private IReadOnlyList<LegacyMapSummary> _legacyItems = [];
    private LegacyMapFile? _legacyMap;
    private string? _mapId;
    private string? _activeLayer;
    private string? _selectedTile;
    private NativePoint? _inspected;
    private PaintTarget _target;
    private Action? _afterDiscard;

    private NativeMap? ActiveMap => _source?.Project.Maps.FirstOrDefault(map => map.Id == _mapId);
    private NativeMap? _composedMap;
    private bool Dirty => _source is not null && !ReferenceEquals(_source.Project, _savedProject);

    public override void _Ready()
    {
        BuildInterface();
        GetTree().AutoAcceptQuit = false;
        GetWindow().CloseRequested += () => ConfirmDiscard(() => GetTree().Quit());
        GetWindow().FilesDropped += paths =>
        {
            if (!AuthoringDialogOpen() && paths.Length == 1 && Path.GetExtension(paths[0]).Equals(".json", StringComparison.OrdinalIgnoreCase))
                OpenProjectFromPath(paths[0]);
        };
        UpdateCommands();
        RefreshDocument();

        string[] args = OS.GetCmdlineUserArgs();
        string? proof = Argument(args, "--forge-studio-proof=");
        if (Argument(args, "--forge-studio-pokemon-proof=") is { } pokemonProof)
            Callable.From(() => StartPokemonProof(pokemonProof, args)).CallDeferred();
        else if (Argument(args, "--forge-studio-courier-proof=") is { } courierProof)
            Callable.From(() => StartCourierProof(courierProof, args)).CallDeferred();
        else if (Argument(args, "--forge-studio-house-proof=") is { } houseProof)
            Callable.From(() => StartHouseProof(houseProof, args)).CallDeferred();
        else if ((Argument(args, "--forge-studio-interactive-proof=") ??
            Argument(args, "--forge-studio-conditions-proof=")) is { } conditionsProof)
            Callable.From(() => StartConditionsProof(conditionsProof, args)).CallDeferred();
        else if (Argument(args, "--forge-studio-starter-proof=") is { } starterProof)
            Callable.From(() => StartStarterProof(starterProof, args)).CallDeferred();
        else if (Argument(args, "--forge-studio-path-proof=") is { } pathProof)
            Callable.From(() => StartPathProof(pathProof, args)).CallDeferred();
        else if (Argument(args, "--forge-studio-services-proof=") is { } servicesProof)
            Callable.From(() => StartServicesProof(servicesProof, args)).CallDeferred();
        else if (Argument(args, "--forge-studio-day-care-proof=") is { } dayCareProof)
            Callable.From(() => StartDayCareProof(dayCareProof, args)).CallDeferred();
        else if (Argument(args, "--forge-studio-contact-proof=") is { } contactProof)
            Callable.From(() => StartContactProof(contactProof, args)).CallDeferred();
        else if (Argument(args, "--forge-studio-dialogue-proof=") is { } dialogueProof)
            Callable.From(() => StartDialogueProof(dialogueProof, args)).CallDeferred();
        else if (Argument(args, "--forge-studio-authoring-proof=") is { } authoringProof)
            Callable.From(() => StartAuthoringProof(authoringProof, args)).CallDeferred();
        else if (Argument(args, "--forge-studio-rock-proof=") is { } rockProof)
            Callable.From(() => StartRockProof(rockProof, args)).CallDeferred();
        else if (Argument(args, "--forge-studio-variants-proof=") is { } variantsProof)
            Callable.From(() => StartVariantsProof(variantsProof, args)).CallDeferred();
        else if (proof is not null)
            Callable.From(() => StartProof(proof, args)).CallDeferred();
        else if (Argument(args, "--forge-studio-legacy-proof=") is { } legacyProof)
            Callable.From(() => StartLegacyProof(legacyProof, args)).CallDeferred();
        else if (Argument(args, "--project=") is { } project)
            TryWork(() => LoadNative(project, Argument(args, "--map=")));
        else if (Argument(args, "--legacy=") is { } legacy)
            TryWork(() => LoadLegacy(legacy, Argument(args, "--map=")));
    }

    public override void _ShortcutInput(InputEvent input)
    {
        if (input is not InputEventKey { Pressed: true, Echo: false, CtrlPressed: true } key ||
            _projectChooser.Visible || _legacyChooser.Visible || _packageChooser.Visible || _initializeChooser.Visible ||
            _discardDialog.Visible || _createMapDialog.Visible || _gameChooser.Visible || AuthoringDialogOpen())
            return;
        Key code = key.PhysicalKeycode != Key.None ? key.PhysicalKeycode : key.Keycode;
        switch (code)
        {
            case Key.O: RequestOpenProject(); break;
            case Key.S: Save(); break;
            case Key.N: ShowCreateMap(); break;
            case Key.Z when key.ShiftPressed: Redo(); break;
            case Key.Z: Undo(); break;
            case Key.Y: Redo(); break;
            default: return;
        }
        GetViewport().SetInputAsHandled();
    }

    private void RequestOpenProject() => _projectChooser.PopupCentered(new Vector2I(840, 580));
    private void RequestOpenLegacy() => _legacyChooser.PopupCentered(new Vector2I(840, 580));
    private void OpenProjectFromPath(string path) => ConfirmDiscard(() => TryWork(() => LoadNative(path)));
    private void OpenLegacyFromPath(string path) => ConfirmDiscard(() => TryWork(() => LoadLegacy(path)));

    private void LoadNative(string path, string? selectedMap = null, string? selectedTile = null)
    {
        ForgeProjectFile source = ForgeWorkspace.Open(path);
        IReadOnlyList<ContentDiagnostic> issues = ForgeWorkspace.Validate(source);
        if (issues.Count > 0)
            throw new NativeContentException(issues);
        string? mapId = selectedMap ?? source.Project.Maps.FirstOrDefault()?.Id;
        if (mapId is not null && !source.Project.Maps.Any(map => map.Id == mapId))
            throw new InvalidDataException(Tr("The native project does not contain map {0}.").FormatWith(mapId));
        _source = source;
        _savedProject = source.Project;
        _legacyRoot = null;
        _legacyItems = [];
        _legacyMap = null;
        ResetHistory();
        _mapId = mapId;
        _projectChooser.CurrentDir = Path.GetDirectoryName(source.Path)!;
        SelectTool(CanvasTool.Brush);
        SetTarget(PaintTarget.Tiles);
        ResetMapView(selectedTile);
        Report(Tr("Opened {0}.").FormatWith(source.Project.Name));
    }

    private void LoadLegacy(string path, string? selectedMap = null)
    {
        IReadOnlyList<LegacyMapSummary> maps = LegacyWorkspace.List(path);
        string? mapId = selectedMap ?? maps.FirstOrDefault(map => map.Id == "MAP_ROUTE101")?.Id ?? maps.FirstOrDefault()?.Id;
        LegacyMapFile? preview = mapId is null ? null : LegacyWorkspace.Open(path, LegacyName(maps, mapId));
        _legacyRoot = path;
        _legacyItems = maps;
        _legacyMap = preview;
        _source = null;
        _savedProject = null;
        ResetHistory();
        _mapId = preview?.Id;
        _legacyChooser.CurrentDir = path;
        SelectTool(CanvasTool.Inspect);
        ResetMapView();
        Report(Tr("Browsing the integrated maps in read-only mode."));
    }

    private void ResetHistory()
    {
        _workspace = Workspace.Maps;
        _mapTool = CanvasTool.Brush;
        _undo.Clear();
        _redo.Clear();
        _mapFilter.Text = "";
        _diagnosticsPanel.Hide();
    }

    private void OpenMap(string id)
    {
        if (_mapId == id)
            return;
        TryWork(() =>
        {
            if (_legacyRoot is not null)
                _legacyMap = LegacyWorkspace.Open(_legacyRoot, LegacyName(_legacyItems, id));
            _mapId = id;
            ResetMapView();
        }, RefreshMapList);
    }

    private void ResetMapView(string? preferredTile = null)
    {
        _selectedEvent = null;
        if (_workspace == Workspace.Services && !HasServices(ActiveMap))
            _workspace = Workspace.Maps;
        RefreshComposedMap();
        ResetAuthoringTools();
        if (ActiveMap is not null)
            SelectTool(_workspace == Workspace.Maps ? _mapTool : CanvasTool.Inspect);
        _activeLayer = ActiveMap?.Layers.FirstOrDefault()?.Id;
        _hiddenLayers.Clear();
        _hiddenLegacyBackgrounds.Clear();
        _inspected = null;
        NativeTileset? tileset = Tileset();
        _selectedTile = tileset?.Tiles.FirstOrDefault(tile => tile.Id == preferredTile)?.Id ?? tileset?.Tiles.FirstOrDefault()?.Id;
        RefreshDocument();
    }

    private void RefreshDocument()
    {
        _projectLabel.Text = _source?.Project.Name ?? (_legacyRoot is null ? Tr("Project") : Tr("Integrated game maps"));
        _projectLabel.TooltipText = _source?.Path ?? _legacyRoot ?? "";
        _projectKind.Text = _source is not null ? Tr("Native project") : _legacyRoot is not null ? Tr("Legacy · Read only") : Tr("No project open");
        _projectKind.AddThemeColorOverride("font_color", _legacyRoot is null ? StudioTheme.Muted : StudioTheme.Accent);
        _mapTitle.Text = ActiveMap?.Name ?? _legacyMap?.DisplayName ?? Tr("Map canvas");
        _mapDetails.Text = ActiveMap is { } map ? $"{map.Id}  ·  {map.Width} × {map.Height}" :
            _legacyMap is { } legacy ? $"{legacy.Id}  ·  {legacy.Width} × {legacy.Height}" : "";
        _mapDetails.TooltipText = _mapDetails.Text;
        RefreshMapList();
        RefreshLayers();
        RefreshPalette();
        RefreshResourceList();
        RefreshLinks();
        RenderCurrent(resetView: true);
        RefreshInspector();
        UpdateCommands();
    }

    private void RefreshMapList()
    {
        _mapList.Clear();
        string filter = _mapFilter.Text.Trim();
        IEnumerable<(string Id, string Name)> maps = _source is { } native
            ? native.Project.Maps.Select(map => (map.Id, map.Name))
            : _legacyItems.Select(map => (map.Id, map.DisplayName));
        foreach ((string id, string name) in maps.OrderBy(map => map.Name, StringComparer.OrdinalIgnoreCase))
        {
            if (!name.Contains(filter, StringComparison.OrdinalIgnoreCase) && !id.Contains(filter, StringComparison.OrdinalIgnoreCase))
                continue;
            int index = _mapList.AddItem(name);
            _mapList.SetItemMetadata(index, id);
            _mapList.SetItemTooltip(index, id);
            if (_mapId == id)
                _mapList.Select(index);
        }
    }

    private void RefreshLayers()
    {
        ReplaceChildren(_layers);
        if (_legacyMap is not null)
        {
            RefreshLegacyLayers();
            return;
        }
        if (_composedMap is not { } map)
            return;
        if (!map.Layers.Any(layer => layer.Id == _activeLayer))
            _activeLayer = map.Layers.FirstOrDefault()?.Id;
        var group = new ButtonGroup();
        foreach (NativeLayer layer in Enumerable.Reverse(map.Layers))
        {
            var row = Row(5);
            var shown = new CheckBox { ButtonPressed = !_hiddenLayers.Contains(layer.Id), TooltipText = Tr("Toggle layer visibility") };
            shown.Toggled += visible =>
            {
                if (visible)
                    _hiddenLayers.Remove(layer.Id);
                else
                    _hiddenLayers.Add(layer.Id);
                RenderCurrent();
                UpdateCommands();
            };
            row.AddChild(shown);
            var button = new Button
            {
                Text = layer.Id, ToggleMode = true, ButtonGroup = group, ButtonPressed = layer.Id == _activeLayer,
                SizeFlagsHorizontal = SizeFlags.ExpandFill, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
                TooltipText = layer.Foreground ? Tr("Foreground layer") : Tr("Background layer")
            };
            button.Pressed += () =>
            {
                _activeLayer = layer.Id;
                UpdateCommands();
            };
            row.AddChild(button);
            _layers.AddChild(row);
        }
    }

    private NativeTileset? Tileset() => ActiveMap is { } map ? _source!.Project.Tilesets.FirstOrDefault(tileset => tileset.Id == map.Tileset) : null;

    private void SetTarget(PaintTarget target)
    {
        _target = target;
        _tiles.SetPressedNoSignal(target == PaintTarget.Tiles);
        _terrain.SetPressedNoSignal(target == PaintTarget.Terrain);
        _height.SetPressedNoSignal(target == PaintTarget.Elevation);
        if (target != PaintTarget.Tiles && _canvas.Tool == CanvasTool.Inspect)
            SelectTool(CanvasTool.Brush);
        UpdateCommands();
    }

    private void SelectTool(CanvasTool tool)
    {
        _canvas.Tool = tool;
        _brush.SetPressedNoSignal(tool == CanvasTool.Brush);
        _rectangle.SetPressedNoSignal(tool == CanvasTool.Rectangle);
        _inspect.SetPressedNoSignal(tool == CanvasTool.Inspect);
        RefreshFootprint();
    }

    private void RenderCurrent(bool resetView = false)
    {
        TryWork(() =>
        {
            var options = new ForgeRenderOptions(_grid.ButtonPressed, _collision.ButtonPressed, _elevations.ButtonPressed,
                _markers.ButtonPressed, _hiddenLayers, PreviewActor);
            ForgeImage? image = null;
            if (_source is { } source && ActiveMap is { } map)
                image = ForgeWorkspace.Render(source, map.Id, options);
            else if (_legacyMap is { } legacy)
            {
                image = LegacyWorkspace.Render(legacy, options, _hiddenLegacyBackgrounds);
            }
            _canvas.Display(image, resetView);
            RefreshActorOverlays();
        }, () => _canvas.Display(null, resetView: true));
    }

    private void RefreshActorOverlays()
    {
        _canvas.SetTrainerSightActors(_trainerSightOverlay.ButtonPressed && _workspace is Workspace.Actors or Workspace.Battles
            ? ActiveMap?.Actors.Where(actor => actor.TrainerSight is not null).ToArray() ?? []
            : []);
        _canvas.SetMovingActors(_actorMovementOverlay.ButtonPressed && _workspace == Workspace.Actors
            ? _composedMap?.Actors.Where(actor => actor.Movement is not null).ToArray() ?? []
            : []);
    }

    private void RefreshLinks()
    {
        if (ActiveMap is { } map)
        {
            var destinations = map.Connections.Select(link => $"{Tr(link.Direction.ToString())} → {link.Map} ({link.Offset:+0;-0;0})")
                .Concat(map.Warps.Select(link => $"{link.Id} → {link.Map} / {link.Destination}"));
            _links.Text = string.Join("\n", destinations.DefaultIfEmpty(Tr("No connections or warps.")));
        }
        else if (_legacyMap is { } legacy)
        {
            var destinations = legacy.World.Connections.Select(link => $"{Tr(link.Direction.ToString())} → {link.DestinationMap} ({link.Offset:+0;-0;0})")
                .Concat(legacy.Markers.Where(marker => marker.Kind == "Warp").Select(marker => $"{marker.Id} → {marker.Detail}"));
            _links.Text = string.Join("\n", destinations.DefaultIfEmpty(Tr("No connections or warps.")));
        }
        else
        {
            _links.Text = Tr("Select a map to view its links.");
        }
    }

    private void InspectPoint(NativePoint point)
    {
        _inspected = point;
        _selectedEvent = null;
        RefreshInspector();
        if (_legacyMap is { } legacy && LegacyWorkspace.NativeTileIdAt(legacy, point.X, point.Y) is { } tile && _paletteTiles is not null)
            RevealTile(tile);
    }

    private void RefreshInspector()
    {
        UpdateCellCommands();
        if (_workspace != Workspace.Maps && ActiveMap is { } active)
        {
            InspectWorkspace(active);
            return;
        }
        _inspectorHeading.Text = Tr("Cell inspector");
        if (_inspected is not { } point)
        {
            _inspector.Text = Tr("Click a map cell to inspect its tiles, terrain and objects.");
            return;
        }
        var details = new List<string>();
        if (_composedMap is { } map && map.Contains(point))
        {
            int index = map.Index(point);
            if (map.Warps.FirstOrDefault(warp => warp.At == point) is { } exit)
            {
                _inspectorHeading.Text = Tr("Warp destination");
                details.Add($"{exit.Id} → {exit.Map} / {exit.Destination}");
            }
            details.Add(Tr("Cell {0}, {1}  ·  {2}").FormatWith(point.X, point.Y, TerrainName(map.Terrain[index])));
            details.Add(Tr("Elevation {0}").FormatWith(map.ElevationAt(index)));
            if (point == map.Spawn)
                details.Add(Tr("Player spawn"));
            details.AddRange(map.Layers.Select(layer => $"{layer.Id}: {layer.Tiles[index] ?? Tr("Empty")}"));
            AddAuthoringDetails(details, point);
            details.AddRange(map.Actors.Where(actor => actor.At == point)
                .Select(actor => $"{Tr("Actor")} {actor.Id} · {Tr(actor.Facing.ToString())}\n" +
                    $"{Tr("Graphics")} {actor.CampaignGraphics ?? actor.Tile}\n{Tr("Event")} {actor.Event}" +
                    (actor.VisibleWhen is { } visibility
                        ? $"\n{Tr("Visible when")} {visibility.Flag} = {visibility.Value}"
                        : "") + (actor.Movement is { } movement
                        ? $"\n{Tr("Movement")} {MovementName(movement.Kind)}" : "")));
            details.AddRange((map.FloorDrops ?? []).Where(drop => drop.At == point).Select(drop =>
                $"Floor drop → {drop.Map} ({drop.Arrival.X}, {drop.Arrival.Y})"));
            details.AddRange((map.InteractPoints ?? []).Where(entry => entry.At == point).Select(entry =>
                Tr("Interact point {0} → {1}").FormatWith(entry.Id, entry.Event) +
                (entry.DetectableHiddenItem ? "\n" + Tr("Hidden item · {0}").FormatWith(entry.HideWhenFlag ?? "") : "")));
            details.AddRange((map.StepTriggers ?? []).Where(trigger => trigger.At == point).Select(trigger =>
                Tr("Step trigger {0} → {1}\n{2} = {3}").FormatWith(trigger.Id, trigger.Event, trigger.Variable, trigger.Value)));
        }
        else if (_legacyMap?.Cell(point.X, point.Y) is { } cell)
        {
            details.Add(Tr("Cell {0}, {1}  ·  collision {2}").FormatWith(point.X, point.Y, cell.Collision));
            details.Add(Tr("Elevation {0}  ·  metatile {1}").FormatWith(cell.Elevation, cell.MetatileId));
            details.Add(Tr("Behavior 0x{0:X2}").FormatWith(cell.Behavior));
            details.AddRange(_legacyMap.Markers.Where(mark => mark.X == point.X && mark.Y == point.Y)
                .Select(mark => $"{Tr(mark.Kind)} {mark.Id}\n{mark.Detail}"));
            details.AddRange(_legacyMap.ArtworkAt(point.X, point.Y).GroupBy(tile => tile.Background).OrderBy(group => group.Key)
                .Select(group => Tr("BG{0} · {1} atlas tiles").FormatWith(group.Key, group.Count())));
        }
        _inspector.Text = string.Join("\n", details);
    }

    private void UpdatePointer(NativePoint? point)
    {
        _hovered = point;
        RefreshFootprint();
        _pointerLabel.Text = point is not { } cell ? "" : _composedMap is { } map ?
            $"{cell.X}, {cell.Y}   ·   {TerrainName(map.Terrain[map.Index(cell)])}" : $"{cell.X}, {cell.Y}";
    }

    private string TerrainName(NativeTerrain terrain) => Tr(terrain == NativeTerrain.BridgeDeck ? "Bridge deck" : terrain.ToString());

    private void ApplyStroke(MapStroke stroke)
    {
        if (TryExtractStroke(stroke)) return;
        if (_source is not { } source || ActiveMap is not { } map || !_canvas.CanPaint)
            return;
        TryWork(() =>
        {
            NativeProject draft = source.Project;
            if (ApplyResourceStroke(stroke, source, map)) return;
            if (_manualOverride.ButtonPressed)
            {
                var edit = Paint(stroke.Start, stroke.End);
                Commit(ForgeWorkspace.OverrideCells(draft, map.Id, StrokeCells(stroke)
                    .Select(point => new NativeCellOverride(point, edit.Layer, edit.Tile, edit.Terrain, edit.Elevation))));
                return;
            }
            if (stroke.Rectangle)
            {
                draft = ForgeWorkspace.Paint(draft, map.Id, Paint(stroke.Start, stroke.End));
            }
            else
            {
                foreach (NativePoint point in stroke.Cells)
                    draft = ForgeWorkspace.Paint(draft, map.Id, Paint(point, point));
            }
            Commit(draft);
        });
    }

    private ForgePaint Paint(NativePoint from, NativePoint to) => _target switch
    {
        PaintTarget.Terrain => new ForgePaint(from, to, Terrain: (NativeTerrain)_terrainPicker.GetSelectedId()),
        PaintTarget.Elevation => new ForgePaint(from, to, Elevation: (byte)_heightPicker.Value),
        _ => new ForgePaint(from, to, Layer: _activeLayer, Tile: _selectedTile)
    };

    private void Commit(NativeProject edit, string? selectedMap = null)
    {
        if (_source is not { } source || ReferenceEquals(edit, source.Project))
            return;
        _undo.Add(source.Project);
        if (_undo.Count > UndoLimit)
            _undo.RemoveAt(0);
        _redo.Clear();
        SetDraft(edit, selectedMap);
        Report(Tr("Project updated."));
    }

    private void SetDraft(NativeProject project, string? selectedMap = null)
    {
        _source = _source! with { Project = project };
        if (selectedMap is not null || ActiveMap is null)
        {
            _mapId = selectedMap ?? project.Maps.FirstOrDefault()?.Id;
            ResetMapView();
        }
        else
        {
            RefreshComposedMap();
            RefreshMapList();
            RefreshLayers();
            RefreshLinks();
            RenderCurrent();
            RefreshInspector();
            RefreshResourceList();
        }
        _diagnosticsPanel.Hide();
        UpdateCommands();
    }

    private void Undo() => RestoreHistory(_undo, _redo, Tr("Undid the last edit."));
    private void Redo() => RestoreHistory(_redo, _undo, Tr("Redid the last edit."));

    private void RestoreHistory(List<NativeProject> from, List<NativeProject> to, string message)
    {
        if (_source is not { } source || from.Count == 0)
            return;
        NativeProject previous = from[^1];
        from.RemoveAt(from.Count - 1);
        to.Add(source.Project);
        SetDraft(previous);
        Report(message);
    }

    private void Save()
    {
        if (_source is not { } source || !Dirty)
            return;
        TryWork(() =>
        {
            _source = ForgeWorkspace.Save(source.Path, source.Project, source.Fingerprint);
            _savedProject = _source.Project;
            UpdateCommands();
            Report(Tr("Saved {0}.").FormatWith(Path.GetFileName(source.Path)));
        });
    }

    private void Validate()
    {
        if (_source is not { } source)
            return;
        TryWork(() =>
        {
            IReadOnlyList<ContentDiagnostic> issues = ForgeWorkspace.Validate(source);
            ShowDiagnostics(issues);
            Report(issues.Count == 0 ? Tr("Validation passed.") : Tr("Validation found {0} issues.").FormatWith(issues.Count), issues.Count > 0);
        });
    }

    private void RequestPackage()
    {
        if (_source is not { } source || Dirty) return;
        _packageChooser.CurrentDir = Path.GetDirectoryName(source.Path)!;
        _packageChooser.PopupCentered(new Vector2I(840, 580));
    }

    private void BuildPackage(string output)
    {
        if (_source is not { } source || Dirty) return;
        TryWork(() =>
        {
            var saved = ForgeWorkspace.Open(source.Path);
            if (saved.Fingerprint != source.Fingerprint) throw new ForgeConflictException();
            string manifest = ForgeWorkspace.Build(saved, output);
            _diagnostics.Text = Tr("Playable package built.").ToString() + "\n" + manifest;
            _diagnosticsPanel.Show();
            Report(Tr("Built {0}.").FormatWith(Path.GetFileName(manifest)));
        });
    }

    private string? _playtestGame;

    private void RequestPlaytest()
    {
        if (ActiveMap is null || Dirty)
            return;
        // La distribución de Studio está junto a la del juego. Un proyecto abierto nunca elige el ejecutable.
        if (_playtestGame is null && !OS.HasFeature("editor"))
        {
            string installed = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath())!,
                "..", "..", "windows-x64", "PokemonEmeraldDefinitive.exe"));
            if (File.Exists(installed))
                _playtestGame = installed;
        }
        if (_playtestGame is { } game && File.Exists(game))
            PlaySavedMap(game);
        else
            _gameChooser.PopupCentered(new Vector2I(840, 580));
    }

    private void PlaySavedMap(string game)
    {
        if (_source is not { } source || ActiveMap is not { } map || Dirty)
            return;
        TryWork(() =>
        {
            if (!NativeContentValidation.IsId(source.Project.Id))
                throw new InvalidDataException(Tr("Choose a valid project ID before playtesting."));
            string output = _playtestProofDirectory ?? ProjectSettings.GlobalizePath($"user://playtests/package-{source.Project.Id}");
            var test = ForgeWorkspace.PreparePlaytest(source, map.Id, game, output);
            if (_playtestProofDirectory is null)
                test.Launch();
            else
                _preparedPlaytest = test;
            _playtestGame = test.Game;
            Report(Tr("Playing {0} with the isolated Forge save for {1}.").FormatWith(map.Id, source.Project.Id));
        }, () => _playtestGame = null);
    }

    private void ShowDiagnostics(IReadOnlyList<ContentDiagnostic> issues)
    {
        _issues = issues;
        _issueIndex = 0;
        _validationTitle.Text = Tr("Validation · {0} issues").FormatWith(issues.Count);
        _locateIssue.Visible = issues.Any(issue => issue.Location.StartsWith("maps/", StringComparison.Ordinal));
        _diagnostics.Text = issues.Count == 0 ? Tr("Static checks passed. Use Build & Play to verify movement and story conditions.") :
            string.Join("\n", issues.Select(issue => $"{issue.Location}  ·  {issue.Code}  ·  {issue.Message}"));
        _diagnosticsPanel.Show();
    }

    private void ShowCreateMap()
    {
        if (_source is not { } source || source.Project.Tilesets.Length == 0)
            return;
        _createTileset.Clear();
        foreach (NativeTileset tileset in source.Project.Tilesets)
            _createTileset.AddItem(tileset.Id);
        _createTileset.Selected = Math.Max(0, Array.FindIndex(source.Project.Tilesets, tileset => tileset.Id == ActiveMap?.Tileset));
        _createId.Clear();
        _createName.Clear();
        _createError.Text = "";
        _createMapDialog.PopupCentered(new Vector2I(460, 300));
        _createId.GrabFocus();
    }

    private void CreateMap()
    {
        if (_source is not { } source)
            return;
        string id = _createId.Text.Trim();
        string name = _createName.Text.Trim();
        try
        {
            if (name.Length == 0)
                throw new ArgumentException(Tr("Enter a name for the map."));
            string tileset = source.Project.Tilesets[_createTileset.Selected].Id;
            NativeProject edit = ForgeWorkspace.CreateMap(source.Project, id, name, (int)_createWidth.Value, (int)_createHeight.Value, tileset);
            Commit(edit, id);
            _createMapDialog.Hide();
        }
        catch (Exception error) when (IsWorkspaceError(error))
        {
            _createError.Text = error.Message;
            _createError.TooltipText = error.Message;
        }
    }

    private void UpdateCommands()
    {
        bool native = ActiveMap is not null;
        bool map = native || _legacyMap is not null;
        _mapFilter.Editable = _source is not null || _legacyRoot is not null;
        _newMap.Disabled = _source is null || _source.Project.Tilesets.Length == 0;
        _save.Disabled = !Dirty;
        _undoCommand.Disabled = _undo.Count == 0;
        _redoCommand.Disabled = _redo.Count == 0;
        _validate.Disabled = _source is null;
        _buildPackage.Disabled = _source is null || Dirty;
        _play.Disabled = !native || Dirty;
        _play.TooltipText = Dirty
            ? Tr("Save changes before starting a playtest.")
            : Tr("Build the saved project and play this map with an isolated Forge save.");
        _brush.Disabled = !native;
        _rectangle.Disabled = !native;
        _inspect.Disabled = !map;
        _zoomIn.Disabled = _zoomOut.Disabled = _fit.Disabled = !map;
        _grid.Disabled = _collision.Disabled = _elevations.Disabled = _markers.Disabled = !map;
        _trainerSightOverlay.Disabled = !map;
        _actorMovementOverlay.Disabled = !native;
        if (_editMusic is not null) _editMusic.Disabled = !native;
        if (_lightingButton is not null) _lightingButton.Disabled = !native;
        RefreshWorkspaceControls(native, map);
        _welcome.Visible = !map;
        _dirtyLabel.Text = _source is null ? "" : Dirty ? Tr("Unsaved changes") : Tr("Saved");
        _dirtyLabel.AddThemeColorOverride("font_color", Dirty ? StudioTheme.Accent : StudioTheme.Muted);

        bool tiles = _target == PaintTarget.Tiles;
        UpdatePaletteControls(native);
        bool hiddenLayer = _activeLayer is not null && _hiddenLayers.Contains(_activeLayer);
        bool baseLayer = ActiveMap?.Layers.Any(layer => layer.Id == _activeLayer) == true;
        _canvas.CanPaint = native && (!tiles || (_activeLayer is not null && !hiddenLayer && (baseLayer || _manualOverride.ButtonPressed)));
        UpdateAuthoringCommands(native);
        if (_workspace != Workspace.Maps) _canvas.CanPaint = false;
        UpdateCombatContentCommands();
    }

    private void ConfirmDiscard(Action transition)
    {
        if (!Dirty)
        {
            transition();
            return;
        }
        _afterDiscard = transition;
        _discardDialog.PopupCentered();
    }

    private void Report(string message, bool error = false)
    {
        _status.Text = message;
        _status.TooltipText = message;
        _status.AddThemeColorOverride("font_color", error ? StudioTheme.Error : StudioTheme.Muted);
    }

    private void TryWork(Action operation, Action? onError = null)
    {
        try
        {
            operation();
        }
        catch (Exception error) when (IsWorkspaceError(error))
        {
            onError?.Invoke();
            if (error is NativeContentException validation)
                ShowDiagnostics(validation.Diagnostics);
            Report(error.Message, error: true);
        }
    }

    private static bool IsWorkspaceError(Exception error) => error is IOException or InvalidDataException or UnauthorizedAccessException
        or JsonException or KeyNotFoundException or ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception;

    private static void ReplaceChildren(Node parent)
    {
        foreach (Node child in parent.GetChildren())
        {
            parent.RemoveChild(child);
            child.QueueFree();
        }
    }

    private static string? Argument(string[] args, string prefix) => args.FirstOrDefault(value => value.StartsWith(prefix, StringComparison.Ordinal))?[prefix.Length..];

    private static string LegacyName(IReadOnlyList<LegacyMapSummary> maps, string id) =>
        maps.FirstOrDefault(map => map.Id.Equals(id, StringComparison.OrdinalIgnoreCase))?.Name ?? id;
}

internal static class StudioText
{
    public static string FormatWith(this string template, params object[] values) => string.Format(template, values);
}
