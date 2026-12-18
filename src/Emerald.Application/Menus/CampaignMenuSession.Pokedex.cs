using Emerald.Core;

namespace Emerald.Application;

public enum PokedexFieldPhase { FieldOut, LoadingDex, DexIn, RestoringField, FieldIn }
public sealed record PokedexFieldTransitionView(PokedexFieldPhase Phase, int Tick, int BackgroundFade,
    int SpriteFade, bool NaturalLight, bool ReduceMusic);

public sealed partial class CampaignMenuSession
{
    private const string PokedexEntry = "POKéDEX";
    private PokedexSession? _pokedex;

    private PokedexState? PokedexHistory => state.CampaignServices?.Acquisition?.Pokedex;
    public Func<bool>? ReadPokedexCryPlaying { get; set; }

    public void SetPokedexHeldInput(bool up, bool down)
        => _pokedex?.SetHeldListInput(_page == "Pokedex" && up, _page == "Pokedex" && down);

    private void TickPokedex()
    {
        var dex = _pokedex!;
        long before = dex.Snapshot.Revision;
        dex.Tick();
        if (!dex.IsOpen)
        {
            BeginPokedexFieldReturn();
            return;
        }
        if (dex.Snapshot.Revision == before) return;
        _revision++;
        PlayPokedexSound();
    }

    private void OpenPokedex()
    {
        if (PokedexHistory is not { Obtained: true } history)
        {
            Notice("Pokédex records are unavailable\nin this save.", "Pause");
            return;
        }
        if (history.Seen.Count == 0) return;
        // National mode also requires the native saved magic value. Campaign 002
        // has no legal producer for it or a save field that represents it.
        _pokedex ??= new(PokedexCatalog.Original, () => PokedexHistory, () => false,
            initialSettings: state.PokedexPreferences,
            rememberSettings: state.RememberPokedexPreferences,
            habitat: number => PokedexHabitat.ForNationalNumber(number,
                hasFlag ?? (_ => false), worldVar?.Invoke("VAR_ALTERING_CAVE_WILD_SET") ?? 0),
            isCryPlaying: () => ReadPokedexCryPlaying?.Invoke() == true,
            isEffectPlaying: () => SourceSounds?.Playback().EffectsBusy == true,
            playerMarker: () => PokedexPlayerMarker?.Invoke());
        BeginPokedexFieldEntry();
    }

    private bool HandlePokedex(CampaignMenuCommand command)
    {
        if (command == CampaignMenuCommand.ConfirmReleased) return false;
        var dex = _pokedex!;
        var input = command switch
        {
            CampaignMenuCommand.Up => PokedexCommand.Up,
            CampaignMenuCommand.Down => PokedexCommand.Down,
            CampaignMenuCommand.Left => PokedexCommand.Left,
            CampaignMenuCommand.Right => PokedexCommand.Right,
            CampaignMenuCommand.Confirm => PokedexCommand.Confirm,
            CampaignMenuCommand.Cancel => PokedexCommand.Cancel,
            CampaignMenuCommand.Start => PokedexCommand.Start,
            CampaignMenuCommand.Select => PokedexCommand.Select,
            _ => throw new ArgumentOutOfRangeException(nameof(command))
        };
        if (!dex.Handle(dex.Snapshot.Revision, input)) return false;
        PlayPokedexSound();
        if (dex.IsOpen) _revision++;
        else
        {
            Set("Pause");
            _selected = Array.IndexOf(Entries, PokedexEntry);
        }
        return true;
    }

    private void PlayPokedexSound()
    {
        if (_pokedex?.Snapshot is not { } view) return;
        if (view.PrecedingSound is { } preceding) SourceSounds?.Play("pokedex", preceding);
        if (view.Sound is { } sound) SourceSounds?.Play("pokedex", sound);
    }

    internal Func<bool>? PokedexNaturalLight { get; init; }
    internal Func<PokedexHabitatMarker?>? PokedexPlayerMarker { get; init; }
    private PokedexFieldPhase? _pokedexFieldPhase;
    private SourcePaletteFade? _pokedexFieldFade;
    private int _pokedexFieldTick, _pokedexFieldLoadStart;
    private bool _pokedexNaturalLight;
    private PokedexFieldTransitionView? PokedexFieldTransition => _pokedexFieldPhase is { } phase
        ? new(phase, _pokedexFieldTick, _pokedexFieldFade?.Background ?? 16,
            _pokedexFieldFade?.Sprites ?? 16, _pokedexNaturalLight,
            phase == PokedexFieldPhase.DexIn ||
            phase == PokedexFieldPhase.LoadingDex && _pokedexFieldTick - _pokedexFieldLoadStart >= 4) : null;

    private void BeginPokedexFieldEntry()
    {
        _pokedexNaturalLight = PokedexNaturalLight?.Invoke() == true;
        _pokedexFieldPhase = PokedexFieldPhase.FieldOut;
        _pokedexFieldTick = 1;
        _pokedexFieldFade = new(0, 16, simultaneous: true);
        _pokedexFieldFade.Tick();
        _revision++;
    }

    private void BeginPokedexFieldReturn()
    {
        Set("Pause");
        _selected = Array.IndexOf(Entries, PokedexEntry);
        _pokedexFieldPhase = PokedexFieldPhase.RestoringField;
        _pokedexFieldTick = 1;
        _pokedexFieldFade = null;
    }

    private bool TickPokedexField()
    {
        if (_pokedexFieldPhase is not { } phase) return false;
        _pokedexFieldTick++;
        switch (phase)
        {
            case PokedexFieldPhase.FieldOut:
                if (_pokedexFieldFade!.Active) _pokedexFieldFade.Tick();
                else
                {
                    _pokedexFieldPhase = PokedexFieldPhase.LoadingDex;
                    _pokedexFieldLoadStart = _pokedexFieldTick;
                    _pokedexFieldFade = null;
                }
                break;
            case PokedexFieldPhase.LoadingDex:
                int age = _pokedexFieldTick - _pokedexFieldLoadStart;
                if (age == 3 && !_pokedex!.Open())
                    throw new InvalidOperationException("The validated Pokédex owner could not open.");
                // Four CB2_OpenPokedex callbacks and states 0–4 of the list loader.
                if (age == 9)
                {
                    _pokedexFieldFade = new(16, 0);
                    _pokedexFieldFade.Tick();
                }
                else if (age == 10)
                {
                    Set("Pokedex");
                    _pokedexFieldPhase = PokedexFieldPhase.DexIn;
                    _pokedexFieldFade!.Tick();
                }
                break;
            case PokedexFieldPhase.DexIn:
            case PokedexFieldPhase.FieldIn:
                if (_pokedexFieldFade!.Active) _pokedexFieldFade.Tick();
                else { _pokedexFieldPhase = null; _pokedexFieldFade = null; }
                break;
            case PokedexFieldPhase.RestoringField:
                // InitStartMenuStep prints two labels per callback, then installs its cursor.
                if (_pokedexFieldTick == 6 + (Entries.Length + 1) / 2)
                {
                    _pokedexFieldPhase = PokedexFieldPhase.FieldIn;
                    _pokedexFieldFade = new(16, 0, simultaneous: _pokedexNaturalLight);
                    _pokedexFieldFade.Tick();
                }
                break;
        }
        _revision++;
        return true;
    }
}
