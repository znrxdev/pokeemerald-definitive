using System.Text.Json;
using Emerald.Application;
using Godot;

public partial class TraversalHost
{
    private CampaignMenuSession001? _pokedexMenu002;
    private long _pokedexCrySequence002, _pokedexCryStopSequence002;
    private Dictionary<int, DexCry002>? _pokedexCries002;
    private bool _pokedexWasOpen002;
    private bool _pokedexWasCryPage002;
    private bool _pokedexUpHeld002, _pokedexDownHeld002;
    private sealed record DexCry002(int Rate);

    private void PresentPokedex002(CampaignMenuSession001? menu, PokedexView002? view)
    {
        bool open = view is not null;
        bool cryPage = view?.Page == PokedexPage002.Cry;
        if (!open && !_pokedexWasOpen002) return;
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
        if (_pokedexWasCryPage002 && !cryPage) _cries001?.ClearPokedexWaveform002();
        if (_sourceSounds005 is { } sounds)
        {
            sounds.PokedexOpen002 = open;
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
        if (view is { Info: { } info } && view.CrySequence > _pokedexCrySequence002)
        {
            _pokedexCrySequence002 = view.CrySequence;
            _pokedexCries002 ??= ReadPokedexCryManifest002();
            _cries001?.PlayPokedex002((Emerald.Core.SpeciesId)info.SpeciesId, info.NationalNumber,
                view.CrySequence, _pokedexCries002[info.NationalNumber].Rate, cryPage, _productOptions ?? new());
        }
        _servicesOverlay001!.PokedexPlayerName002 = _session.PlayerName;
        _servicesOverlay001.PokedexWaveform002 = cryPage ? _cries001?.PokedexWaveform002(144) ?? [] : [];
        _pokedexWasOpen002 = open;
        _pokedexWasCryPage002 = cryPage;
    }

    private static Dictionary<int, DexCry002> ReadPokedexCryManifest002()
    {
        using var manifest = JsonDocument.Parse(Godot.FileAccess.GetFileAsString("res://PokedexOriginal002/manifest-source.json"));
        return manifest.RootElement.GetProperty("Cries").Deserialize<Dictionary<int, DexCry002>>() ??
            throw new InvalidDataException("Missing Pokédex cry manifest.");
    }
}
