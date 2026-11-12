using Emerald.Core;

namespace Emerald.Application;

public enum PokedexMode002 { Regional, National }
public enum PokedexOrder002 { Numerical, Alphabetical, Heaviest, Lightest, Tallest, Smallest }
public enum PokedexPage002 { Closed, List, Info, Area, Cry, Size, Search, Results, StartMenu }
public enum PokedexCommand002 { Up, Down, Left, Right, Confirm, Cancel, Start, Select }
public sealed record PokedexSettings002(PokedexMode002 Mode = PokedexMode002.Regional,
    PokedexOrder002 Order = PokedexOrder002.Numerical);
public sealed record PokedexSearch002(char? FirstLetterFrom = null, char? FirstLetterTo = null,
    string? Color = null, string? Type1 = null, string? Type2 = null);
public sealed record PokedexRow002(int NationalNumber, int DisplayNumber, ushort SpeciesId,
    string Name, bool Seen, bool Caught);
public sealed record PokedexInfo002(ushort SpeciesId, int NationalNumber, int DisplayNumber, string Name,
    bool Caught, string? Category, string? Description, int? HeightDecimeters, int? WeightHectograms,
    int PokemonScale, int PokemonOffset, int TrainerScale, int TrainerOffset);
public sealed record PokedexView002(PokedexPage002 Page, PokedexSettings002 Settings,
    IReadOnlyList<PokedexRow002> Rows, int Selection, int Seen, int Caught,
    PokedexInfo002? Info, long Revision, long CrySequence, string? Sound, bool NationalUnlocked)
{
    public int InfoTab { get; init; }
    public int MenuSelection { get; init; }
    public bool SearchResults { get; init; }
    public int RegionalSeen { get; init; }
    public int RegionalCaught { get; init; }
    public int ScrollOffset { get; init; }
    public int MenuOffset { get; init; }
    public int ListAnimationTick002 { get; init; }
    public int WheelRotation002 { get; init; }
    public int ScrollSpeed002 { get; init; }
    public int ScrollTicks002 { get; init; }
    public bool ScrollWaiting002 { get; init; }
    public PokedexSearchView002? Search { get; init; }
    public PokedexHabitatView002? Habitat { get; init; }
    public PokedexInfoTransitionView002? InfoTransition002 { get; init; }
    public long CryStopSequence002 { get; init; }
    public bool? CryArrowActive002 { get; init; }
    public long CryControlTick002 { get; init; }
    public long CryDelayedRestartSequence002 { get; init; }
    public PokedexAreaGlowView002? AreaGlow002 { get; init; }
    public PokedexHabitatMarker002? PlayerMarker002 { get; init; }
    public string? PrecedingSound { get; init; }
}

public sealed record PokedexSearchView002(int Top, int Field, int Option, bool Editing,
    IReadOnlyList<string> Values, IReadOnlyList<string> Choices, string Description, string? Notice,
    PokedexSearchProgress002 Progress);

/// <summary>Transient view over the existing acquisition owner. Viewing, sorting
/// and cries never mutate encounter/capture history, party, items or RNG.</summary>
public sealed partial class PokedexSession002(PokedexCatalog002 catalog, Func<PokedexState?> history,
    Func<bool> nationalUnlocked, PokedexSettings002? initialSettings = null,
    Func<int, PokedexHabitatView002>? habitat = null, Action<PokedexSettings002>? rememberSettings = null,
    Func<bool>? isCryPlaying = null, Func<bool>? isEffectPlaying = null,
    Func<PokedexHabitatMarker002?>? playerMarker = null)
{
    private PokedexSettings002 _settings = initialSettings ?? new();
    private PokedexSettings002? _resultSettings;
    private PokedexPage002 _page;
    private PokedexRow002[] _rows = [];
    private int _selection, _mainSelection, _infoTab, _menuSelection, _scrollOffset, _scrollTick, _menuOffset;
    private int _regionalSeen, _regionalCaught, _nationalSeen, _nationalCaught;
    private long _revision, _crySequence;
    private int _listAnimationTick002;
    private int _wheelCorrection002, _mainWheelCorrection002;
    private int _scrollSpeed002, _scrollDuration002, _scrollSign002;
    private bool _scrollWaiting002, _listUpHeld002, _listDownHeld002, _listUpPressed002, _listDownPressed002;
    private string? _sound;
    private string? _precedingSound;
    private PokedexSearch002? _search;
    private int _searchTop, _searchField = -1, _searchOption = -1;
    private readonly int[] _searchValues = new int[6];
    private PokedexHabitatView002? _habitat;
    public bool IsOpen => _page != PokedexPage002.Closed;
    public PokedexSettings002 Settings => _settings;
    private PokedexSettings002 ViewSettings => _resultSettings ?? _settings;
    public PokedexView002 Snapshot
    {
        get
        {
            bool national = nationalUnlocked();
            return new(_page, ViewSettings, Array.AsReadOnly(_rows), _selection,
                national ? _nationalSeen : _regionalSeen, national ? _nationalCaught : _regionalCaught,
                Info(), _revision, _crySequence, _sound, national)
            {
                InfoTab = _infoTab, MenuSelection = _menuSelection, SearchResults = _search is not null && _page != PokedexPage002.Search,
                RegionalSeen = _regionalSeen, RegionalCaught = _regionalCaught,
                ScrollOffset = _scrollOffset, MenuOffset = _menuOffset, ListAnimationTick002 = _listAnimationTick002,
                WheelRotation002 = (SourcePokedexMotion002.WheelRotation(_selection, _scrollOffset) + _wheelCorrection002) & 255,
                ScrollSpeed002 = _scrollSpeed002, ScrollTicks002 = _scrollTick, ScrollWaiting002 = _scrollWaiting002,
                Search = _page == PokedexPage002.Search ? SearchView() : null,
                Habitat = _page == PokedexPage002.Area ? _habitat : null,
                InfoTransition002 = InfoTransition002, CryStopSequence002 = _cryStopSequence002,
                CryArrowActive002 = _cryArrowActive002, CryControlTick002 = _cryControlTick002,
                CryDelayedRestartSequence002 = _cryDelayedRestartSequence002,
                AreaGlow002 = _page == PokedexPage002.Area ? _areaGlow002?.Snapshot : null,
                PlayerMarker002 = _page == PokedexPage002.Area ? _playerMarker002 : null, PrecedingSound = _precedingSound
            };
        }
    }

    public bool Open()
    {
        if (IsOpen || history() is not { Obtained: true }) return false;
        if (_settings.Mode == PokedexMode002.National && !nationalUnlocked())
            _settings = _settings with { Mode = PokedexMode002.Regional };
        _search = null;
        _resultSettings = null;
        _scrollOffset = _scrollTick = _menuOffset = _listAnimationTick002 = 0;
        _infoTab = 0;
        ResetListScroll002();
        SetHeldListInput002(false, false);
        _selection = _mainSelection;
        _wheelCorrection002 = _mainWheelCorrection002;
        Rebuild();
        _page = PokedexPage002.List;
        Changed("SE_PC_LOGIN");
        return true;
    }

    public void Configure(PokedexSettings002 settings)
    {
        if (!IsOpen || _infoTransitionPhase002 is not null) throw new InvalidOperationException("The Pokédex is not ready.");
        ApplySettings002(settings);
        _page = PokedexPage002.List;
        Changed("SE_SELECT");
    }

    private void ApplySettings002(PokedexSettings002 settings)
    {
        if (!Enum.IsDefined(settings.Mode) || !Enum.IsDefined(settings.Order) ||
            settings.Mode == PokedexMode002.National && !nationalUnlocked())
            throw new InvalidOperationException("National Pokédex is not unlocked or the setting is invalid.");
        _settings = settings;
        rememberSettings?.Invoke(_settings);
        _search = null;
        _resultSettings = null;
        Rebuild();
        _mainSelection = _selection = _listAnimationTick002 = 0;
        _mainWheelCorrection002 = _wheelCorrection002 = 0;
        ResetListScroll002();
    }

    public int Search(PokedexSearch002 query)
    {
        if (!IsOpen || _infoTransitionPhase002 is not null) throw new InvalidOperationException("The Pokédex is not ready.");
        if (query.FirstLetterFrom is { } from && query.FirstLetterTo is { } to && from > to)
            throw new ArgumentException("Invalid source letter group.", nameof(query));
        PrepareSearchResults002(query);
        _page = PokedexPage002.Results;
        Changed(_rows.Length == 0 ? "SE_FAILURE" : "SE_SELECT");
        return _rows.Length;
    }

    private void PrepareSearchResults002(PokedexSearch002 query)
    {
        _resultSettings ??= _settings;
        _search = query;
        Rebuild();
        _selection = 0;
        _wheelCorrection002 = 0;
        _listAnimationTick002 = 0;
        ResetListScroll002();
    }

    public void Tick()
    {
        bool up = _listUpHeld002 || _listUpPressed002;
        bool down = _listDownHeld002 || _listDownPressed002;
        _listUpPressed002 = _listDownPressed002 = false;
        bool transitioning = TickInfoTransition002();
        TickCryPlayback002();
        TickAreaGlow002();
        if (transitioning || TickSearchQuery002()) return;
        if(_page is PokedexPage002.List or PokedexPage002.Results or PokedexPage002.StartMenu)
            _listAnimationTick002=(_listAnimationTick002+1)&31;
        int target = _page == PokedexPage002.StartMenu ? (_search is null ? 80 : 96) : 0;
        bool slidingMenu = _menuOffset != target;
        if (_menuOffset < target) _menuOffset = Math.Min(target, _menuOffset + 8);
        else if (_menuOffset > target) _menuOffset = Math.Max(target, _menuOffset - 8);
        if (_scrollWaiting002)
        {
            // Native WaitForScroll has a separate callback frame after timer0.
            // It returns to the input task; it does not process held keys yet.
            if (_scrollTick > 0) AdvanceListScroll002();
            else _scrollWaiting002 = false;
            return;
        }
        if (slidingMenu || _page is not (PokedexPage002.List or PokedexPage002.Results)) return;
        if (up && _selection > 0) BeginListScroll002(-1);
        else if (down && _selection < _rows.Length - 1) BeginListScroll002(1);
        else _scrollSpeed002 = 0;
    }

    /// <summary>Physical held state, sampled by the existing 60Hz UI clock.
    /// OS key-repeat events never determine list speed or consume game RNG.</summary>
    public void SetHeldListInput002(bool up, bool down)
    {
        // Preserve a tap delivered between two UI frames. Busy callbacks discard
        // its edge; holding through completion still uses current physical state.
        _listUpPressed002 |= up && !_listUpHeld002;
        _listDownPressed002 |= down && !_listDownHeld002;
        _listUpHeld002 = up; _listDownHeld002 = down;
    }

    private void BeginListScroll002(int direction)
    {
        // Effective classic pokedex.c sScrollTimers: four rows per speed tier.
        _scrollDuration002 = (_scrollSpeed002 / 4) switch { 0 => 8, 1 => 4, 2 => 2, _ => 1 };
        _selection += direction;
        RememberMainList002();
        _scrollSign002 = direction;
        _scrollTick = _scrollDuration002;
        _scrollWaiting002 = true;
        AdvanceListScroll002(); // TryDoPokedexScroll calls this before returning.
        _scrollSpeed002 = Math.Min(12, _scrollSpeed002 + 1);
        Changed("SE_DEX_SCROLL");
    }

    private void AdvanceListScroll002()
    {
        _scrollTick--;
        _scrollOffset = _scrollSign002 * (16 - 16 * (_scrollDuration002 - _scrollTick) / _scrollDuration002);
    }

    private void ResetListScroll002()
    {
        _scrollSpeed002 = _scrollDuration002 = _scrollSign002 = _scrollOffset = _scrollTick = 0;
        _scrollWaiting002 = false;
        _listUpPressed002 = _listDownPressed002 = false;
    }

    private void RememberMainList002()
    {
        if (_search is not null) return;
        _mainSelection = _selection;
        _mainWheelCorrection002 = _wheelCorrection002;
    }

    public bool Handle(long revision, PokedexCommand002 command)
    {
        if (!IsOpen || revision != _revision) return false;
        if (_infoTransitionPhase002 is not null)
            return command == PokedexCommand002.Confirm && CryAcceptsPlaybackDuringFade002 && HandleSubPage(command);
        switch (_page)
        {
            case PokedexPage002.List:
            case PokedexPage002.Results:
                if (_scrollWaiting002 || _menuOffset > 0) return false;
                if (command is PokedexCommand002.Up or PokedexCommand002.Down or PokedexCommand002.Left or PokedexCommand002.Right)
                {
                    if (_rows.Length == 0 || _scrollTick > 0) return false;
                    int delta = command switch
                    {
                        PokedexCommand002.Down => 1, PokedexCommand002.Up => -1,
                        PokedexCommand002.Right => 7, _ => -7
                    };
                    int next = Math.Clamp(_selection + delta, 0, _rows.Length - 1);
                    if (next == _selection) return false;
                    if (Math.Abs(delta) == 1)
                    {
                        BeginListScroll002(delta);
                        return true;
                    }
                    _selection = next;
                    RememberMainList002();
                    _scrollSpeed002 = 0;
                    Changed(Math.Abs(delta) == 1 ? "SE_DEX_SCROLL" : "SE_DEX_PAGE");
                    return true;
                }
                else if (command == PokedexCommand002.Confirm)
                {
                    if (_scrollTick > 0 || _rows.Length == 0 || !_rows[_selection].Seen) return false;
                    BeginInfoTransition002(PokedexInfoTransitionKind002.Open, "SE_PIN");
                    return true;
                }
                else if (command == PokedexCommand002.Cancel)
                {
                    if (_page == PokedexPage002.Results) ReturnToMain();
                    else Close();
                    return true;
                }
                else if (command == PokedexCommand002.Select && _page == PokedexPage002.List)
                {
                    OpenSearch();
                    return true;
                }
                else if (command == PokedexCommand002.Start)
                {
                    _page = PokedexPage002.StartMenu;
                    _menuSelection = 0;
                }
                else return false;
                break;
            case PokedexPage002.Info:
                return HandleInfo(command);
            case PokedexPage002.Area:
            case PokedexPage002.Cry:
            case PokedexPage002.Size:
                return HandleSubPage(command);
            case PokedexPage002.Search:
                return HandleSearch(command);
            case PokedexPage002.StartMenu:
                return HandleStartMenu(command);
            default: return false;
        }
        Changed("SE_SELECT");
        return true;
    }

    private bool HandleInfo(PokedexCommand002 command)
    {
        if (command == PokedexCommand002.Cancel)
        {
            BeginInfoTransition002(PokedexInfoTransitionKind002.ReturnToList, "SE_PC_OFF");
            return true;
        }
        if (command == PokedexCommand002.Confirm)
        {
            if (_infoTab == 3) return HandleInfo(PokedexCommand002.Cancel);
            return OpenSubPage(PokedexPage002.Area + _infoTab, "SE_PIN");
        }
        if (command is PokedexCommand002.Left or PokedexCommand002.Right)
        {
            int next = Math.Clamp(_infoTab + (command == PokedexCommand002.Right ? 1 : -1), 0, 3);
            if (next == _infoTab) return false;
            _infoTab = next;
            Changed("SE_DEX_PAGE");
            return true;
        }
        if (command is not (PokedexCommand002.Up or PokedexCommand002.Down)) return false;
        int direction = command == PokedexCommand002.Down ? 1 : -1;
        for (int index = _selection + direction; index >= 0 && index < _rows.Length; index += direction)
        {
            if (!_rows[index].Seen) continue;
            _nextInfoSelection002 = index;
            BeginInfoTransition002(PokedexInfoTransitionKind002.Scroll, "SE_DEX_SCROLL");
            return true;
        }
        return false;
    }

    private bool HandleSubPage(PokedexCommand002 command)
    {
        if (command == PokedexCommand002.Cancel)
            return OpenSubPage(PokedexPage002.Info, _page == PokedexPage002.Area ? "SE_DEX_PAGE" : "SE_PC_OFF");
        if (command == PokedexCommand002.Confirm && _page == PokedexPage002.Cry)
        {
            PressCryPlayback002();
            return true;
        }
        if (command == PokedexCommand002.Left)
            return OpenSubPage(_page - 1, "SE_DEX_PAGE");
        if (command == PokedexCommand002.Right && _page != PokedexPage002.Size)
        {
            // The classic Area screen tests owned before opening Cry via Right.
            // The direct Cry tab in Info remains available for a seen species.
            if (_page == PokedexPage002.Area && !_rows[_selection].Caught)
            { Changed("SE_FAILURE"); return true; }
            return OpenSubPage(_page + 1, "SE_DEX_PAGE");
        }
        return false;
    }

    private bool OpenSubPage(PokedexPage002 next, string sound)
    {
        if (next == PokedexPage002.Size && !_rows[_selection].Caught)
        { Changed("SE_FAILURE"); return true; }
        BeginSubPage002(next, sound);
        return true;
    }

    private bool HandleStartMenu(PokedexCommand002 command)
    {
        int last = _search is null ? 3 : 4;
        if (command is PokedexCommand002.Up or PokedexCommand002.Down)
            _menuSelection = Math.Clamp(_menuSelection + (command == PokedexCommand002.Down ? 1 : -1), 0, last);
        else if (command is PokedexCommand002.Start or PokedexCommand002.Cancel)
            _page = _search is null ? PokedexPage002.List : PokedexPage002.Results;
        else if (command == PokedexCommand002.Confirm)
        {
            if (_menuSelection == last) { Close(); return true; }
            if (_menuSelection == 3) { ReturnToMain(); return true; }
            if (_menuSelection == 1) _selection = 0;
            if (_menuSelection == 2) _selection = Math.Max(0, _rows.Length - 1);
            if (_menuSelection is 1 or 2) _wheelCorrection002 = 0;
            RememberMainList002();
            _page = _search is null ? PokedexPage002.List : PokedexPage002.Results;
        }
        else return false;
        Changed("SE_SELECT");
        return true;
    }

    private void Close() => BeginInfoTransition002(PokedexInfoTransitionKind002.Close, "SE_PC_OFF");

    private void CompleteClose002()
    {
        // Closing from search restores the main-list backup, as the source does.
        // Temporary result filters do not become this adventure's settings.
        rememberSettings?.Invoke(_settings);
        _page = PokedexPage002.Closed;
        ResetListScroll002();
        SetHeldListInput002(false, false);
        Changed(null);
    }

    private void ReturnToMain()
        => BeginSearchScreen002(PokedexPage002.List, "SE_TRUCK_DOOR");

    private void RestoreMainList002()
    {
        _resultSettings = null;
        _search = null;
        _selection = _mainSelection;
        _wheelCorrection002 = _mainWheelCorrection002;
        Rebuild();
        _listAnimationTick002 = 0;
        ResetListScroll002();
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
    private PokedexSearchView002 SearchView() => new(_searchTop, _searchField, _searchOption, _searchOption >= 0,
        Enumerable.Range(0, 6).Select(i => Choices(i)[_searchValues[i]]).ToArray(),
        _searchOption >= 0 ? Choices(_searchField) : [],
        _searchField < 0 ? TopHints[_searchTop] : FieldHints[_searchField], SearchNotice002, _searchProgress002);

    private void OpenSearch()
    {
        Array.Clear(_searchValues);
        _searchValues[4] = (int)_settings.Order;
        _searchValues[5] = (int)_settings.Mode;
        _searchTop = 0;
        _searchField = _searchOption = -1;
        _searchProgress002 = PokedexSearchProgress002.Editing;
        BeginSearchScreen002(PokedexPage002.Search, "SE_PC_LOGIN", "SE_SELECT");
    }

    private bool HandleSearch(PokedexCommand002 command)
    {
        if (_searchProgress002 != PokedexSearchProgress002.Editing)
            return ConfirmSearchOutcome002(command);
        if (_searchOption >= 0)
        {
            if (command is PokedexCommand002.Up or PokedexCommand002.Down)
                _searchOption = Math.Clamp(_searchOption + (command == PokedexCommand002.Down ? 1 : -1), 0, Choices(_searchField).Length - 1);
            else if (command == PokedexCommand002.Cancel) _searchOption = -1;
            else if (command == PokedexCommand002.Confirm)
            {
                _searchValues[_searchField] = _searchOption;
                _searchOption = -1;
            }
            else return false;
        }
        else if (_searchField < 0)
        {
            if (command is PokedexCommand002.Left or PokedexCommand002.Right)
                _searchTop = Math.Clamp(_searchTop + (command == PokedexCommand002.Right ? 1 : -1), 0, 2);
            else if (command == PokedexCommand002.Cancel || command == PokedexCommand002.Confirm && _searchTop == 2)
            { BeginSearchScreen002(PokedexPage002.List, "SE_PC_OFF"); return true; }
            else if (command is PokedexCommand002.Confirm or PokedexCommand002.Down && _searchTop != 2)
                _searchField = _searchTop == 0 ? 0 : 4;
            else return false;
        }
        else if (command == PokedexCommand002.Cancel) _searchField = -1;
        else if (command is PokedexCommand002.Up or PokedexCommand002.Down or PokedexCommand002.Left or PokedexCommand002.Right)
        {
            int[] vertical = _searchTop == 0
                ? (nationalUnlocked() ? [0, 1, _searchField == 3 ? 3 : 2, 4, 5, 6] : [0, 1, _searchField == 3 ? 3 : 2, 4, 6])
                : (nationalUnlocked() ? [4, 5, 6] : [4, 6]);
            if (command == PokedexCommand002.Left && _searchField == 3) _searchField = 2;
            else if (command == PokedexCommand002.Right && _searchField == 2) _searchField = 3;
            else if (command is PokedexCommand002.Up or PokedexCommand002.Down)
            {
                int index = Array.IndexOf(vertical, _searchField) + (command == PokedexCommand002.Down ? 1 : -1);
                _searchField = index < 0 ? -1 : vertical[Math.Min(index, vertical.Length - 1)];
            }
            else return false;
        }
        else if (command == PokedexCommand002.Confirm)
        {
            if (_searchField < 6) _searchOption = _searchValues[_searchField];
            else
            {
                var selected = new PokedexSettings002((PokedexMode002)_searchValues[5], (PokedexOrder002)_searchValues[4]);
                if (_searchTop == 1)
                {
                    ApplySettings002(selected);
                    BeginSearchScreen002(PokedexPage002.List, "SE_PC_OFF");
                    return true;
                }
                string letters = NameGroups[_searchValues[0]];
                bool anyName = _searchValues[0] == 0;
                string? color = _searchValues[1] == 0 ? null : "BODY_COLOR_" + Colors[_searchValues[1]];
                var query = new PokedexSearch002(anyName ? null : letters[0], anyName ? null : letters[^1], color,
                    "TYPE_" + Types[_searchValues[2]], "TYPE_" + Types[_searchValues[3]]);
                BeginSearchQuery002(selected, query);
                return true;
            }
        }
        else return false;
        Changed("SE_SELECT");
        return true;
    }

    private IEnumerable<PokedexSpecies002> Domain() => ViewSettings.Mode == PokedexMode002.National && nationalUnlocked()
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
        IEnumerable<PokedexSpecies002> entries;
        var settings = ViewSettings;
        if (settings.Order == PokedexOrder002.Numerical)
        {
            // National numerical lists start at the first seen entry; regional
            // lists retain unseen gaps from regional no.1. Both end at last seen.
            int first = settings.Mode == PokedexMode002.National && nationalUnlocked()
                ? Array.FindIndex(domain, x => flags.Seen.Contains(x.NationalNumber)) : 0;
            int last = Array.FindLastIndex(domain, x => flags.Seen.Contains(x.NationalNumber));
            entries = first < 0 || last < first ? [] : domain.Skip(first).Take(last - first + 1);
        }
        else
        {
            string sourceOrder = settings.Order == PokedexOrder002.Alphabetical ? "Alphabetical"
                : settings.Order is PokedexOrder002.Heaviest or PokedexOrder002.Lightest ? "Weight" : "Height";
            IEnumerable<int> numbers = catalog.Orders[sourceOrder];
            if (settings.Order is PokedexOrder002.Heaviest or PokedexOrder002.Tallest) numbers = numbers.Reverse();
            entries = numbers.Where(admitted.Contains).Where(number => settings.Order == PokedexOrder002.Alphabetical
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
        _rows = entries.Select(x => new PokedexRow002(x.NationalNumber,
            settings.Mode == PokedexMode002.National && nationalUnlocked() ? x.NationalNumber : x.RegionalNumber!.Value,
            x.SpeciesId, flags.Seen.Contains(x.NationalNumber) ? x.Name : "----------",
            flags.Seen.Contains(x.NationalNumber), flags.Caught.Contains(x.NationalNumber))).ToArray();
        _selection = Math.Clamp(_selection, 0, Math.Max(0, _rows.Length - 1));
    }

    private PokedexInfo002? Info()
    {
        if (_page is not (PokedexPage002.Info or PokedexPage002.Area or PokedexPage002.Cry or PokedexPage002.Size) ||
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
