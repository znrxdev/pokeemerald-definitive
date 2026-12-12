using Godot;
using System.Globalization;

public partial class TraversalHost
{
    private const int LocationTitleDuration008 = 132;
    private Control? _locationTitle008;
    private SourceBitmapFont066? _locationFont008;
    private string? _locationTitleMap008, _locationTitleText008;
    private long _locationTitleStart008;
    private int _locationTitleAge008;

    private void UpdateLocationTitle008()
    {
        var state = _session.Snapshot;
        bool warping = _session.WarpSnapshot.InputLocked || state.Phase == "Transition";
        bool clear = !warping && !_productPause && _session.Events?.IsActive != true
            && !_battleVisual003.Busy && CurrentBattleSnapshot() is null && _session.Truck?.Snapshot.InputLocked != true;
        if (clear && state.Map != _locationTitleMap008)
        {
            _locationTitleMap008 = state.Map;
            string? sourceName = _session.SourceLocationName008();
            _locationTitleText008 = sourceName is null ? null
                : CultureInfo.InvariantCulture.TextInfo.ToTitleCase(sourceName.ToLowerInvariant());
            _locationTitleStart008 = state.Tick;
        }
        _locationTitleAge008 = (int)Math.Clamp(state.Tick - _locationTitleStart008, 0, LocationTitleDuration008);
        bool visible = clear && state.Map == _locationTitleMap008 && _locationTitleText008 is not null
            && _locationTitleAge008 < LocationTitleDuration008;
        if (!visible)
        {
            _locationTitle008?.Hide();
            return;
        }
        if (_locationTitle008 is null)
        {
            var layer = new CanvasLayer { Layer = 91 };
            _viewport.AddChild(layer);
            _locationTitle008 = new() { MouseFilter = MouseFilterEnum.Ignore, TextureFilter = TextureFilterEnum.Nearest };
            layer.AddChild(_locationTitle008);
            _locationFont008 = new();
            _locationTitle008.Draw += DrawLocationTitle008;
        }
        _locationTitle008.Show();
        _locationTitle008.QueueRedraw();
    }

    private void DrawLocationTitle008()
    {
        int age = _locationTitleAge008;
        float opacity = Math.Clamp(Math.Min(age / 14f, (LocationTitleDuration008 - age) / 20f), 0, 1);
        string title = _locationTitleText008!;
        int x = (240 - _locationFont008!.Measure(title)) / 2;
        int y = 33 + (int)Math.Round(4 * (1 - opacity));
        _locationTitle008!.Modulate = new Color(1, 1, 1, opacity);
        _locationFont008.Draw(_locationTitle008, title, x, y, light:true);
    }
}
