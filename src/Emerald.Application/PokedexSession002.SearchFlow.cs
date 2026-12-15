namespace Emerald.Application;

public enum PokedexSearchProgress { Editing, Searching, Complete, NoMatches }

public sealed partial class PokedexSession
{
    private PokedexSearchProgress _searchProgress;
    private PokedexSearch? _pendingSearch;

    private string? SearchNotice => _searchProgress switch
    {
        PokedexSearchProgress.Searching => "Searching…\nPlease wait.",
        PokedexSearchProgress.Complete => "Search completed.",
        PokedexSearchProgress.NoMatches => "No matching POKéMON were found.",
        _ => null
    };

    private void BeginSearchQuery(PokedexSettings settings, PokedexSearch query)
    {
        _resultSettings = settings;
        _pendingSearch = query;
        _searchProgress = PokedexSearchProgress.Searching;
        Changed("SE_DEX_SEARCH");
    }

    private bool TickSearchQuery()
    {
        if (_searchProgress != PokedexSearchProgress.Searching) return false;
        if (_pendingSearch is { } query)
        {
            PrepareSearchResults(query);
            _pendingSearch = null;
            Changed(null);
            return true;
        }
        if (isEffectPlaying?.Invoke() == true) return true;
        _searchProgress = _rows.Length == 0 ? PokedexSearchProgress.NoMatches : PokedexSearchProgress.Complete;
        Changed(_searchProgress == PokedexSearchProgress.Complete ? "SE_SUCCESS" : "SE_FAILURE");
        return true;
    }

    private bool ConfirmSearchOutcome(PokedexCommand command)
    {
        if (command != PokedexCommand.Confirm || _searchProgress == PokedexSearchProgress.Searching)
            return false;
        if (_searchProgress == PokedexSearchProgress.Complete)
            BeginSearchScreen(PokedexPage.Results, "SE_PC_OFF");
        else
        {
            RestoreMainList();
            _searchProgress = PokedexSearchProgress.Editing;
            Changed("SE_BALL");
        }
        return true;
    }

    private void ShowSearchDestination(PokedexPage destination)
    {
        if (destination == PokedexPage.List) RestoreMainList();
        _page = destination;
        _searchProgress = PokedexSearchProgress.Editing;
        _listAnimationTick = 0;
        ResetListScroll();
    }
}
