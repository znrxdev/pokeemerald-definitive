namespace Emerald.Application;

public sealed record PokedexAreaGlowView002(int Tick, int GlowAlpha, int MapAlpha, bool MarkersVisible, bool MarkerPhase);

/// <summary>pokedex_area_screen.c StartAreaGlow/DoAreaGlow on the shared UI clock.</summary>
public sealed class SourcePokedexAreaGlow002
{
    private readonly bool _hasAreas, _hasMarkers;
    private bool _markerPhase, _markersVisible;
    private int _markerTimer, _glowTimer, _lo, _hi = 64, _flash = 1, _tick;
    private int _glowAlpha, _mapAlpha = 16;
    public PokedexAreaGlowView002 Snapshot => new(_tick, _glowAlpha, _mapAlpha, _markersVisible, _markerPhase);

    public SourcePokedexAreaGlow002(bool hasAreas, bool hasMarkers)
    {
        _hasAreas = hasAreas;
        _hasMarkers = hasMarkers;
        _markerPhase = hasMarkers && !hasAreas;
        Tick(); // StartAreaGlow calls DoAreaGlow before showing the screen.
    }

    public void Tick()
    {
        _tick++;
        if (!_markerPhase)
        {
            _glowTimer++;
            if ((_glowTimer & 1) != 0) _lo = (_lo + 4) & 127;
            else _hi = (_hi + 4) & 127;
            _glowAlpha = CaptureVisual006.Sin(_lo, 256) >> 4;
            _mapAlpha = CaptureVisual006.Sin(_hi, 256) >> 4;
            if (_glowTimer == 64)
            {
                _glowTimer = 0;
                if (_hasMarkers) _markerPhase = true;
            }
            return;
        }
        if (++_markerTimer <= 12) return;
        _markerTimer = 0;
        _markersVisible = (++_flash & 1) == 0;
        if (_flash <= 4) return;
        _flash = 1;
        if (_hasAreas) _markerPhase = false;
    }
}
