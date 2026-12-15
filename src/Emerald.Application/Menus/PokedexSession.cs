using Emerald.Core;

namespace Emerald.Application;

public enum PokedexMode { Regional, National }
public enum PokedexOrder { Numerical, Alphabetical, Heaviest, Lightest, Tallest, Smallest }
public enum PokedexPage { Closed, List, Info, Area, Cry, Size, Search, Results, StartMenu }
public enum PokedexCommand { Up, Down, Left, Right, Confirm, Cancel, Start, Select }
public sealed record PokedexSettings(PokedexMode Mode = PokedexMode.Regional,
    PokedexOrder Order = PokedexOrder.Numerical);
public sealed record PokedexSearch(char? FirstLetterFrom = null, char? FirstLetterTo = null,
    string? Color = null, string? Type1 = null, string? Type2 = null);
public sealed record PokedexRow(int NationalNumber, int DisplayNumber, ushort SpeciesId,
    string Name, bool Seen, bool Caught);
public sealed record PokedexInfo(ushort SpeciesId, int NationalNumber, int DisplayNumber, string Name,
    bool Caught, string? Category, string? Description, int? HeightDecimeters, int? WeightHectograms,
    int PokemonScale, int PokemonOffset, int TrainerScale, int TrainerOffset);
public sealed record PokedexView(PokedexPage Page, PokedexSettings Settings,
    IReadOnlyList<PokedexRow> Rows, int Selection, int Seen, int Caught,
    PokedexInfo? Info, long Revision, long CrySequence, string? Sound, bool NationalUnlocked)
{
    public int InfoTab { get; init; }
    public int MenuSelection { get; init; }
    public bool SearchResults { get; init; }
    public int RegionalSeen { get; init; }
    public int RegionalCaught { get; init; }
    public int ScrollOffset { get; init; }
    public int MenuOffset { get; init; }
    public int ListAnimationTick { get; init; }
    public int WheelRotation { get; init; }
    public int ScrollSpeed { get; init; }
    public int ScrollTicks { get; init; }
    public bool ScrollWaiting { get; init; }
    public PokedexSearchView? Search { get; init; }
    public PokedexHabitatView? Habitat { get; init; }
    public PokedexInfoTransitionView? InfoTransition { get; init; }
    public long CryStopSequence { get; init; }
    public bool? CryArrowActive { get; init; }
    public long CryControlTick { get; init; }
    public long CryDelayedRestartSequence { get; init; }
    public PokedexAreaGlowView? AreaGlow { get; init; }
    public PokedexHabitatMarker? PlayerMarker { get; init; }
    public string? PrecedingSound { get; init; }
}

public sealed record PokedexSearchView(int Top, int Field, int Option, bool Editing,
    IReadOnlyList<string> Values, IReadOnlyList<string> Choices, string Description, string? Notice,
    PokedexSearchProgress Progress);

/// <summary>Transient view over the existing acquisition owner. Viewing, sorting
/// and cries never mutate encounter/capture history, party, items or RNG.</summary>
public sealed partial class PokedexSession(PokedexCatalog catalog, Func<PokedexState?> history,
    Func<bool> nationalUnlocked, PokedexSettings? initialSettings = null,
    Func<int, PokedexHabitatView>? habitat = null, Action<PokedexSettings>? rememberSettings = null,
    Func<bool>? isCryPlaying = null, Func<bool>? isEffectPlaying = null,
    Func<PokedexHabitatMarker?>? playerMarker = null)
{
    private PokedexSettings _settings = initialSettings ?? new();
    private PokedexSettings? _resultSettings;
    private PokedexPage _page;
    private PokedexRow[] _rows = [];
    private int _selection, _mainSelection, _infoTab, _menuSelection, _scrollOffset, _scrollTick, _menuOffset;
    private int _regionalSeen, _regionalCaught, _nationalSeen, _nationalCaught;
    private long _revision, _crySequence;
    private int _listAnimationTick;
    private int _wheelCorrection, _mainWheelCorrection;
    private int _scrollSpeed, _scrollDuration, _scrollSign;
    private bool _scrollWaiting, _listUpHeld, _listDownHeld, _listUpPressed, _listDownPressed;
    private string? _sound;
    private string? _precedingSound;
    private PokedexSearch? _search;
    private int _searchTop, _searchField = -1, _searchOption = -1;
    private readonly int[] _searchValues = new int[6];
    private PokedexHabitatView? _habitat;
    public bool IsOpen => _page != PokedexPage.Closed;
    public PokedexSettings Settings => _settings;
    private PokedexSettings ViewSettings => _resultSettings ?? _settings;
    public PokedexView Snapshot
    {
        get
        {
            bool national = nationalUnlocked();
            return new(_page, ViewSettings, Array.AsReadOnly(_rows), _selection,
                national ? _nationalSeen : _regionalSeen, national ? _nationalCaught : _regionalCaught,
                Info(), _revision, _crySequence, _sound, national)
            {
                InfoTab = _infoTab, MenuSelection = _menuSelection, SearchResults = _search is not null && _page != PokedexPage.Search,
                RegionalSeen = _regionalSeen, RegionalCaught = _regionalCaught,
                ScrollOffset = _scrollOffset, MenuOffset = _menuOffset, ListAnimationTick = _listAnimationTick,
                WheelRotation = (SourcePokedexMotion.WheelRotation(_selection, _scrollOffset) + _wheelCorrection) & 255,
                ScrollSpeed = _scrollSpeed, ScrollTicks = _scrollTick, ScrollWaiting = _scrollWaiting,
                Search = _page == PokedexPage.Search ? SearchView() : null,
                Habitat = _page == PokedexPage.Area ? _habitat : null,
                InfoTransition = InfoTransition, CryStopSequence = _cryStopSequence,
                CryArrowActive = _cryArrowActive, CryControlTick = _cryControlTick,
                CryDelayedRestartSequence = _cryDelayedRestartSequence,
                AreaGlow = _page == PokedexPage.Area ? _areaGlow?.Snapshot : null,
                PlayerMarker = _page == PokedexPage.Area ? _playerMarker : null, PrecedingSound = _precedingSound
            };
        }
    }

    public bool Open()
    {
        if (IsOpen || history() is not { Obtained: true }) return false;
        if (_settings.Mode == PokedexMode.National && !nationalUnlocked())
            _settings = _settings with { Mode = PokedexMode.Regional };
        _search = null;
        _resultSettings = null;
        _scrollOffset = _scrollTick = _menuOffset = _listAnimationTick = 0;
        _infoTab = 0;
        ResetListScroll();
        SetHeldListInput(false, false);
        _selection = _mainSelection;
        _wheelCorrection = _mainWheelCorrection;
        Rebuild();
        _page = PokedexPage.List;
        Changed("SE_PC_LOGIN");
        return true;
    }

    public void Configure(PokedexSettings settings)
    {
        if (!IsOpen || _infoTransitionPhase is not null) throw new InvalidOperationException("The Pokédex is not ready.");
        ApplySettings(settings);
        _page = PokedexPage.List;
        Changed("SE_SELECT");
    }

    private void ApplySettings(PokedexSettings settings)
    {
        if (!Enum.IsDefined(settings.Mode) || !Enum.IsDefined(settings.Order) ||
            settings.Mode == PokedexMode.National && !nationalUnlocked())
            throw new InvalidOperationException("National Pokédex is not unlocked or the setting is invalid.");
        _settings = settings;
        rememberSettings?.Invoke(_settings);
        _search = null;
        _resultSettings = null;
        Rebuild();
        _mainSelection = _selection = _listAnimationTick = 0;
        _mainWheelCorrection = _wheelCorrection = 0;
        ResetListScroll();
    }

    public int Search(PokedexSearch query)
    {
        if (!IsOpen || _infoTransitionPhase is not null) throw new InvalidOperationException("The Pokédex is not ready.");
        if (query.FirstLetterFrom is { } from && query.FirstLetterTo is { } to && from > to)
            throw new ArgumentException("Invalid source letter group.", nameof(query));
        PrepareSearchResults(query);
        _page = PokedexPage.Results;
        Changed(_rows.Length == 0 ? "SE_FAILURE" : "SE_SELECT");
        return _rows.Length;
    }

    private void PrepareSearchResults(PokedexSearch query)
    {
        _resultSettings ??= _settings;
        _search = query;
        Rebuild();
        _selection = 0;
        _wheelCorrection = 0;
        _listAnimationTick = 0;
        ResetListScroll();
    }

    public void Tick()
    {
        bool up = _listUpHeld || _listUpPressed;
        bool down = _listDownHeld || _listDownPressed;
        _listUpPressed = _listDownPressed = false;
        bool transitioning = TickInfoTransition();
        TickCryPlayback();
        TickAreaGlow();
        if (transitioning || TickSearchQuery()) return;
        if(_page is PokedexPage.List or PokedexPage.Results or PokedexPage.StartMenu)
            _listAnimationTick=(_listAnimationTick+1)&31;
        int target = _page == PokedexPage.StartMenu ? (_search is null ? 80 : 96) : 0;
        bool slidingMenu = _menuOffset != target;
        if (_menuOffset < target) _menuOffset = Math.Min(target, _menuOffset + 8);
        else if (_menuOffset > target) _menuOffset = Math.Max(target, _menuOffset - 8);
        if (_scrollWaiting)
        {
            // Native WaitForScroll has a separate callback frame after timer0.
            // It returns to the input task; it does not process held keys yet.
            if (_scrollTick > 0) AdvanceListScroll();
            else _scrollWaiting = false;
            return;
        }
        if (slidingMenu || _page is not (PokedexPage.List or PokedexPage.Results)) return;
        if (up && _selection > 0) BeginListScroll(-1);
        else if (down && _selection < _rows.Length - 1) BeginListScroll(1);
        else _scrollSpeed = 0;
    }

    /// <summary>Physical held state, sampled by the existing 60Hz UI clock.
    /// OS key-repeat events never determine list speed or consume game RNG.</summary>
    public void SetHeldListInput(bool up, bool down)
    {
        // Preserve a tap delivered between two UI frames. Busy callbacks discard
        // its edge; holding through completion still uses current physical state.
        _listUpPressed |= up && !_listUpHeld;
        _listDownPressed |= down && !_listDownHeld;
        _listUpHeld = up; _listDownHeld = down;
    }

    private void BeginListScroll(int direction)
    {
        // Effective classic pokedex.c sScrollTimers: four rows per speed tier.
        _scrollDuration = (_scrollSpeed / 4) switch { 0 => 8, 1 => 4, 2 => 2, _ => 1 };
        _selection += direction;
        RememberMainList();
        _scrollSign = direction;
        _scrollTick = _scrollDuration;
        _scrollWaiting = true;
        AdvanceListScroll(); // TryDoPokedexScroll calls this before returning.
        _scrollSpeed = Math.Min(12, _scrollSpeed + 1);
        Changed("SE_DEX_SCROLL");
    }

    private void AdvanceListScroll()
    {
        _scrollTick--;
        _scrollOffset = _scrollSign * (16 - 16 * (_scrollDuration - _scrollTick) / _scrollDuration);
    }

    private void ResetListScroll()
    {
        _scrollSpeed = _scrollDuration = _scrollSign = _scrollOffset = _scrollTick = 0;
        _scrollWaiting = false;
        _listUpPressed = _listDownPressed = false;
    }

    private void RememberMainList()
    {
        if (_search is not null) return;
        _mainSelection = _selection;
        _mainWheelCorrection = _wheelCorrection;
    }

    public bool Handle(long revision, PokedexCommand command)
    {
        if (!IsOpen || revision != _revision) return false;
        if (_infoTransitionPhase is not null)
            return command == PokedexCommand.Confirm && CryAcceptsPlaybackDuringFade && HandleSubPage(command);
        switch (_page)
        {
            case PokedexPage.List:
            case PokedexPage.Results:
                if (_scrollWaiting || _menuOffset > 0) return false;
                if (command is PokedexCommand.Up or PokedexCommand.Down or PokedexCommand.Left or PokedexCommand.Right)
                {
                    if (_rows.Length == 0 || _scrollTick > 0) return false;
                    int delta = command switch
                    {
                        PokedexCommand.Down => 1, PokedexCommand.Up => -1,
                        PokedexCommand.Right => 7, _ => -7
                    };
                    int next = Math.Clamp(_selection + delta, 0, _rows.Length - 1);
                    if (next == _selection) return false;
                    if (Math.Abs(delta) == 1)
                    {
                        BeginListScroll(delta);
                        return true;
                    }
                    _selection = next;
                    RememberMainList();
                    _scrollSpeed = 0;
                    Changed(Math.Abs(delta) == 1 ? "SE_DEX_SCROLL" : "SE_DEX_PAGE");
                    return true;
                }
                else if (command == PokedexCommand.Confirm)
                {
                    if (_scrollTick > 0 || _rows.Length == 0 || !_rows[_selection].Seen) return false;
                    BeginInfoTransition(PokedexInfoTransitionKind.Open, "SE_PIN");
                    return true;
                }
                else if (command == PokedexCommand.Cancel)
                {
                    if (_page == PokedexPage.Results) ReturnToMain();
                    else Close();
                    return true;
                }
                else if (command == PokedexCommand.Select && _page == PokedexPage.List)
                {
                    OpenSearch();
                    return true;
                }
                else if (command == PokedexCommand.Start)
                {
                    _page = PokedexPage.StartMenu;
                    _menuSelection = 0;
                }
                else return false;
                break;
            case PokedexPage.Info:
                return HandleInfo(command);
            case PokedexPage.Area:
            case PokedexPage.Cry:
            case PokedexPage.Size:
                return HandleSubPage(command);
            case PokedexPage.Search:
                return HandleSearch(command);
            case PokedexPage.StartMenu:
                return HandleStartMenu(command);
            default: return false;
        }
        Changed("SE_SELECT");
        return true;
    }

    private bool HandleInfo(PokedexCommand command)
    {
        if (command == PokedexCommand.Cancel)
        {
            BeginInfoTransition(PokedexInfoTransitionKind.ReturnToList, "SE_PC_OFF");
            return true;
        }
        if (command == PokedexCommand.Confirm)
        {
            if (_infoTab == 3) return HandleInfo(PokedexCommand.Cancel);
            return OpenSubPage(PokedexPage.Area + _infoTab, "SE_PIN");
        }
        if (command is PokedexCommand.Left or PokedexCommand.Right)
        {
            int next = Math.Clamp(_infoTab + (command == PokedexCommand.Right ? 1 : -1), 0, 3);
            if (next == _infoTab) return false;
            _infoTab = next;
            Changed("SE_DEX_PAGE");
            return true;
        }
        if (command is not (PokedexCommand.Up or PokedexCommand.Down)) return false;
        int direction = command == PokedexCommand.Down ? 1 : -1;
        for (int index = _selection + direction; index >= 0 && index < _rows.Length; index += direction)
        {
            if (!_rows[index].Seen) continue;
            _nextInfoSelection = index;
            BeginInfoTransition(PokedexInfoTransitionKind.Scroll, "SE_DEX_SCROLL");
            return true;
        }
        return false;
    }

    private bool HandleSubPage(PokedexCommand command)
    {
        if (command == PokedexCommand.Cancel)
            return OpenSubPage(PokedexPage.Info, _page == PokedexPage.Area ? "SE_DEX_PAGE" : "SE_PC_OFF");
        if (command == PokedexCommand.Confirm && _page == PokedexPage.Cry)
        {
            PressCryPlayback();
            return true;
        }
        if (command == PokedexCommand.Left)
            return OpenSubPage(_page - 1, "SE_DEX_PAGE");
        if (command == PokedexCommand.Right && _page != PokedexPage.Size)
        {
            // The classic Area screen tests owned before opening Cry via Right.
            // The direct Cry tab in Info remains available for a seen species.
            if (_page == PokedexPage.Area && !_rows[_selection].Caught)
            { Changed("SE_FAILURE"); return true; }
            return OpenSubPage(_page + 1, "SE_DEX_PAGE");
        }
        return false;
    }

    private bool OpenSubPage(PokedexPage next, string sound)
    {
        if (next == PokedexPage.Size && !_rows[_selection].Caught)
        { Changed("SE_FAILURE"); return true; }
        BeginSubPage(next, sound);
        return true;
    }

    private bool HandleStartMenu(PokedexCommand command)
    {
        int last = _search is null ? 3 : 4;
        if (command is PokedexCommand.Up or PokedexCommand.Down)
            _menuSelection = Math.Clamp(_menuSelection + (command == PokedexCommand.Down ? 1 : -1), 0, last);
        else if (command is PokedexCommand.Start or PokedexCommand.Cancel)
            _page = _search is null ? PokedexPage.List : PokedexPage.Results;
        else if (command == PokedexCommand.Confirm)
        {
            if (_menuSelection == last) { Close(); return true; }
            if (_menuSelection == 3) { ReturnToMain(); return true; }
            if (_menuSelection == 1) _selection = 0;
            if (_menuSelection == 2) _selection = Math.Max(0, _rows.Length - 1);
            if (_menuSelection is 1 or 2) _wheelCorrection = 0;
            RememberMainList();
            _page = _search is null ? PokedexPage.List : PokedexPage.Results;
        }
        else return false;
        Changed("SE_SELECT");
        return true;
    }

    private void Close() => BeginInfoTransition(PokedexInfoTransitionKind.Close, "SE_PC_OFF");

    private void CompleteClose()
    {
        // Closing from search restores the main-list backup, as the source does.
        // Temporary result filters do not become this adventure's settings.
        rememberSettings?.Invoke(_settings);
        _page = PokedexPage.Closed;
        ResetListScroll();
        SetHeldListInput(false, false);
        Changed(null);
    }

    private void ReturnToMain()
        => BeginSearchScreen(PokedexPage.List, "SE_TRUCK_DOOR");

    private void RestoreMainList()
    {
        _resultSettings = null;
        _search = null;
        _selection = _mainSelection;
        _wheelCorrection = _mainWheelCorrection;
        Rebuild();
        _listAnimationTick = 0;
        ResetListScroll();
    }

    private static readonly string[] NameGroups = ["DON'T SPECIFY.", "ABC", "DEF", "GHI", "JKL", "MNO", "PQR", "STU", "VWX", "YZ"];
    private static readonly string[] Colors = ["DON'T SPECIFY.", "RED", "BLUE", "YELLOW", "GREEN", "BLACK", "BROWN", "PURPLE", "GRAY", "WHITE", "PINK"];
    private static readonly string[] Types = ["NONE", "NORMAL", "FIGHTING", "FLYING", "POISON", "GROUND", "ROCK", "BUG", "GHOST",
        "STEEL", "FIRE", "WATER", "GRASS", "ELECTRIC", "PSYCHIC", "ICE", "DRAGON", "DARK", "FAIRY"];
    private static readonly string[] OrderNames = ["NUMERICAL MODE", "ABC MODE", "HEAVIEST MODE", "LIGHTEST MODE", "TALLEST MODE", "SMALLEST MODE"];
    private static readonly string[] ModeNames = ["HOENN DEX", "NATIONAL DEX"];
    private static readonly string[] TopHints = ["Search for POKéMON based on\nselected parameters.", "Switch POKéDEX listings.", "Return to the POKéDEX."];
    private static readonly string[] FieldHints = ["List by the first letter in the name.\nSpotted POKéMON only.", "List by body color.\nSpotted POKéMON only.",
        "List by type.\nOwned POKéMON only.", "List by type.\nOwned POKéMON only.", "Select the POKéDEX listing mode.",
        "Select the POKéDEX mode.", "Execute search/switch."];

    private string[] Choices(int field) => field switch
    {
        0 => NameGroups, 1 => Colors, 2 or 3 => Types, 4 => OrderNames,
        5 => nationalUnlocked() ? ModeNames : [ModeNames[0]], _ => []
    };
    private PokedexSearchView SearchView() => new(_searchTop, _searchField, _searchOption, _searchOption >= 0,
        Enumerable.Range(0, 6).Select(i => Choices(i)[_searchValues[i]]).ToArray(),
        _searchOption >= 0 ? Choices(_searchField) : [],
        _searchField < 0 ? TopHints[_searchTop] : FieldHints[_searchField], SearchNotice, _searchProgress);

    private void OpenSearch()
    {
        Array.Clear(_searchValues);
        _searchValues[4] = (int)_settings.Order;
        _searchValues[5] = (int)_settings.Mode;
        _searchTop = 0;
        _searchField = _searchOption = -1;
        _searchProgress = PokedexSearchProgress.Editing;
        BeginSearchScreen(PokedexPage.Search, "SE_PC_LOGIN", "SE_SELECT");
    }

    private bool HandleSearch(PokedexCommand command)
    {
        if (_searchProgress != PokedexSearchProgress.Editing)
            return ConfirmSearchOutcome(command);
        if (_searchOption >= 0)
        {
            if (command is PokedexCommand.Up or PokedexCommand.Down)
                _searchOption = Math.Clamp(_searchOption + (command == PokedexCommand.Down ? 1 : -1), 0, Choices(_searchField).Length - 1);
            else if (command == PokedexCommand.Cancel) _searchOption = -1;
            else if (command == PokedexCommand.Confirm)
            {
                _searchValues[_searchField] = _searchOption;
                _searchOption = -1;
            }
            else return false;
        }
        else if (_searchField < 0)
        {
            if (command is PokedexCommand.Left or PokedexCommand.Right)
                _searchTop = Math.Clamp(_searchTop + (command == PokedexCommand.Right ? 1 : -1), 0, 2);
            else if (command == PokedexCommand.Cancel || command == PokedexCommand.Confirm && _searchTop == 2)
            { BeginSearchScreen(PokedexPage.List, "SE_PC_OFF"); return true; }
            else if (command is PokedexCommand.Confirm or PokedexCommand.Down && _searchTop != 2)
                _searchField = _searchTop == 0 ? 0 : 4;
            else return false;
        }
        else if (command == PokedexCommand.Cancel) _searchField = -1;
        else if (command is PokedexCommand.Up or PokedexCommand.Down or PokedexCommand.Left or PokedexCommand.Right)
        {
            int[] vertical = _searchTop == 0
                ? (nationalUnlocked() ? [0, 1, _searchField == 3 ? 3 : 2, 4, 5, 6] : [0, 1, _searchField == 3 ? 3 : 2, 4, 6])
                : (nationalUnlocked() ? [4, 5, 6] : [4, 6]);
            if (command == PokedexCommand.Left && _searchField == 3) _searchField = 2;
            else if (command == PokedexCommand.Right && _searchField == 2) _searchField = 3;
            else if (command is PokedexCommand.Up or PokedexCommand.Down)
            {
                int index = Array.IndexOf(vertical, _searchField) + (command == PokedexCommand.Down ? 1 : -1);
                _searchField = index < 0 ? -1 : vertical[Math.Min(index, vertical.Length - 1)];
            }
            else return false;
        }
        else if (command == PokedexCommand.Confirm)
        {
            if (_searchField < 6) _searchOption = _searchValues[_searchField];
            else
            {
                var selected = new PokedexSettings((PokedexMode)_searchValues[5], (PokedexOrder)_searchValues[4]);
                if (_searchTop == 1)
                {
                    ApplySettings(selected);
                    BeginSearchScreen(PokedexPage.List, "SE_PC_OFF");
                    return true;
                }
                string letters = NameGroups[_searchValues[0]];
                bool anyName = _searchValues[0] == 0;
                string? color = _searchValues[1] == 0 ? null : "BODY_COLOR_" + Colors[_searchValues[1]];
                var query = new PokedexSearch(anyName ? null : letters[0], anyName ? null : letters[^1], color,
                    "TYPE_" + Types[_searchValues[2]], "TYPE_" + Types[_searchValues[3]]);
                BeginSearchQuery(selected, query);
                return true;
            }
        }
        else return false;
        Changed("SE_SELECT");
        return true;
    }

    private IEnumerable<PokedexSpecies> Domain() => ViewSettings.Mode == PokedexMode.National && nationalUnlocked()
        ? catalog.National.Values.OrderBy(x => x.NationalNumber) : catalog.Regional;

    private (HashSet<int> Seen, HashSet<int> Caught) Flags()
    {
        var dex = history();
        HashSet<int> Project(IEnumerable<SpeciesId> ids) => ids.Select(id =>
            catalog.TrySpecies(id, out var entry) ? entry.NationalNumber : 0).Where(x => x != 0).ToHashSet();
        return (Project(dex is null ? [] : dex.Seen), Project(dex is null ? [] : dex.Caught));
    }

    private void Rebuild()
    {
        var flags = Flags();
        _regionalSeen = catalog.Regional.Count(x => flags.Seen.Contains(x.NationalNumber));
        _regionalCaught = catalog.Regional.Count(x => flags.Caught.Contains(x.NationalNumber));
        _nationalSeen = flags.Seen.Count;
        _nationalCaught = flags.Caught.Count;
        var domain = Domain().ToArray();
        var admitted = domain.Select(x => x.NationalNumber).ToHashSet();
        IEnumerable<PokedexSpecies> entries;
        var settings = ViewSettings;
        if (settings.Order == PokedexOrder.Numerical)
        {
            // National numerical lists start at the first seen entry; regional
            // lists retain unseen gaps from regional no.1. Both end at last seen.
            int first = settings.Mode == PokedexMode.National && nationalUnlocked()
                ? Array.FindIndex(domain, x => flags.Seen.Contains(x.NationalNumber)) : 0;
            int last = Array.FindLastIndex(domain, x => flags.Seen.Contains(x.NationalNumber));
            entries = first < 0 || last < first ? [] : domain.Skip(first).Take(last - first + 1);
        }
        else
        {
            string sourceOrder = settings.Order == PokedexOrder.Alphabetical ? "Alphabetical"
                : settings.Order is PokedexOrder.Heaviest or PokedexOrder.Lightest ? "Weight" : "Height";
            IEnumerable<int> numbers = catalog.Orders[sourceOrder];
            if (settings.Order is PokedexOrder.Heaviest or PokedexOrder.Tallest) numbers = numbers.Reverse();
            entries = numbers.Where(admitted.Contains).Where(number => settings.Order == PokedexOrder.Alphabetical
                ? flags.Seen.Contains(number) : flags.Caught.Contains(number)).Select(catalog.Entry);
        }
        if (_search is { } query)
        {
            entries = entries.Where(x => flags.Seen.Contains(x.NationalNumber));
            if (query.FirstLetterFrom is { } low) entries = entries.Where(x => char.ToUpperInvariant(x.Name[0]) >= char.ToUpperInvariant(low));
            if (query.FirstLetterTo is { } high) entries = entries.Where(x => char.ToUpperInvariant(x.Name[0]) <= char.ToUpperInvariant(high));
            if (query.Color is { } color) entries = entries.Where(x => x.Color == color);
            string[] types = new[] { query.Type1, query.Type2 }.OfType<string>().Where(x => x != "TYPE_NONE").ToArray();
            if (types.Length == 1) entries = entries.Where(x => flags.Caught.Contains(x.NationalNumber) && x.Types.Contains(types[0]));
            if (types.Length == 2) entries = entries.Where(x => flags.Caught.Contains(x.NationalNumber) &&
                (x.Types[0] == types[0] && x.Types[^1] == types[1] || x.Types[0] == types[1] && x.Types[^1] == types[0]));
        }
        _rows = entries.Select(x => new PokedexRow(x.NationalNumber,
            settings.Mode == PokedexMode.National && nationalUnlocked() ? x.NationalNumber : x.RegionalNumber!.Value,
            x.SpeciesId, flags.Seen.Contains(x.NationalNumber) ? x.Name : "----------",
            flags.Seen.Contains(x.NationalNumber), flags.Caught.Contains(x.NationalNumber))).ToArray();
        _selection = Math.Clamp(_selection, 0, Math.Max(0, _rows.Length - 1));
    }

    private PokedexInfo? Info()
    {
        if (_page is not (PokedexPage.Info or PokedexPage.Area or PokedexPage.Cry or PokedexPage.Size) ||
            _rows.Length == 0 || !_rows[_selection].Seen) return null;
        var row = _rows[_selection];
        var entry = catalog.Entry(row.NationalNumber);
        return new(entry.SpeciesId, entry.NationalNumber, row.DisplayNumber, entry.Name, row.Caught,
            row.Caught ? entry.Category : null, row.Caught ? entry.Description : null,
            row.Caught ? entry.HeightDecimeters : null, row.Caught ? entry.WeightHectograms : null,
            entry.PokemonScale, entry.PokemonOffset, entry.TrainerScale, entry.TrainerOffset);
    }

    private void Changed(string? sound, string? precedingSound = null)
    {
        _sound = sound;
        _precedingSound = precedingSound;
        _revision++;
    }
}
