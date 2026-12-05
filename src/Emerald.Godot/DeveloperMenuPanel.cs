using Emerald.Application;
using Godot;

internal sealed record DeveloperMenuEntry(string Label, string Details, Action Activate);

public partial class DeveloperMenuPanel : ColorRect
{
    private Label _title = null!, _details = null!, _status = null!;
    private ItemList _list = null!;
    private IReadOnlyList<DeveloperMenuEntry> _entries = [];
    private Action? _back;
    private string _emptyDetails = "";

    internal int EntryCount => _entries.Count;
    internal string? SelectedLabel => _list.GetSelectedItems() is [int index] ? _entries[index].Label : null;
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
        _list.ItemSelected += _ => RefreshDetails();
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
        var confirm = CreateButton(DeveloperText.Select);
        back.Pressed += () => _back?.Invoke();
        confirm.Pressed += ActivateSelection;
        buttons.AddChild(back);
        buttons.AddChild(confirm);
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

    internal static StyleBoxFlat BoxStyle(string background, string border, float margin, int borderWidth) => new()
    {
        BgColor = new(background), BorderColor = new(border), BorderWidthLeft = borderWidth,
        BorderWidthRight = borderWidth, BorderWidthTop = borderWidth, BorderWidthBottom = borderWidth,
        CornerRadiusTopLeft = 3, CornerRadiusTopRight = 3, CornerRadiusBottomLeft = 3, CornerRadiusBottomRight = 3,
        ContentMarginLeft = margin, ContentMarginRight = margin,
        ContentMarginTop = margin * 0.5f, ContentMarginBottom = margin * 0.5f
    };

    internal void ShowEntries(string title, IReadOnlyList<DeveloperMenuEntry> entries, Action back, string emptyDetails = "",
        bool rememberSelection = true)
    {
        string? previous = rememberSelection && _title.Text == title ? SelectedLabel : null;
        _title.Text = title;
        _entries = entries;
        _back = back;
        _emptyDetails = emptyDetails;
        _list.CustomMinimumSize = new(0, Math.Clamp(entries.Count, 2, 8) * 29 + 10);
        _list.Clear();
        foreach (var entry in entries) _list.AddItem(entry.Label);
        if (entries.Count > 0)
        {
            int index = previous is null ? 0 : Array.FindIndex(entries.ToArray(), entry => entry.Label == previous);
            _list.Select(Math.Max(0, index));
            _list.EnsureCurrentIsVisible();
        }
        RefreshDetails();
        Status("");
        Show();
    }

    internal void Status(string text)
    {
        _status.Text = text;
    }

    internal void Handle(GameAction001? action)
    {
        if (action == GameAction001.B) { _back?.Invoke(); return; }
        if (action is GameAction001.A or GameAction001.Start) { ActivateSelection(); return; }
        if (_entries.Count == 0 || action is not (GameAction001.Up or GameAction001.Down)) return;
        int current = _list.GetSelectedItems().FirstOrDefault();
        int next = (current + (action == GameAction001.Up ? -1 : 1) + _entries.Count) % _entries.Count;
        _list.Select(next);
        _list.EnsureCurrentIsVisible();
        RefreshDetails();
    }

    private void RefreshDetails() => _details.Text = _list.GetSelectedItems() is [int index] ? _entries[index].Details : _emptyDetails;

    private void ActivateSelection()
    {
        if (_list.GetSelectedItems() is not [int index]) return;
        try { _entries[index].Activate(); }
        catch (Exception error) when (error is InvalidOperationException or InvalidDataException or NotSupportedException or IOException or ArgumentException)
        { Status(error.Message); }
    }
}
