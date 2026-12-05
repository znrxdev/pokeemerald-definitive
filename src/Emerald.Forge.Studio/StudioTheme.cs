using Godot;

namespace Emerald.Forge.Studio;

internal static class StudioTheme
{
    public static readonly Color Page = new("111720");
    public static readonly Color Panel = new("1b2531");
    public static readonly Color Bar = new("161f2b");
    public static readonly Color Line = new("324151");
    public static readonly Color Text = new("e4edf3");
    public static readonly Color Muted = new("9eafbf");
    public static readonly Color Accent = new("88e4bd");
    public static readonly Color Error = new("f6aa9f");

    public static Theme Create()
    {
        var theme = new Theme { DefaultFontSize = 14 };
        theme.SetColor("font_color", "Label", Text);
        foreach (string control in new[] { "Button", "OptionButton", "CheckButton", "LineEdit", "ItemList", "PopupMenu" })
        {
            theme.SetColor("font_color", control, Text);
            theme.SetColor("font_hover_color", control, Colors.White);
            theme.SetColor("font_pressed_color", control, Accent);
            theme.SetColor("font_selected_color", control, Accent);
            theme.SetColor("font_disabled_color", control, new Color("68798d"));
        }

        foreach (string type in new[] { "Button", "OptionButton" })
        {
            theme.SetStylebox("normal", type, Surface(new Color("23303e"), Line, 5, 10, 5));
            theme.SetStylebox("hover", type, Surface(new Color("2e414f"), new Color("4b6172"), 5, 10, 5));
            theme.SetStylebox("pressed", type, Surface(new Color("234337"), new Color("457a61"), 5, 10, 5));
            theme.SetStylebox("disabled", type, Surface(new Color("202a36"), new Color("293543"), 5, 10, 5));
            theme.SetStylebox("focus", type, Surface(Colors.Transparent, Accent, 5, 10, 5));
        }

        theme.SetStylebox("normal", "LineEdit", Surface(Page, Line, 5, 10, 6));
        theme.SetStylebox("focus", "LineEdit", Surface(Colors.Transparent, Accent, 5, 10, 6));
        theme.SetColor("font_placeholder_color", "LineEdit", Muted);
        theme.SetColor("caret_color", "LineEdit", Accent);
        theme.SetStylebox("panel", "ItemList", new StyleBoxEmpty());
        theme.SetStylebox("selected", "ItemList", Surface(new Color("25463d"), new Color("426d5b"), 5, 10, 6));
        theme.SetStylebox("selected_focus", "ItemList", Surface(new Color("294e43"), new Color("5b9376"), 5, 10, 6));
        theme.SetStylebox("hovered", "ItemList", Surface(new Color("283744"), Colors.Transparent, 5, 10, 6));
        theme.SetConstant("v_separation", "ItemList", 9);
        theme.SetStylebox("panel", "PopupMenu", Surface(Panel, Line, 5, 5, 5));
        theme.SetStylebox("hover", "PopupMenu", Surface(new Color("294e43"), Colors.Transparent, 4, 5, 4));
        theme.SetColor("default_color", "RichTextLabel", Text);
        return theme;
    }

    public static StyleBoxFlat Surface(Color background, Color border, int radius = 0, int horizontal = 0, int vertical = 0)
    {
        var box = new StyleBoxFlat
        {
            BgColor = background,
            BorderColor = border,
            ContentMarginLeft = horizontal,
            ContentMarginRight = horizontal,
            ContentMarginTop = vertical,
            ContentMarginBottom = vertical
        };
        box.SetBorderWidthAll(border.A > 0 ? 1 : 0);
        box.SetCornerRadiusAll(radius);
        return box;
    }
}
