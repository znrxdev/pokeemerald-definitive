using Emerald.Core;

namespace Emerald.Application;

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

    private string[] FieldEntries002()
    {
        var entries = new List<string>(7);
        if (PokedexHistory002?.Obtained == true || hasFlag?.Invoke("FLAG_SYS_POKEDEX_GET") == true)
            entries.Add(PokedexEntry002);
        if (state.Party.Count != 0) entries.Add("POKéMON");
        entries.AddRange(["BAG", "SAVE", "OPTION"]);
        if (DeveloperOptionsAvailable) entries.Add(DeveloperText.DevOptions);
        entries.Add("EXIT");
        return entries.ToArray();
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
        _pokedex002 ??= new(PokedexCatalog002.Original, () => PokedexHistory002, () => false,
            initialSettings: state.PokedexPreferences002,
            rememberSettings: state.RememberPokedexPreferences002,
            habitat: number => PokedexHabitat002.ForNationalNumber(number,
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
}
