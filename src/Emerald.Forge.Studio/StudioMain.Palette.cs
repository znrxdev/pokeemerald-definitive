using Emerald.Content;
using Emerald.Forge.Core;
using Godot;

namespace Emerald.Forge.Studio;

public sealed partial class StudioMain : Control
{
    private const int TilesPerPage = 32;
    private readonly Dictionary<string, Button> _tileButtons = new(StringComparer.Ordinal);
    private readonly HashSet<int> _hiddenLegacyBackgrounds = [];
    private NativeTileset? _paletteTiles;
    private ImageTexture? _paletteTexture;
    private int _palettePage;

    private void RequestInitializeProject()
    {
        if (_legacyMap is not null && _paletteTiles is not null)
            _initializeChooser.PopupCentered(new Vector2I(840, 580));
    }

    private void InitializeProject(string directory)
    {
        if (_legacyMap is not { } legacy)
            return;
        TryWork(() =>
        {
            string? selected = _selectedTile;
            ForgeProjectFile project = LegacyWorkspace.InitializeProject(legacy, directory);
            LoadNative(project.Path, selectedTile: selected);
            Report(Tr("Created {0} from the {1} atlas.").FormatWith(project.Project.Name, legacy.AtlasName));
        });
    }

    private void RefreshLegacyLayers()
    {
        foreach (int background in new[] { 1, 2, 3 })
        {
            var row = new CheckBox
            {
                Text = $"BG{background}", ButtonPressed = !_hiddenLegacyBackgrounds.Contains(background),
                TooltipText = Tr("Show or hide this original map layer")
            };
            row.Toggled += visible =>
            {
                if (visible)
                    _hiddenLegacyBackgrounds.Remove(background);
                else
                    _hiddenLegacyBackgrounds.Add(background);
                RenderCurrent();
            };
            _layers.AddChild(row);
        }
    }

    private void RefreshPalette()
    {
        _paletteTiles = null;
        _paletteTexture = null;
        _tileFilter.Clear();
        TryWork(() =>
        {
            if (_source is { } source && Tileset() is { } tileset)
            {
                LoadPalette(tileset, ForgeWorkspace.Palette(source, tileset.Id));
            }
            else if (_legacyMap is { } legacy)
            {
                LegacyTilesetPalette palette = LegacyWorkspace.TilePalette(legacy);
                LoadPalette(palette.Tileset, palette.Image);
            }
        });
        ShowPalettePage(0);
        if (_selectedTile is { } selected)
            RevealTile(selected);
    }

    private void LoadPalette(NativeTileset tileset, ForgeImage rgba)
    {
        using Image pixels = Image.CreateFromData(rgba.Width, rgba.Height, false, Image.Format.Rgba8, rgba.Rgba);
        _paletteTexture = ImageTexture.CreateFromImage(pixels);
        _paletteTiles = tileset;
    }

    private NativeTile[] FilteredTiles()
    {
        string filter = _tileFilter.Text.Trim();
        NativeTile[] palette = _paletteTiles?.Tiles ?? [];
        return filter.Length == 0 ? palette : palette.Where(tile => tile.Id.Contains(filter, StringComparison.OrdinalIgnoreCase)).ToArray();
    }

    private void ShowPalettePage(int page)
    {
        ReplaceChildren(_palette);
        _tileButtons.Clear();
        NativeTile[] filtered = FilteredTiles();
        int last = Math.Max(0, (filtered.Length - 1) / TilesPerPage);
        _palettePage = Math.Clamp(page, 0, last);
        int start = _palettePage * TilesPerPage;
        int end = Math.Min(filtered.Length, start + TilesPerPage);
        foreach (NativeTile tile in filtered.AsSpan(start, end - start))
            AddTileButton(tile);
        _palettePrevious.Disabled = _palettePage == 0;
        _paletteNext.Disabled = _palettePage == last;
        _paletteRange.Text = filtered.Length == 0 ? Tr("No matching tiles") : $"{start + 1}–{end} / {filtered.Length}";
        _paletteScroll.ScrollVertical = 0;
        _erase.SetPressedNoSignal(_selectedTile is null);
    }

    private void AddTileButton(NativeTile tile)
    {
        var icon = new AtlasTexture
        {
            Atlas = _paletteTexture,
            Region = new Rect2(tile.X, tile.Y, NativeContentJson.CellSize, NativeContentJson.CellSize),
            FilterClip = true
        };
        var button = new Button
        {
            Icon = icon, IconAlignment = HorizontalAlignment.Center, ExpandIcon = true, TooltipText = tile.Id,
            CustomMinimumSize = new Vector2(48, 44), ToggleMode = true, ButtonPressed = tile.Id == _selectedTile
        };
        button.AddThemeConstantOverride("icon_max_width", NativeContentJson.CellSize * 2);
        button.Pressed += () => SelectTile(tile.Id);
        _tileButtons.Add(tile.Id, button);
        _palette.AddChild(button);
    }

    private void RevealTile(string id)
    {
        NativeTile[] filtered = FilteredTiles();
        int index = Array.FindIndex(filtered, tile => tile.Id == id);
        if (index < 0 && _tileFilter.Text.Length > 0)
        {
            _tileFilter.Clear();
            index = Array.FindIndex(FilteredTiles(), tile => tile.Id == id);
        }
        if (index < 0)
        {
            ShowPalettePage(0);
            return;
        }
        _selectedTile = id;
        if (index / TilesPerPage != _palettePage || !_tileButtons.ContainsKey(id))
            ShowPalettePage(index / TilesPerPage);
        MarkTileSelection(id);
        UpdateCommands();
        if (_tileButtons.TryGetValue(id, out Button? button))
            Callable.From(() =>
            {
                if (IsInstanceValid(button) && button.IsInsideTree())
                    _paletteScroll.EnsureControlVisible(button);
            }).CallDeferred();
    }

    private void SelectTile(string? tile)
    {
        MarkTileSelection(tile);
        SetTarget(PaintTarget.Tiles);
    }

    private void MarkTileSelection(string? tile)
    {
        _selectedTile = tile;
        foreach ((string id, Button button) in _tileButtons)
            button.SetPressedNoSignal(id == tile);
        _erase.SetPressedNoSignal(tile is null);
    }

    private void UpdatePaletteControls(bool native)
    {
        var legacy = _legacyMap;
        bool tiles = legacy is not null || _target == PaintTarget.Tiles;
        bool browse = tiles && _paletteTiles is not null;
        _brushTargets.Visible = native;
        _initializeProject.Visible = legacy is not null;
        _initializeProject.Disabled = !browse;
        _tileFilter.Visible = _paletteNavigation.Visible = _paletteScroll.Visible = browse;
        _erase.Visible = native && browse;
        _terrainPicker.Visible = native && _target == PaintTarget.Terrain;
        _heightPicker.Visible = native && _target == PaintTarget.Elevation;
        _paletteTitle.Text = legacy is not null ? Tr("Tileset · {0}").FormatWith(legacy.AtlasName) : _target switch
        {
            PaintTarget.Tiles => Tileset()?.Id ?? Tr("Tileset"),
            PaintTarget.Terrain => Tr("Terrain brush"),
            _ => Tr("Elevation brush")
        };
        bool hiddenLayer = _activeLayer is not null && _hiddenLayers.Contains(_activeLayer);
        _paletteNote.Text = legacy is not null ? LegacyPaletteNote() : _target switch
        {
            PaintTarget.Tiles when hiddenLayer => Tr("Show the active layer to paint it."),
            PaintTarget.Tiles => _selectedTile ?? Tr("Erase tile"),
            PaintTarget.Terrain when _terrainPicker.GetSelectedId() == (int)NativeTerrain.BridgeDeck =>
                Tr("Bridge deck requires elevation 3."),
            PaintTarget.Terrain => Tr("Changes movement and collision."),
            _ => Tr("Changes elevation at the selected cells.")
        };
        _paletteNote.TooltipText = _paletteNote.Text;
    }

    private string LegacyPaletteNote() => _paletteTiles is null ? Tr("The integrated palette is unavailable.") :
        _selectedTile ?? Tr("Select a tile or click a map cell.");
}
