namespace Emerald.Application;

public enum PokedexSearchProgress002 { Editing, Searching, Complete, NoMatches }

public sealed partial class PokedexSession002
{
    private PokedexSearchProgress002 _searchProgress002;
    private PokedexSearch002? _pendingSearch002;

    private string? SearchNotice002 => _searchProgress002 switch
    {
        PokedexSearchProgress002.Searching => "Searching…\nPlease wait.",
        PokedexSearchProgress002.Complete => "Search completed.",
        PokedexSearchProgress002.NoMatches => "No matching POKéMON were found.",
        _ => null
    };

    private void BeginSearchQuery002(PokedexSettings002 settings, PokedexSearch002 query)
    {
        _resultSettings = settings;
        _pendingSearch002 = query;
        _searchProgress002 = PokedexSearchProgress002.Searching;
        Changed("SE_DEX_SEARCH");
    }

    private bool TickSearchQuery002()
    {
        if (_searchProgress002 != PokedexSearchProgress002.Searching) return false;
        if (_pendingSearch002 is { } query)
        {
            PrepareSearchResults002(query);
            _pendingSearch002 = null;
            Changed(null);
            return true;
        }
        if (isEffectPlaying?.Invoke() == true) return true;
        _searchProgress002 = _rows.Length == 0 ? PokedexSearchProgress002.NoMatches : PokedexSearchProgress002.Complete;
        Changed(_searchProgress002 == PokedexSearchProgress002.Complete ? "SE_SUCCESS" : "SE_FAILURE");
        return true;
    }

    private bool ConfirmSearchOutcome002(PokedexCommand002 command)
    {
        if (command != PokedexCommand002.Confirm || _searchProgress002 == PokedexSearchProgress002.Searching)
            return false;
        if (_searchProgress002 == PokedexSearchProgress002.Complete)
            BeginSearchScreen002(PokedexPage002.Results, "SE_PC_OFF");
        else
        {
            RestoreMainList002();
            _searchProgress002 = PokedexSearchProgress002.Editing;
            Changed("SE_BALL");
        }
        return true;
    }

    private void ShowSearchDestination002(PokedexPage002 destination)
    {
        if (destination == PokedexPage002.List) RestoreMainList002();
        _page = destination;
        _searchProgress002 = PokedexSearchProgress002.Editing;
        _listAnimationTick002 = 0;
        ResetListScroll002();
    }
}
