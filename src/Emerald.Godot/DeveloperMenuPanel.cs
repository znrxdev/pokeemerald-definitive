using Emerald.Application;
using Godot;

internal sealed record DeveloperMenuEntry(string Label, string Details, Action Activate);

public partial class DeveloperMenuPanel : ColorRect
{
    private Label _title = null!, _details = null!, _status = null!;
    private ItemList _list = null!;
    private IReadOnlyList<DeveloperMenuEntry> _entries = [];
    private Action? _back;

    public override void _Ready()
    {
        Color = new(0.035f, 0.08f, 0.09f, 0.78f);
        MouseFilter = MouseFilterEnum.Stop;
        ZIndex = 100;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(center);
        var panel = new PanelContainer();
        panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new("18353a"), BorderColor = new("55978b"),
            BorderWidthTop = 4, CornerRadiusTopLeft = 10, CornerRadiusTopRight = 10,
            CornerRadiusBottomLeft = 10, CornerRadiusBottomRight = 10,
            ContentMarginLeft = 26, ContentMarginRight = 26, ContentMarginTop = 20, ContentMarginBottom = 20
        });
        center.AddChild(panel);
        var layout = new VBoxContainer { CustomMinimumSize = new(460, 0) };
        layout.AddThemeConstantOverride("separation", 12);
        panel.AddChild(layout);
        _title = new();
        _title.AddThemeFontSizeOverride("font_size", 26);
        layout.AddChild(_title);
        _list = new() { CustomMinimumSize = new(0, 258), FocusMode = FocusModeEnum.None };
        _list.AddThemeFontSizeOverride("font_size", 19);
        _list.AddThemeConstantOverride("v_separation", 8);
        _list.ItemSelected += _ => RefreshDetails();
        _list.ItemActivated += _ => ActivateSelection();
        layout.AddChild(_list);
        _details = new() { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new(0, 46) };
        _details.AddThemeColorOverride("font_color", new("d4e6df"));
        layout.AddChild(_details);
        _status = new() { AutowrapMode = TextServer.AutowrapMode.WordSmart, Visible = false };
        _status.AddThemeColorOverride("font_color", new("ffe399"));
        layout.AddChild(_status);
        var buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
        var back = new Button { Text = "Volver", FocusMode = FocusModeEnum.None };
        var confirm = new Button { Text = "Elegir", FocusMode = FocusModeEnum.None };
        back.Pressed += () => _back?.Invoke();
        confirm.Pressed += ActivateSelection;
        buttons.AddChild(back);
        buttons.AddChild(confirm);
        layout.AddChild(buttons);
        Hide();
    }

    internal void ShowEntries(string title, IReadOnlyList<DeveloperMenuEntry> entries, Action back)
    {
        _title.Text = title;
        _entries = entries;
        _back = back;
        _list.Clear();
        foreach (var entry in entries) _list.AddItem(entry.Label);
        if (entries.Count > 0) _list.Select(0);
        RefreshDetails();
        Status("");
        Show();
    }

    internal void Status(string text)
    {
        _status.Text = text;
        _status.Visible = text.Length > 0;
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

    private void RefreshDetails() => _details.Text = _list.GetSelectedItems() is [int index] ? _entries[index].Details : "";

    private void ActivateSelection()
    {
        if (_list.GetSelectedItems() is not [int index]) return;
        try { _entries[index].Activate(); }
        catch (Exception error) when (error is InvalidOperationException or InvalidDataException or NotSupportedException or IOException or ArgumentException)
        { Status(error.Message); }
    }
}
