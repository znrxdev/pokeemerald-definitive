using Emerald.Application;
using Godot;
using System.Globalization;

internal sealed record DeveloperMenuEntry(string Label, string Details, Action? Activate, string? SearchTerms = null);

public partial class DeveloperMenuPanel : ColorRect
{
    private Label _title = null!, _details = null!, _status = null!;
    private ItemList _list = null!;
    private LineEdit _search = null!, _number = null!;
    private Button _confirm = null!;
    private IReadOnlyList<DeveloperMenuEntry> _entries = [], _visibleEntries = [];
    private readonly Dictionary<string, string> _selectionByPage = [];
    private readonly Dictionary<string, string> _queryByPage = [];
    private Action? _back;
    private string _emptyDetails = "";
    private (int Min, int Max, Action<int> Apply)? _numberInput;

    internal int EntryCount => _visibleEntries.Count;
    internal string? SelectedLabel => _list.GetSelectedItems() is [int index] ? _visibleEntries[index].Label : null;
    internal bool AcceptingText => _search.HasFocus() || _number.HasFocus();
    internal string PageTitle => _title.Text;
    internal Action? PlaySelect { get; set; }
    internal static Color DimColor => new(0.025f, 0.06f, 0.07f, 0.58f);

    public override void _Ready()
    {
        Color = DimColor;
        MouseFilter = MouseFilterEnum.Stop;
        ZIndex = 100;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(center);
        var panel = new PanelContainer();
        panel.AddThemeStyleboxOverride("panel", ModalStyle());
        center.AddChild(panel);
        var layout = new VBoxContainer { CustomMinimumSize = new(410, 0) };
        layout.AddThemeConstantOverride("separation", 8);
        panel.AddChild(layout);
        _title = new();
        _title.AddThemeFontSizeOverride("font_size", 24);
        _title.AddThemeColorOverride("font_color", new("234744"));
        layout.AddChild(_title);
        _search = CreateInput(DeveloperText.SearchPlaceholder);
        _search.TextChanged += _ => RebuildEntries(SelectedLabel);
        layout.AddChild(_search);
        _number = CreateInput(DeveloperText.NumberPlaceholder);
        _number.TextSubmitted += _ => ActivateSelection();
        layout.AddChild(_number);
        _list = new() { FocusMode = FocusModeEnum.None };
        _list.AddThemeFontSizeOverride("font_size", 17);
        _list.AddThemeColorOverride("font_color", new("243a39"));
        _list.AddThemeColorOverride("font_selected_color", new("fffdf2"));
        _list.AddThemeColorOverride("guide_color", new("e0e5d9"));
        _list.AddThemeConstantOverride("v_separation", 5);
        _list.AddThemeStyleboxOverride("panel", BoxStyle("f1f1e5", "c6d7cb", 8, 1));
        _list.AddThemeStyleboxOverride("hovered", BoxStyle("e4ece0", "e4ece0", 0, 0));
        _list.AddThemeStyleboxOverride("selected", BoxStyle("326660", "234744", 0, 1));
        _list.AddThemeStyleboxOverride("selected_focus", BoxStyle("326660", "234744", 0, 1));
        _list.ItemSelected += _ => { PlaySelect?.Invoke(); RefreshDetails(); };
        _list.ItemActivated += _ => ActivateSelection();
        layout.AddChild(_list);
        _details = new() { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new(0, 41) };
        _details.AddThemeColorOverride("font_color", new("3d5651"));
        layout.AddChild(_details);
        _status = new() { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new(0, 22) };
        _status.AddThemeColorOverride("font_color", new("6a451b"));
        layout.AddChild(_status);
        var buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
        var back = CreateButton(DeveloperText.Back);
        _confirm = CreateButton(DeveloperText.Select);
        back.Pressed += Back;
        _confirm.Pressed += ActivateSelection;
        buttons.AddChild(back);
        buttons.AddChild(_confirm);
        layout.AddChild(buttons);
        Hide();
    }

    internal static StyleBoxFlat ModalStyle() => new()
    {
        BgColor = new("f7f3e7"), BorderColor = new("3d6f69"),
        BorderWidthLeft = 3, BorderWidthRight = 3, BorderWidthTop = 3, BorderWidthBottom = 3,
        CornerRadiusTopLeft = 6, CornerRadiusTopRight = 6,
        CornerRadiusBottomLeft = 6, CornerRadiusBottomRight = 6,
        ContentMarginLeft = 20, ContentMarginRight = 20, ContentMarginTop = 14, ContentMarginBottom = 14,
        ShadowColor = new(0, 0, 0, 0.24f), ShadowSize = 6, ShadowOffset = new(0, 3)
    };

    internal static Button CreateButton(string label, bool keyboardFocus = false)
    {
        var button = new Button { Text = label, FocusMode = keyboardFocus ? FocusModeEnum.All : FocusModeEnum.None };
        button.AddThemeStyleboxOverride("normal", BoxStyle("e0eade", "8ea9a1", 7, 1));
        button.AddThemeStyleboxOverride("hover", BoxStyle("c6ded3", "658881", 7, 1));
        button.AddThemeStyleboxOverride("pressed", BoxStyle("bacdc1", "52756e", 7, 1));
        foreach (string state in new[] { "font_color", "font_hover_color", "font_pressed_color" })
            button.AddThemeColorOverride(state, new("213f3c"));
        return button;
    }

    private static LineEdit CreateInput(string placeholder)
    {
        var input = new LineEdit { PlaceholderText = placeholder, Visible = false, MaxLength = 64 };
        input.AddThemeStyleboxOverride("normal", BoxStyle("fffdf4", "8ea9a1", 8, 1));
        input.AddThemeStyleboxOverride("focus", BoxStyle("fffdf4", "326660", 8, 2));
        input.AddThemeColorOverride("font_color", new("243a39"));
        input.AddThemeColorOverride("font_placeholder_color", new("5c746e"));
        input.AddThemeColorOverride("caret_color", new("234744"));
        input.AddThemeColorOverride("selection_color", new("326660"));
        return input;
    }

    internal static StyleBoxFlat BoxStyle(string background, string border, float margin, int borderWidth) => new()
    {
        BgColor = new(background), BorderColor = new(border), BorderWidthLeft = borderWidth,
        BorderWidthRight = borderWidth, BorderWidthTop = borderWidth, BorderWidthBottom = borderWidth,
        CornerRadiusTopLeft = 3, CornerRadiusTopRight = 3, CornerRadiusBottomLeft = 3, CornerRadiusBottomRight = 3,
        ContentMarginLeft = margin, ContentMarginRight = margin,
        ContentMarginTop = margin * 0.5f, ContentMarginBottom = margin * 0.5f
    };

    internal void ShowEntries(string title, IReadOnlyList<DeveloperMenuEntry> entries, Action back, string emptyDetails = "",
        bool rememberSelection = true, bool filterable = false)
    {
        RememberCurrentSelection();
        ReleaseTextFocus();
        _numberInput = null;
        _number.Hide();
        _list.Show();
        _search.Text = filterable && rememberSelection ? _queryByPage.GetValueOrDefault(title, "") : "";
        _search.Visible = filterable;
        _title.Text = title;
        _entries = entries;
        _back = back;
        _emptyDetails = emptyDetails;
        _confirm.Text = DeveloperText.Select;
        RebuildEntries(rememberSelection ? _selectionByPage.GetValueOrDefault(title) : null);
        Status("");
        Show();
    }

    private void RebuildEntries(string? selectedLabel)
    {
        string query = _search.Text.Trim();
        _visibleEntries = query.Length == 0 ? _entries : _entries.Where(entry =>
            entry.Label.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            entry.SearchTerms?.Contains(query, StringComparison.OrdinalIgnoreCase) == true).ToArray();
        _list.CustomMinimumSize = new(0, Math.Clamp(_visibleEntries.Count, 2, 9) * 29 + 10);
        _list.Clear();
        foreach (var entry in _visibleEntries)
        {
            int index = _list.AddItem(entry.Label);
            if (entry.Activate is null) _list.SetItemCustomFgColor(index, new("697975"));
        }
        if (_visibleEntries.Count > 0)
        {
            int index = selectedLabel is null ? 0 : _visibleEntries.ToList().FindIndex(entry => entry.Label == selectedLabel);
            _list.Select(Math.Max(0, index));
            _list.EnsureCurrentIsVisible();
        }
        _confirm.Disabled = _visibleEntries.Count == 0;
        RefreshDetails();
    }

    internal void ShowNumber(string title, string prompt, int value, int min, int max, Action<int> apply, Action back)
    {
        if (min > max) throw new ArgumentException("Invalid developer value range.");
        RememberCurrentSelection();
        ReleaseTextFocus();
        _numberInput = (min, max, apply);
        _title.Text = title;
        _back = back;
        _details.Text = prompt;
        _search.Hide();
        _list.Hide();
        _number.Text = Math.Clamp(value, min, max).ToString(CultureInfo.InvariantCulture);
        _number.Show();
        _confirm.Text = DeveloperText.Submit;
        _confirm.Disabled = false;
        Status("");
        Show();
        _number.GrabFocus();
        _number.SelectAll();
    }

    internal void Close()
    {
        RememberCurrentSelection();
        ReleaseTextFocus();
        Hide();
    }

    internal void Status(string text) => _status.Text = text;

    internal bool HandleKey(InputEventKey key, Key physical, GameAction001? action)
    {
        if (AcceptingText)
        {
            if (!key.Pressed) return false;
            if (physical == Key.Escape)
            {
                if (_numberInput is not null) Back();
                else _search.ReleaseFocus();
                return true;
            }
            if (_search.HasFocus() && physical is Key.Up or Key.Down or Key.Enter or Key.KpEnter)
            {
                _search.ReleaseFocus();
                if (physical is Key.Up or Key.Down)
                    Handle(physical == Key.Up ? GameAction001.Up : GameAction001.Down);
                return true;
            }
            return false;
        }
        if (key.Pressed && !key.Echo && _search.Visible && physical == Key.Slash)
        {
            _search.GrabFocus();
            _search.SelectAll();
            return true;
        }
        if (key.Pressed && (!key.Echo || action is GameAction001.Up or GameAction001.Down))
            Handle(action);
        return true;
    }

    internal void Handle(GameAction001? action)
    {
        if (action == GameAction001.B) { Back(); return; }
        if (action is GameAction001.A or GameAction001.Start) { ActivateSelection(); return; }
        if (_numberInput is not null || _visibleEntries.Count == 0 || action is not (GameAction001.Up or GameAction001.Down)) return;
        int current = _list.GetSelectedItems().FirstOrDefault();
        int next = (current + (action == GameAction001.Up ? -1 : 1) + _visibleEntries.Count) % _visibleEntries.Count;
        _list.Select(next);
        _list.EnsureCurrentIsVisible();
        PlaySelect?.Invoke();
        RefreshDetails();
    }

    private void RememberCurrentSelection()
    {
        if (_numberInput is null && SelectedLabel is { } label) _selectionByPage[_title.Text] = label;
        if (_numberInput is null && _search.Visible) _queryByPage[_title.Text] = _search.Text;
    }

    private void ReleaseTextFocus()
    {
        if (_search.HasFocus()) _search.ReleaseFocus();
        if (_number.HasFocus()) _number.ReleaseFocus();
    }

    private void Back()
    {
        PlaySelect?.Invoke();
        _back?.Invoke();
    }

    private void RefreshDetails()
    {
        var entry = _list.GetSelectedItems() is [int index] ? _visibleEntries[index] : null;
        _details.Text = entry?.Details ?? (_search.Text.Length > 0 ? DeveloperText.NoSearchMatches : _emptyDetails);
        _confirm.Disabled = entry?.Activate is null;
    }

    private void ActivateSelection()
    {
        try
        {
            if (_numberInput is { } input)
            {
                if (!int.TryParse(_number.Text, NumberStyles.None, CultureInfo.InvariantCulture, out int value) ||
                    value < input.Min || value > input.Max)
                {
                    Status(DeveloperText.NumberRange(input.Min, input.Max));
                    return;
                }
                PlaySelect?.Invoke();
                input.Apply(value);
            }
            else if (_list.GetSelectedItems() is [int index])
            {
                var entry = _visibleEntries[index];
                if (entry.Activate is null) { Status(entry.Details); return; }
                PlaySelect?.Invoke();
                entry.Activate.Invoke();
            }
        }
        catch (Exception error) when (error is InvalidOperationException or InvalidDataException or NotSupportedException or IOException or ArgumentException)
        { Status(error.Message); }
    }
}
