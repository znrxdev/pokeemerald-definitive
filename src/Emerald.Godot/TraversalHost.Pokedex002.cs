using System.Text.Json;
using Emerald.Application;
using Godot;

public partial class TraversalHost
{
    private CampaignMenuSession001? _pokedexMenu002;
    private long _pokedexCrySequence002, _pokedexCryStopSequence002;
    private long _pokedexCryVisualTick002;
    private Dictionary<int, DexCry002>? _pokedexCries002;
    private bool _pokedexWasOpen002;
    private bool _pokedexWasCryPage002;
    private bool _pokedexUpHeld002, _pokedexDownHeld002;
    private sealed record DexCry002(int Rate);

    private void PresentPokedex002(CampaignMenuSession001? menu, PokedexView002? view)
    {
        bool open = view is not null;
        var field = menu?.Snapshot.PokedexFieldTransition002;
        bool cryPage = view?.Page == PokedexPage002.Cry;
        if (!open && !_pokedexWasOpen002 && field is null) return;
        if (!open)
        {
            _pokedexUpHeld002 = _pokedexDownHeld002 = false;
            menu?.SetPokedexHeldInput002(false, false);
        }

        if (!ReferenceEquals(_pokedexMenu002, menu))
        {
            _pokedexMenu002 = menu;
            _pokedexCrySequence002 = _pokedexCryStopSequence002 = 0;
            if (menu is not null) menu.ReadPokedexCryPlaying002 = () => _cries001?.PokedexCryPlaying002 == true;
        }
        if (_pokedexWasCryPage002 && !cryPage)
        {
            _cries001?.ClearPokedexWaveform002();
            _servicesOverlay001!.EndPokedexCryVisual002();
        }
        if (!_pokedexWasCryPage002 && cryPage)
        {
            _servicesOverlay001!.BeginPokedexCryVisual002();
            _pokedexCryVisualTick002 = view!.CryControlTick002;
#if DEBUG
            RecordPokedexCryVisual002("Load");
#endif
        }
        if (_sourceSounds005 is { } sounds)
        {
            sounds.PokedexOpen002 = open || field?.ReduceMusic == true;
            sounds.PokedexCryPage002 = view?.InfoTransition002 is { Kind: PokedexInfoTransitionKind002.SubPage } move
                ? move.Destination == PokedexPage002.Cry && move.DestinationLoading
                : cryPage;
            // The field is paused while the menu owns input. Drain this menu's
            // sound requests here, through the same presenter as other events.
            sounds.Observe(_session, null);
        }
        if (view is not null && view.CryStopSequence002 > _pokedexCryStopSequence002)
        {
            _pokedexCryStopSequence002 = view.CryStopSequence002;
            _cries001?.StopPokedex002();
        }
        bool playRequested = view is not null && view.CrySequence > _pokedexCrySequence002;
        bool delayedRestart = playRequested && view!.CrySequence == view.CryDelayedRestartSequence002;
        if (cryPage && view!.CryControlTick002 > _pokedexCryVisualTick002)
        {
            _pokedexCryVisualTick002 = view.CryControlTick002;
            bool playing = _cries001?.PokedexCryPlaying002 == true;
            byte[] samples = _cries001?.PokedexVisualSamples002() ?? new byte[16];
            _servicesOverlay001!.PokedexCryVisual002!.Advance(playing, samples, delayedRestart);
#if DEBUG
            RecordPokedexCryVisual002("Advance", playing, samples, delayedRestart);
#endif
        }
        if (view is { Info: { } info } && playRequested)
        {
            if (cryPage && !delayedRestart)
            {
                _servicesOverlay001!.PokedexCryVisual002!.StartPlayback();
#if DEBUG
                RecordPokedexCryVisual002("Start");
#endif
            }
            _pokedexCrySequence002 = view.CrySequence;
            _pokedexCries002 ??= ReadPokedexCryManifest002();
            _cries001?.PlayPokedex002((Emerald.Core.SpeciesId)info.SpeciesId, info.NationalNumber,
                view.CrySequence, _pokedexCries002[info.NationalNumber].Rate, cryPage, _productOptions ?? new());
        }
        _servicesOverlay001!.PokedexPlayerName002 = _session.PlayerName;
        _pokedexWasOpen002 = open;
        _pokedexWasCryPage002 = cryPage;
    }

    private void AnimatePokedexCry002()
    {
        _servicesOverlay001?.PokedexCryVisual002?.AnimateNeedle();
#if DEBUG
        RecordPokedexCryVisual002("Animate");
#endif
    }

    private static Dictionary<int, DexCry002> ReadPokedexCryManifest002()
    {
        using var manifest = JsonDocument.Parse(Godot.FileAccess.GetFileAsString("res://PokedexOriginal002/manifest-source.json"));
        return manifest.RootElement.GetProperty("Cries").Deserialize<Dictionary<int, DexCry002>>() ??
            throw new InvalidDataException("Missing Pokédex cry manifest.");
    }
}
