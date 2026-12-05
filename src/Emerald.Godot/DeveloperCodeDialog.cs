using System.Text.Json;
using Emerald.Application;
using Godot;

public partial class DeveloperCodeDialog : ColorRect
{
    private LineEdit _input = null!;
    private Label _feedback = null!;
    private FrontendPreferencesStore001 _preferences = null!;
    private Action _unlocked = null!;

    public override void _Ready()
    {
        Color = DeveloperMenuPanel.DimColor;
        MouseFilter = MouseFilterEnum.Stop;
        ZIndex = 105;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(center);
        var panel = new PanelContainer();
        panel.AddThemeStyleboxOverride("panel", DeveloperMenuPanel.ModalStyle());
        center.AddChild(panel);
        var rows = new VBoxContainer { CustomMinimumSize = new(410, 0) };
        rows.AddThemeConstantOverride("separation", 8);
        panel.AddChild(rows);

        var title = new Label { Text = DeveloperText.EnterCode };
        title.AddThemeFontSizeOverride("font_size", 24);
        title.AddThemeColorOverride("font_color", new("234744"));
        rows.AddChild(title);
        var prompt = new Label { Text = DeveloperText.EnterCodePrompt };
        prompt.AddThemeColorOverride("font_color", new("3d5651"));
        rows.AddChild(prompt);

        _input = new()
        {
            Name = "DeveloperCodeInput",
            PlaceholderText = DeveloperText.CodePlaceholder,
            MaxLength = 32,
            CustomMinimumSize = new(0, 38)
        };
        _input.AddThemeFontSizeOverride("font_size", 20);
        _input.AddThemeColorOverride("font_color", new("243a39"));
        _input.AddThemeColorOverride("font_placeholder_color", new("596e64"));
        _input.AddThemeColorOverride("font_selected_color", new("fffdf2"));
        _input.AddThemeColorOverride("selection_color", new("326660"));
        _input.AddThemeColorOverride("caret_color", new("243a39"));
        _input.AddThemeStyleboxOverride("normal", DeveloperMenuPanel.BoxStyle("fefcf3", "8ea9a1", 8, 1));
        var inputFocus = DeveloperMenuPanel.BoxStyle("fefcf3", "326660", 8, 2);
        inputFocus.DrawCenter = false;
        _input.AddThemeStyleboxOverride("focus", inputFocus);
        _input.TextSubmitted += Submit;
        _input.TextChanged += _ => _feedback.Text = "";
        rows.AddChild(_input);
        _feedback = new Label { Name = "DeveloperCodeFeedback" };
        _feedback.AddThemeColorOverride("font_color", new("8d382e"));
        rows.AddChild(_feedback);

        var buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
        var cancel = DeveloperMenuPanel.CreateButton(DeveloperText.Cancel, keyboardFocus: true);
        var submit = DeveloperMenuPanel.CreateButton(DeveloperText.Submit, keyboardFocus: true);
        cancel.Pressed += Close;
        submit.Pressed += () => Submit(_input.Text);
        buttons.AddChild(cancel);
        buttons.AddChild(submit);
        rows.AddChild(buttons);
        Hide();
    }

    internal void Open(FrontendPreferencesStore001 preferences, Action unlocked)
    {
        _preferences = preferences;
        _unlocked = unlocked;
        _input.Clear();
        _feedback.Text = "";
        Show();
        _input.GrabFocus();
    }

    internal void HandleEscape(InputEventKey key)
    {
        Key physical = key.PhysicalKeycode != Key.None ? key.PhysicalKeycode : key.Keycode;
        if (physical != Key.Escape) return;
        GetViewport().SetInputAsHandled();
        if (key.Pressed && !key.Echo) Close();
    }

    private void Submit(string code)
    {
        try
        {
            if (!_preferences.TryUnlockDeveloperMode(code))
            {
                _feedback.Text = DeveloperText.InvalidCode;
                _input.GrabFocus();
                return;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException
            or InvalidDataException or NotSupportedException)
        {
            _feedback.Text = DeveloperText.CodeSaveFailed;
            _input.GrabFocus();
            GD.Print("DEV_CODE_SAVE_FAILED " + ex.Message);
            return;
        }

        Close();
        _unlocked();
    }

    private void Close()
    {
        Hide();
        _input.Clear();
    }
}
