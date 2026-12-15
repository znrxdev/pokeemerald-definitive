using Emerald.Core;

namespace Emerald.Application;

public enum PokedexFieldPhase002 { FieldOut, LoadingDex, DexIn, RestoringField, FieldIn }
public sealed record PokedexFieldTransitionView002(PokedexFieldPhase002 Phase, int Tick, int BackgroundFade,
    int SpriteFade, bool NaturalLight, bool ReduceMusic);

public sealed partial class CampaignMenuSession001
{
    private const string PokedexEntry002 = "POKéDEX";
    private PokedexSession002? _pokedex002;

    private PokedexState? PokedexHistory002 => state.CampaignServices005?.Acquisition006?.Pokedex;
    public Func<bool>? ReadPokedexCryPlaying002 { get; set; }

    public void SetPokedexHeldInput002(bool up, bool down)
        => _pokedex002?.SetHeldListInput002(_page == "Pokedex" && up, _page == "Pokedex" && down);

    private void TickPokedex002()
    {
        var dex = _pokedex002!;
        long before = dex.Snapshot.Revision;
        dex.Tick();
        if (!dex.IsOpen)
        {
            BeginPokedexFieldReturn002();
            return;
        }
        if (dex.Snapshot.Revision == before) return;
        _revision++;
        PlayPokedexSound002();
    }

    private void OpenPokedex002()
    {
        if (PokedexHistory002 is not { Obtained: true } history)
        {
            Notice("Pokédex records are unavailable\nin this save.", "Pause");
            return;
        }
        if (history.Seen.Count == 0) return;
        // National mode also requires the native saved magic value. Campaign 002
        // has no legal producer for it or a save field that represents it.
        _pokedex002 ??= new(PokedexCatalog.Original, () => PokedexHistory002, () => false,
            initialSettings: state.PokedexPreferences002,
            rememberSettings: state.RememberPokedexPreferences002,
            habitat: number => PokedexHabitat.ForNationalNumber(number,
                hasFlag ?? (_ => false), worldVar?.Invoke("VAR_ALTERING_CAVE_WILD_SET") ?? 0),
            isCryPlaying: () => ReadPokedexCryPlaying002?.Invoke() == true,
            isEffectPlaying: () => SourceSounds005?.Playback().EffectsBusy == true,
            playerMarker: () => PokedexPlayerMarker002?.Invoke());
        BeginPokedexFieldEntry002();
    }

    private bool HandlePokedex002(CampaignMenuCommand001 command)
    {
        if (command == CampaignMenuCommand001.ConfirmReleased) return false;
        var dex = _pokedex002!;
        var input = command switch
        {
            CampaignMenuCommand001.Up => PokedexCommand002.Up,
            CampaignMenuCommand001.Down => PokedexCommand002.Down,
            CampaignMenuCommand001.Left => PokedexCommand002.Left,
            CampaignMenuCommand001.Right => PokedexCommand002.Right,
            CampaignMenuCommand001.Confirm => PokedexCommand002.Confirm,
            CampaignMenuCommand001.Cancel => PokedexCommand002.Cancel,
            CampaignMenuCommand001.Start => PokedexCommand002.Start,
            CampaignMenuCommand001.Select => PokedexCommand002.Select,
            _ => throw new ArgumentOutOfRangeException(nameof(command))
        };
        if (!dex.Handle(dex.Snapshot.Revision, input)) return false;
        PlayPokedexSound002();
        if (dex.IsOpen) _revision++;
        else
        {
            Set("Pause");
            _selected = Array.IndexOf(Entries, PokedexEntry002);
        }
        return true;
    }

    private void PlayPokedexSound002()
    {
        if (_pokedex002?.Snapshot is not { } view) return;
        if (view.PrecedingSound is { } preceding) SourceSounds005?.Play("pokedex", preceding);
        if (view.Sound is { } sound) SourceSounds005?.Play("pokedex", sound);
    }

    internal Func<bool>? PokedexNaturalLight002 { get; init; }
    internal Func<PokedexHabitatMarker>? PokedexPlayerMarker002 { get; init; }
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
