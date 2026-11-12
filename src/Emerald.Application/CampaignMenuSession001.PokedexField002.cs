namespace Emerald.Application;

public enum PokedexFieldPhase002 { FieldOut, LoadingDex, DexIn, RestoringField, FieldIn }
public sealed record PokedexFieldTransitionView002(PokedexFieldPhase002 Phase, int Tick, int BackgroundFade,
    int SpriteFade, bool NaturalLight, bool ReduceMusic);

public sealed partial class CampaignMenuSession001
{
    internal Func<bool>? PokedexNaturalLight002 { get; init; }
    internal Func<Emerald.Core.PokedexHabitatMarker002>? PokedexPlayerMarker002 { get; init; }
    private PokedexFieldPhase002? _pokedexFieldPhase002;
    private SourcePaletteFade005? _pokedexFieldFade002;
    private int _pokedexFieldTick002, _pokedexFieldLoadStart002;
    private bool _pokedexNaturalLight002;
    private PokedexFieldTransitionView002? PokedexFieldTransition002 => _pokedexFieldPhase002 is { } phase
        ? new(phase, _pokedexFieldTick002, _pokedexFieldFade002?.Background ?? 16,
            _pokedexFieldFade002?.Sprites ?? 16, _pokedexNaturalLight002,
            phase == PokedexFieldPhase002.DexIn ||
            phase == PokedexFieldPhase002.LoadingDex && _pokedexFieldTick002 - _pokedexFieldLoadStart002 >= 4) : null;

    private void BeginPokedexFieldEntry002()
    {
        _pokedexNaturalLight002 = PokedexNaturalLight002?.Invoke() == true;
        _pokedexFieldPhase002 = PokedexFieldPhase002.FieldOut;
        _pokedexFieldTick002 = 1;
        _pokedexFieldFade002 = new(0, 16, simultaneous: true);
        _pokedexFieldFade002.Tick();
        _revision++;
    }

    private void BeginPokedexFieldReturn002()
    {
        Set("Pause");
        _selected = Array.IndexOf(Entries, PokedexEntry002);
        _pokedexFieldPhase002 = PokedexFieldPhase002.RestoringField;
        _pokedexFieldTick002 = 1;
        _pokedexFieldFade002 = null;
    }

    private bool TickPokedexField002()
    {
        if (_pokedexFieldPhase002 is not { } phase) return false;
        _pokedexFieldTick002++;
        switch (phase)
        {
            case PokedexFieldPhase002.FieldOut:
                if (_pokedexFieldFade002!.Active) _pokedexFieldFade002.Tick();
                else
                {
                    _pokedexFieldPhase002 = PokedexFieldPhase002.LoadingDex;
                    _pokedexFieldLoadStart002 = _pokedexFieldTick002;
                    _pokedexFieldFade002 = null;
                }
                break;
            case PokedexFieldPhase002.LoadingDex:
                int age = _pokedexFieldTick002 - _pokedexFieldLoadStart002;
                if (age == 3 && !_pokedex002!.Open())
                    throw new InvalidOperationException("The validated Pokédex owner could not open.");
                // Four CB2_OpenPokedex callbacks and states 0–4 of the list loader.
                if (age == 9)
                {
                    _pokedexFieldFade002 = new(16, 0);
                    _pokedexFieldFade002.Tick();
                }
                else if (age == 10)
                {
                    Set("Pokedex");
                    _pokedexFieldPhase002 = PokedexFieldPhase002.DexIn;
                    _pokedexFieldFade002!.Tick();
                }
                break;
            case PokedexFieldPhase002.DexIn:
            case PokedexFieldPhase002.FieldIn:
                if (_pokedexFieldFade002!.Active) _pokedexFieldFade002.Tick();
                else { _pokedexFieldPhase002 = null; _pokedexFieldFade002 = null; }
                break;
            case PokedexFieldPhase002.RestoringField:
                // InitStartMenuStep prints two labels per callback, then installs its cursor.
                if (_pokedexFieldTick002 == 6 + (Entries.Length + 1) / 2)
                {
                    _pokedexFieldPhase002 = PokedexFieldPhase002.FieldIn;
                    _pokedexFieldFade002 = new(16, 0, simultaneous: _pokedexNaturalLight002);
                    _pokedexFieldFade002.Tick();
                }
                break;
        }
        _revision++;
        return true;
    }
}
