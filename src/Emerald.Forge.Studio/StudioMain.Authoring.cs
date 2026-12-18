using Emerald.Content;
using Emerald.Forge.Core;
using Godot;

namespace Emerald.Forge.Studio;

public sealed partial class StudioMain : Control
{
    private enum ResourceKind { RawTiles, Prefabs, TerrainBrushes }
    private OptionButton _resourceKind = null!;
    private VBoxContainer _resourcePanel = null!;
    private LineEdit _resourceFilter = null!;
    private ItemList _resourceList = null!;
    private TextureRect _resourcePreview = null!;
    private CheckBox _eraseTerrain = null!;
    private CheckBox _manualOverride = null!;
    private HBoxContainer _instanceCommands = null!;
    private Button _replaceInstance = null!;
    private Button _clearOverrides = null!;
    private Button _extractPrefab = null!;
    private FileDialog _prefabFile = null!;
    private NativeRegion? _extractedRegion;
    private bool _selectExtraction;
    private string? _resourceId;
    private string? _moveInstance;
    private NativePoint? _hovered;
    private ResourceKind Resources => (ResourceKind)_resourceKind.GetSelectedId();

    private void BuildResourcePalette(VBoxContainer section)
    {
        _resourceKind = new OptionButton();
        _resourceKind.AddItem(Tr("Raw tiles"), (int)ResourceKind.RawTiles);
        _resourceKind.AddItem(Tr("Prefabs"), (int)ResourceKind.Prefabs);
        _resourceKind.AddItem(Tr("Terrain brushes"), (int)ResourceKind.TerrainBrushes);
        _resourceKind.ItemSelected += _ => ChangeResourceMode();
        section.AddChild(_resourceKind);
        _manualOverride = new CheckBox { Text = Tr("Paint manual overrides"), TooltipText = Tr("Paint over prefab or terrain composition without editing its source.") };
        _manualOverride.Toggled += _ => UpdateCommands();
        section.AddChild(_manualOverride);
        _extractPrefab = Command(section, "Extract prefab…", BeginExtraction, "Drag a rectangle on the integrated map to export a local prefab definition.");
        _resourcePanel = Column(4);
        section.AddChild(_resourcePanel);
        _resourceFilter = new LineEdit { PlaceholderText = Tr("Filter by name, category or ID"), ClearButtonEnabled = true };
        _resourceFilter.TextChanged += _ => RefreshResourceList();
        _resourcePanel.AddChild(_resourceFilter);
        _resourceList = new ItemList { CustomMinimumSize = new Vector2(0, 82), SizeFlagsVertical = SizeFlags.ExpandFill };
        _resourceList.ItemSelected += index =>
        {
            _resourceId = _resourceList.GetItemMetadata((int)index).AsString();
            _moveInstance = null;
            SelectTool(Resources == ResourceKind.TerrainBrushes ? CanvasTool.Rectangle : CanvasTool.Brush);
            UpdateCommands();
            RefreshResourcePreview();
        };
        _resourcePanel.AddChild(_resourceList);
        _resourcePreview = new TextureRect
        {
            CustomMinimumSize = new Vector2(0, 50), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, TextureFilter = TextureFilterEnum.Nearest
        };
        _resourcePanel.AddChild(_resourcePreview);
        _eraseTerrain = new CheckBox { Text = Tr("Erase selected terrain brush") };
        _resourcePanel.AddChild(_eraseTerrain);
        Command(_resourcePanel, "Import prefab…", () => OpenPrefabFile(save: false), "Add a compatible local prefab definition to the project.");

        _prefabFile = new FileDialog
        {
            Access = FileDialog.AccessEnum.Filesystem,
            Filters = ["*.json ; Forge Prefab"],
            UseNativeDialog = false
        };
        _prefabFile.FileSelected += path => TryWork(() => WriteOrImportPrefab(path));
        AddChild(_prefabFile);
    }

    private void BuildCellCommands(VBoxContainer section)
    {
        _instanceCommands = Row(4);
        section.AddChild(_instanceCommands);
        Command(_instanceCommands, "Move", BeginMoveInstance, "Move the inspected instance to a new anchor.");
        _replaceInstance = Command(_instanceCommands, "Replace", ReplaceInstance, "Replace the inspected instance with the selected prefab.");
        Command(_instanceCommands, "Remove", RemoveInstance, "Remove the inspected prefab instance.");
        _clearOverrides = Command(section, "Clear cell overrides", () => TryWork(() =>
        {
            if (_source is { } source && ActiveMap is { } map && _inspected is { } point)
                Commit(ForgeWorkspace.ClearOverrides(source.Project, map.Id, point));
        }), "Restore the composed tile, elevation and collision at this cell.");
    }

    private bool AuthoringDialogOpen() => _prefabFile.Visible || ActorDialogOpen || LinksDialogOpen || EventDialogOpen ||
        CombatContentDialogOpen || MusicDialogOpen || _lightingDialog?.Visible == true || _servicesDialog?.Visible == true || _mapEntryDialog?.Visible == true;

    private void RefreshComposedMap() => _composedMap = ActiveMap is { } map ? ForgeWorkspace.MaterializeMap(_source!.Project, map.Id) : null;

    private void ResetAuthoringTools()
    {
        _selectExtraction = false;
        _extractedRegion = null;
        _resourceId = _moveInstance = null;
        _hovered = null;
        _resourceKind.Select(0);
        _manualOverride.SetPressedNoSignal(false);
        _eraseTerrain.SetPressedNoSignal(false);
        _resourceFilter.Clear();
        if (ActiveMap is not null && _canvas.Tool == CanvasTool.Inspect) SelectTool(CanvasTool.Brush);
        RefreshFootprint();
    }

    private void ChangeResourceMode()
    {
        _resourceId = _moveInstance = null;
        _resourceFilter.Clear();
        RefreshResourceList();
        UpdateCommands();
        UpdateCellCommands();
    }

    private IEnumerable<(string Id, string Name, string Category)> AvailableResources()
    {
        if (_source is not { } source || ActiveMap is not { } map) return [];
        return Resources switch
        {
            ResourceKind.Prefabs => source.Project.Prefabs.Where(item => item.Tileset == map.Tileset)
                .Select(item => (item.Id, item.Name, item.Category)),
            ResourceKind.TerrainBrushes => source.Project.TerrainBrushes.Where(item => item.Tileset == map.Tileset)
                .Select(item => (item.Id, item.Name, item.Category)),
            _ => []
        };
    }

    private void RefreshResourceList()
    {
        _resourceList.Clear();
        string filter = _resourceFilter.Text.Trim();
        foreach (var item in AvailableResources().Where(item =>
            $"{item.Id} {item.Name} {item.Category}".Contains(filter, StringComparison.OrdinalIgnoreCase))
            .OrderBy(item => item.Category, StringComparer.OrdinalIgnoreCase).ThenBy(item => item.Name, StringComparer.OrdinalIgnoreCase))
        {
            int index = _resourceList.AddItem($"{item.Category} / {item.Name}");
            _resourceList.SetItemMetadata(index, item.Id);
            _resourceList.SetItemTooltip(index, item.Id);
            if (item.Id == _resourceId) _resourceList.Select(index);
        }
        RefreshResourcePreview();
    }

    private NativePrefab? ChosenPrefab() => _source is { } source && _resourceId is { } id && Resources == ResourceKind.Prefabs ?
        source.Project.Prefabs.FirstOrDefault(item => item.Id == id) : null;

    private void RefreshResourcePreview()
    {
        _resourcePreview.Texture = null;
        if (_source is { } source && ChosenPrefab() is { } prefab)
        {
            var image = ForgeWorkspace.RenderPrefab(source, prefab);
            using Image pixels = Image.CreateFromData(image.Width, image.Height, false, Image.Format.Rgba8, image.Rgba);
            _resourcePreview.Texture = ImageTexture.CreateFromImage(pixels);
            _resourcePreview.TooltipText = $"{prefab.Name} · {prefab.Width} × {prefab.Height}\n{prefab.Provenance}";
        }
        else if (_source is { } current && _resourceId is { } id && Resources == ResourceKind.TerrainBrushes &&
            current.Project.TerrainBrushes.FirstOrDefault(brush => brush.Id == id) is { } brush &&
            _paletteTiles?.Tiles.FirstOrDefault(tile => tile.Id == brush.Tiles[0].Tile) is { } tile)
        {
            _resourcePreview.Texture = new AtlasTexture
            {
                Atlas = _paletteTexture, Region = new Rect2(tile.X, tile.Y, NativeContentJson.CellSize, NativeContentJson.CellSize), FilterClip = true
            };
            _resourcePreview.TooltipText = brush.Provenance;
        }
        _resourcePreview.Visible = _resourcePreview.Texture is not null;
        RefreshFootprint();
    }

    private void UpdateAuthoringCommands(bool native)
    {
        bool semantic = native && Resources != ResourceKind.RawTiles;
        _resourceKind.Visible = native;
        _resourcePanel.Visible = semantic;
        _resourcePanel.SizeFlagsVertical = semantic ? SizeFlags.ExpandFill : SizeFlags.Fill;
        _manualOverride.Visible = native && !semantic;
        _eraseTerrain.Visible = semantic && Resources == ResourceKind.TerrainBrushes;
        _extractPrefab.Visible = _legacyMap is not null;
        if (_legacyMap is not null && _selectExtraction)
        {
            _rectangle.Disabled = false;
            _canvas.CanPaint = _canvas.Tool == CanvasTool.Rectangle;
        }
        if (semantic)
        {
            _brushTargets.Hide();
            _tileFilter.Hide();
            _paletteScroll.Hide();
            _paletteNavigation.Hide();
            _terrainPicker.Hide();
            _heightPicker.Hide();
            _erase.Hide();
            _paletteTitle.Text = Resources == ResourceKind.Prefabs ? Tr("Prefab library") : Tr("Terrain brushes");
            _paletteNote.Text = _moveInstance is not null ? Tr("Click the new anchor. Use Inspect to cancel placement.") :
                _resourceId is not null ? (Resources == ResourceKind.Prefabs ? Tr("Click to place the full footprint.") : Tr("Drag a rectangle or paint a stroke.")) :
                _resourceList.ItemCount == 0 ? Tr("No matching resources for this tileset.") : Tr("Select a resource to paint.");
            _paletteNote.TooltipText = _paletteNote.Text;
            _canvas.CanPaint = _resourceId is not null || _moveInstance is not null;
        }
        RefreshFootprint();
    }

    private NativePrefabInstance? InstanceAt(NativePoint? point) => point is { } cell && ActiveMap is { } map && _source is { } source
        ? map.PrefabInstances.FirstOrDefault(instance => ForgeWorkspace.Footprint(ForgeWorkspace.Prefab(source.Project, instance.Prefab), instance.At).Contains(cell))
        : null;

    private void UpdateCellCommands()
    {
        _instanceCommands.Visible = InstanceAt(_inspected) is not null;
        _replaceInstance.Disabled = ChosenPrefab() is null;
        _clearOverrides.Visible = _inspected is { } point && ActiveMap?.Authoring?.Overrides.Any(item => item.At == point) == true;
        UpdateObjectCommands();
    }

    private void AddAuthoringDetails(List<string> details, NativePoint point)
    {
        if (_source is not { } source || ActiveMap is not { } map) return;
        if (InstanceAt(point) is { } instance)
        {
            var prefab = ForgeWorkspace.Prefab(source.Project, instance.Prefab);
            details.Add(Tr("{0} · {1} (anchor {2}, {3})").FormatWith(prefab.Name, instance.Id, instance.At.X, instance.At.Y));
            foreach (var attachment in prefab.Attachments)
            {
                var at = ForgeWorkspace.AttachmentAt(prefab, instance, attachment.Id);
                details.Add(Tr("{0} {1} at {2}, {3}").FormatWith(Tr(attachment.Kind.ToString()), attachment.Id, at.X, at.Y));
            }
        }
        if (map.Authoring?.Terrain.FirstOrDefault(area => area.Cells.Contains(point)) is { } terrain)
            details.Add(Tr("Brush: {0}").FormatWith(ForgeWorkspace.TerrainBrush(source.Project, terrain.Brush).Name));
        if (map.Authoring?.Overrides.Any(item => item.At == point) == true) details.Add(Tr("Manual override"));
    }

    private void RefreshFootprint()
    {
        if (_hovered is not { } at || _source is not { } source || ActiveMap is not { } map ||
            _canvas.Tool == CanvasTool.Inspect || Resources != ResourceKind.Prefabs)
        {
            _canvas.PreviewFootprint(null);
            return;
        }
        var moving = map.PrefabInstances.FirstOrDefault(item => item.Id == _moveInstance);
        var prefab = moving is null ? ChosenPrefab() : ForgeWorkspace.Prefab(source.Project, moving.Prefab);
        if (prefab is null) { _canvas.PreviewFootprint(null); return; }
        var area = ForgeWorkspace.Footprint(prefab, at);
        bool fits = map.Contains(new(area.X, area.Y)) && map.Contains(new(area.X + area.Width - 1, area.Y + area.Height - 1)) &&
            !map.PrefabInstances.Any(instance => instance != moving &&
                area.Intersects(ForgeWorkspace.Footprint(ForgeWorkspace.Prefab(source.Project, instance.Prefab), instance.At))) &&
            (map.Authoring?.Terrain.Any(brush => ForgeWorkspace.TerrainBrush(source.Project, brush.Brush).Navigation == NativeTerrain.Water &&
                brush.Cells.Any(area.Contains)) != true);
        _canvas.PreviewFootprint(area, fits);
    }

    private void BeginMoveInstance()
    {
        if (InstanceAt(_inspected) is not { } instance) return;
        _resourceKind.Select((int)ResourceKind.Prefabs);
        _resourceId = instance.Prefab;
        _moveInstance = instance.Id;
        SelectTool(CanvasTool.Brush);
        RefreshResourceList();
        UpdateCommands();
    }

    private void ReplaceInstance() => TryWork(() =>
    {
        if (ActiveMap is { } map && InstanceAt(_inspected) is { } instance && ChosenPrefab() is { } replacement)
            Commit(ForgeWorkspace.ReplacePrefab(_source!.Project, map.Id, instance.Id, replacement.Id));
    });

    private void RemoveInstance() => TryWork(() =>
    {
        if (ActiveMap is { } map && InstanceAt(_inspected) is { } instance)
            Commit(ForgeWorkspace.RemovePrefab(_source!.Project, map.Id, instance.Id));
    });

    private bool ApplyResourceStroke(MapStroke stroke, ForgeProjectFile source, NativeMap map)
    {
        if (Resources == ResourceKind.RawTiles) return false;
        if (Resources == ResourceKind.Prefabs)
        {
            if (_moveInstance is { } moving)
            {
                var edit = ForgeWorkspace.MovePrefab(source.Project, map.Id, moving, stroke.End);
                _moveInstance = null;
                Commit(edit);
            }
            else if (ChosenPrefab() is { } prefab)
            {
                string id = prefab.Id + "-1";
                for (int n = 2; map.PrefabInstances.Any(item => item.Id == id); n++) id = prefab.Id + "-" + n;
                Commit(ForgeWorkspace.PlacePrefab(source.Project, map.Id, prefab.Id, id, stroke.End));
            }
        }
        else if (_resourceId is { } brush)
        {
            Commit(ForgeWorkspace.PaintTerrainCells(source.Project, map.Id, brush, StrokeCells(stroke), _eraseTerrain.ButtonPressed));
        }
        return true;
    }

    private static IEnumerable<NativePoint> StrokeCells(MapStroke stroke)
    {
        if (!stroke.Rectangle)
        {
            foreach (var cell in stroke.Cells) yield return cell;
            yield break;
        }
        for (int y = Math.Min(stroke.Start.Y, stroke.End.Y); y <= Math.Max(stroke.Start.Y, stroke.End.Y); y++)
        for (int x = Math.Min(stroke.Start.X, stroke.End.X); x <= Math.Max(stroke.Start.X, stroke.End.X); x++)
            yield return new(x, y);
    }

    private void BeginExtraction()
    {
        _selectExtraction = true;
        SelectTool(CanvasTool.Rectangle);
        UpdateCommands();
        Report(Tr("Drag across the entire structure to select its footprint."));
    }

    private bool TryExtractStroke(MapStroke stroke)
    {
        if (_legacyMap is null || !_selectExtraction) return false;
        _selectExtraction = false;
        _extractedRegion = new(Math.Min(stroke.Start.X, stroke.End.X), Math.Min(stroke.Start.Y, stroke.End.Y),
            Math.Abs(stroke.Start.X - stroke.End.X) + 1, Math.Abs(stroke.Start.Y - stroke.End.Y) + 1);
        SelectTool(CanvasTool.Inspect);
        UpdateCommands();
        OpenPrefabFile(save: true);
        return true;
    }

    private void OpenPrefabFile(bool save)
    {
        _prefabFile.FileMode = save ? FileDialog.FileModeEnum.SaveFile : FileDialog.FileModeEnum.OpenFile;
        _prefabFile.Title = save ? Tr("Export selected prefab") : Tr("Import prefab");
        if (save) _prefabFile.CurrentFile = "structure.json";
        _prefabFile.PopupCentered(new Vector2I(720, 480));
    }

    private void WriteOrImportPrefab(string path)
    {
        if (_legacyMap is { } map && _extractedRegion is { } region)
        {
            string id = Path.GetFileNameWithoutExtension(path);
            var prefab = LegacyWorkspace.ExtractPrefab(map, id, id, "Structures", region, new(0, 0));
            NativeContentFiles.ReplaceFile(path, NativeContentFiles.Encode(prefab), overwrite: false);
            Report(Tr("Exported {0} with its layers and local attachments.").FormatWith(id));
        }
        else if (_source is { } source)
        {
            var prefab = NativeContentFiles.Parse<NativePrefab>(NativeContentFiles.Read(path, NativeContentValidation.MaxDocumentBytes));
            Commit(ForgeWorkspace.WithResources(source.Project, [prefab], []));
        }
    }
}
