using System.Text.Json;
using Emerald.Application;
using Godot;

public partial class TraversalHost
{
    private CampaignMenuSession? _pokedexMenu;
    private long _pokedexCrySequence, _pokedexCryStopSequence;
    private long _pokedexCryVisualTick;
    private Dictionary<int, DexCry>? _pokedexCries;
    private bool _pokedexWasOpen;
    private bool _pokedexWasCryPage;
    private bool _pokedexUpHeld, _pokedexDownHeld;
    private sealed record DexCry(int Rate);

    private void PresentPokedex(CampaignMenuSession? menu, PokedexView? view)
    {
        bool open = view is not null;
        var field = menu?.Snapshot.PokedexFieldTransition;
        bool cryPage = view?.Page == PokedexPage.Cry;
        if (!open && !_pokedexWasOpen && field is null) return;
        if (!open)
        {
            _pokedexUpHeld = _pokedexDownHeld = false;
            menu?.SetPokedexHeldInput(false, false);
        }

        if (!ReferenceEquals(_pokedexMenu, menu))
        {
            _pokedexMenu = menu;
            _pokedexCrySequence = _pokedexCryStopSequence = 0;
            if (menu is not null) menu.ReadPokedexCryPlaying = () => _cries?.PokedexCryPlaying == true;
        }
        if (_pokedexWasCryPage && !cryPage)
        {
            _cries?.ClearPokedexWaveform();
            _servicesOverlay!.EndPokedexCryVisual();
        }
        if (!_pokedexWasCryPage && cryPage)
        {
            _servicesOverlay!.BeginPokedexCryVisual();
            _pokedexCryVisualTick = view!.CryControlTick;
#if DEBUG
            RecordPokedexCryVisual("Load");
#endif
        }
        if (_sourceSounds is { } sounds)
        {
            sounds.PokedexOpen = open || field?.ReduceMusic == true;
            sounds.PokedexCryPage = view?.InfoTransition is { Kind: PokedexInfoTransitionKind.SubPage } move
                ? move.Destination == PokedexPage.Cry && move.DestinationLoading
                : cryPage;
            // The field is paused while the menu owns input. Drain this menu's
            // sound requests here, through the same presenter as other events.
            sounds.Observe(_session, null);
        }
        if (view is not null && view.CryStopSequence > _pokedexCryStopSequence)
        {
            _pokedexCryStopSequence = view.CryStopSequence;
            _cries?.StopPokedex();
        }
        bool playRequested = view is not null && view.CrySequence > _pokedexCrySequence;
        bool delayedRestart = playRequested && view!.CrySequence == view.CryDelayedRestartSequence;
        if (cryPage && view!.CryControlTick > _pokedexCryVisualTick)
        {
            _pokedexCryVisualTick = view.CryControlTick;
            bool playing = _cries?.PokedexCryPlaying == true;
            byte[] samples = _cries?.PokedexVisualSamples() ?? new byte[16];
            _servicesOverlay!.PokedexCryVisual!.Advance(playing, samples, delayedRestart);
#if DEBUG
            RecordPokedexCryVisual("Advance", playing, samples, delayedRestart);
#endif
        }
        if (view is { Info: { } info } && playRequested)
        {
            if (cryPage && !delayedRestart)
            {
                _servicesOverlay!.PokedexCryVisual!.StartPlayback();
#if DEBUG
                RecordPokedexCryVisual("Start");
#endif
            }
            _pokedexCrySequence = view.CrySequence;
            _pokedexCries ??= ReadPokedexCryManifest();
            _cries?.PlayPokedex((Emerald.Core.SpeciesId)info.SpeciesId, info.NationalNumber,
                view.CrySequence, _pokedexCries[info.NationalNumber].Rate, cryPage, _productOptions ?? new());
        }
        _servicesOverlay!.PokedexPlayerName = _session.PlayerName;
        _pokedexWasOpen = open;
        _pokedexWasCryPage = cryPage;
    }

    private void AnimatePokedexCry()
    {
        _servicesOverlay?.PokedexCryVisual?.AnimateNeedle();
#if DEBUG
        RecordPokedexCryVisual("Animate");
#endif
    }

    private static Dictionary<int, DexCry> ReadPokedexCryManifest()
    {
        using var manifest = JsonDocument.Parse(Godot.FileAccess.GetFileAsString("res://PokedexOriginal002/manifest-source.json"));
        return manifest.RootElement.GetProperty("Cries").Deserialize<Dictionary<int, DexCry>>() ??
            throw new InvalidDataException("Missing Pokédex cry manifest.");
    }
}
