using Godot;
using System.Globalization;

public partial class TraversalHost
{
    private const int LocationTitleDuration = 132;
    private Control? _locationTitle;
    private SourceBitmapFont? _locationFont;
    private string? _locationTitleMap, _locationTitleText;
    private long _locationTitleStart;
    private int _locationTitleAge;

    private void UpdateLocationTitle()
    {
        var state = _session.Snapshot;
        bool warping = _session.WarpSnapshot.InputLocked || state.Phase == "Transition";
        bool clear = !warping && !_productPause && _session.Events?.IsActive != true
            && !_battleVisual.Busy && CurrentBattleSnapshot() is null && _session.Truck?.Snapshot.InputLocked != true;
        if (clear && state.Map != _locationTitleMap)
        {
            _locationTitleMap = state.Map;
            string? sourceName = _session.SourceLocationName();
            _locationTitleText = sourceName is null ? null
                : CultureInfo.InvariantCulture.TextInfo.ToTitleCase(sourceName.ToLowerInvariant());
            _locationTitleStart = state.Tick;
        }
        _locationTitleAge = (int)Math.Clamp(state.Tick - _locationTitleStart, 0, LocationTitleDuration);
        bool visible = clear && state.Map == _locationTitleMap && _locationTitleText is not null
            && _locationTitleAge < LocationTitleDuration;
        if (!visible)
        {
            _locationTitle?.Hide();
            return;
        }
        if (_locationTitle is null)
        {
            var layer = new CanvasLayer { Layer = 91 };
            _viewport.AddChild(layer);
            _locationTitle = new() { MouseFilter = MouseFilterEnum.Ignore, TextureFilter = TextureFilterEnum.Nearest };
            layer.AddChild(_locationTitle);
            _locationFont = new();
            _locationTitle.Draw += DrawLocationTitle;
        }
        _locationTitle.Show();
        _locationTitle.QueueRedraw();
    }

    private void DrawLocationTitle()
    {
        int age = _locationTitleAge;
        float opacity = Math.Clamp(Math.Min(age / 14f, (LocationTitleDuration - age) / 20f), 0, 1);
        string title = _locationTitleText!;
        int x = (240 - _locationFont!.Measure(title)) / 2;
        int y = 33 + (int)Math.Round(4 * (1 - opacity));
        _locationTitle!.Modulate = new Color(1, 1, 1, opacity);
        _locationFont.Draw(_locationTitle, title, x, y, light:true);
    }
}
