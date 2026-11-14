using Godot;

/// <summary>Owner-requested FPS display across the frontend and gameplay scenes.</summary>
public partial class PerformanceOverlay102 : CanvasLayer
{
    private Label _label = null!;
    private double _elapsed;

    public override void _Ready()
    {
        Layer = 1024;
        var bounds = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        AddChild(bounds);
        bounds.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _label = new Label
        {
            Text = "FPS —",
            MouseFilter = Control.MouseFilterEnum.Ignore,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        bounds.AddChild(_label);
        _label.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
        _label.OffsetLeft = -96;
        _label.OffsetRight = -8;
        _label.OffsetTop = 6;
        _label.OffsetBottom = 28;
        _label.AddThemeFontSizeOverride("font_size", 16);
        _label.AddThemeColorOverride("font_color", Colors.White);
        _label.AddThemeColorOverride("font_outline_color", Colors.Black);
        _label.AddThemeConstantOverride("outline_size", 4);
    }

    public override void _Process(double delta)
    {
        _elapsed += delta;
        if (_elapsed < 0.25) return;
        _elapsed = 0;
        _label.Text = $"FPS {Engine.GetFramesPerSecond():0}";
    }
}
