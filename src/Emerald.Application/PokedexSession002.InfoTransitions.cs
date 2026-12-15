namespace Emerald.Application;

public enum PokedexInfoTransitionKind { Open, Scroll, ReturnToList, SubPage, SearchScreen, Close }
public enum PokedexInfoTransitionPhase { Moving, FadingOut, Loading, FadingIn, WaitingForCry, Finishing }

public sealed record PokedexInfoTransitionView(PokedexInfoTransitionKind Kind, PokedexInfoTransitionPhase Phase,
    int Tick, int CenterX, int CenterY, int BackgroundFade, int OtherSpriteFade)
{
    public PokedexPage? Destination { get; init; }
    public bool DestinationLoading { get; init; }
    public bool DestinationBar { get; init; }
}

public sealed partial class PokedexSession
{
    private const int ListCenterX = 96, ListCenterY = 80;
    private const int InfoCenterX = 48, InfoCenterY = 56;
    private const int MoveTicks = ListCenterX - InfoCenterX;
    private PokedexInfoTransitionKind _infoTransitionKind;
    private PokedexInfoTransitionPhase? _infoTransitionPhase;
    private int _infoTransitionTick, _infoLoadStartTick, _nextInfoSelection;
    private PokedexPage _subPageFrom, _subPageTo;
    private PokedexPage _searchScreenTo;
    private bool _searchExitDelay;
    private SourcePaletteFade? _infoTransitionFade;
    private int _cryRepeatDelay, _cryOverrideCountdown;
    private long _cryStopSequence;
    private long _cryControlTick, _cryDelayedRestartSequence;
    private bool? _cryArrowActive;
    private SourcePokedexAreaGlow? _areaGlow;
    private bool _areaGlowStarted;
    private PokedexHabitatMarker? _playerMarker;

    private void TickAreaGlow()
    {
        if (_page != PokedexPage.Area) return;
        if (_areaGlowStarted) { _areaGlowStarted = false; return; }
        bool loading = _infoTransitionPhase == PokedexInfoTransitionPhase.Loading;
        bool waitingForHandler = _infoTransitionPhase == PokedexInfoTransitionPhase.FadingIn &&
            _infoTransitionTick - _infoLoadStartTick < SubPageFadeStart + 3;
        if (loading || waitingForHandler) return;
        _areaGlow?.Tick();
    }

    private PokedexInfoTransitionView? InfoTransition => _infoTransitionPhase is { } phase
        ? new(_infoTransitionKind, phase, _infoTransitionTick,
            phase == PokedexInfoTransitionPhase.Moving ? Math.Max(InfoCenterX, ListCenterX - _infoTransitionTick) : InfoCenterX,
            phase == PokedexInfoTransitionPhase.Moving ? Math.Max(InfoCenterY, ListCenterY - _infoTransitionTick) : InfoCenterY,
            phase == PokedexInfoTransitionPhase.Loading ? 16 : _infoTransitionFade!.Background,
            phase == PokedexInfoTransitionPhase.Loading ? 16 : _infoTransitionFade!.Sprites)
        {
            Destination = _infoTransitionKind switch
            {
                PokedexInfoTransitionKind.SubPage => _subPageTo,
                PokedexInfoTransitionKind.SearchScreen => _searchScreenTo,
                _ => null
            },
            DestinationLoading = _infoTransitionKind == PokedexInfoTransitionKind.SubPage &&
                (phase == PokedexInfoTransitionPhase.FadingIn ||
                    phase == PokedexInfoTransitionPhase.Loading &&
                    _infoTransitionTick - _infoLoadStartTick >= SubPageLoadOffset),
            DestinationBar = _infoTransitionKind == PokedexInfoTransitionKind.SubPage &&
                phase == PokedexInfoTransitionPhase.Loading &&
                _infoTransitionTick - _infoLoadStartTick >= SubPageLoadOffset +
                    (_subPageTo == PokedexPage.Area ? 1 : 2)
        }
        : null;

    // Area's child task reports its result before the parent selects the next
    // loader. The other pages switch directly after the outgoing fade.
    private int SubPageLoadOffset => _subPageFrom == PokedexPage.Area ? 3 : 1;
    private int SubPageFadeStart => SubPageLoadOffset + (_subPageTo switch
    {
        PokedexPage.Info => 6,
        PokedexPage.Area => 16, // Original map and glow loader states, with projected data ready.
        PokedexPage.Cry => 11, // Waveform uses three callbacks and meter uses two.
        PokedexPage.Size => 7,
        _ => throw new InvalidOperationException("Invalid Pokédex subpage transition.")
    });

    private void BeginInfoTransition(PokedexInfoTransitionKind kind, string sound, string? precedingSound = null)
    {
        _infoTransitionKind = kind;
        _infoTransitionPhase = kind == PokedexInfoTransitionKind.Open
            ? PokedexInfoTransitionPhase.Moving
            : PokedexInfoTransitionPhase.FadingOut;
        _infoTransitionTick = 1;
        _infoTransitionFade = new(0, 16);
        // CB2_Pokedex animates sprites and updates the fade after the confirm task.
        bool nextCallback = kind == PokedexInfoTransitionKind.SubPage && _subPageFrom == PokedexPage.Area ||
            kind == PokedexInfoTransitionKind.SearchScreen && _searchExitDelay;
        if (!nextCallback)
            _infoTransitionFade.Tick();
        Changed(sound, precedingSound);
    }

    private void BeginSearchScreen(PokedexPage next, string sound, string? precedingSound = null)
    {
        _searchScreenTo = next;
        _searchExitDelay = _page == PokedexPage.Search;
        BeginInfoTransition(PokedexInfoTransitionKind.SearchScreen, sound, precedingSound);
    }

    private void BeginSubPage(PokedexPage next, string sound)
    {
        _subPageFrom = _page;
        _subPageTo = next;
        BeginInfoTransition(PokedexInfoTransitionKind.SubPage, sound);
    }

    private bool CryAcceptsPlaybackDuringFade =>
        _infoTransitionKind == PokedexInfoTransitionKind.SubPage &&
        _infoTransitionPhase == PokedexInfoTransitionPhase.FadingIn &&
        _subPageTo == PokedexPage.Cry &&
        _infoTransitionTick - _infoLoadStartTick >= SubPageFadeStart + 3;

    private void TickCryPlayback()
    {
        if (_page != PokedexPage.Cry ||
            _infoTransitionPhase is not null && !CryAcceptsPlaybackDuringFade) return;
        _cryControlTick++;
        if (_cryRepeatDelay > 0) _cryRepeatDelay--;
        bool restarting = _cryOverrideCountdown > 0 && --_cryOverrideCountdown == 0;
        if (restarting) _cryDelayedRestartSequence = ++_crySequence;
        bool active = restarting || isCryPlaying?.Invoke() == true;
        if (!restarting && _cryArrowActive == active) return;
        _cryArrowActive = active;
        Changed(null);
    }

    private void PressCryPlayback()
    {
        // The input callback lights the arrow even if the replay delay rejects A.
        _cryArrowActive = true;
        if (_cryRepeatDelay == 0 && _cryOverrideCountdown == 0)
        {
            _cryRepeatDelay = 4;
            if (isCryPlaying?.Invoke() == true)
            {
                _cryStopSequence++;
                _cryOverrideCountdown = 2;
            }
            else _crySequence++;
        }
        Changed(null);
    }

    private void StartInfoLoad()
    {
        _infoTransitionPhase = PokedexInfoTransitionPhase.Loading;
        _infoLoadStartTick = _infoTransitionTick;
        if (_infoTransitionKind != PokedexInfoTransitionKind.Scroll) return;
        int distance = _nextInfoSelection - _selection;
        // TryDoInfoScreenScroll advances the wheel one entry even across unseen rows.
        _wheelCorrection = (_wheelCorrection + 16 * (Math.Sign(distance) - distance)) & 255;
        _selection = _nextInfoSelection;
        RememberMainList();
    }

    private void EndInfoTransition()
    {
        _infoTransitionPhase = null;
        _infoTransitionFade = null;
    }

    private bool TickInfoTransition()
    {
        if (_infoTransitionPhase is not { } phase) return false;
        _infoTransitionTick++;
        var fade = _infoTransitionFade!;

        switch (phase)
        {
            case PokedexInfoTransitionPhase.Moving:
                if (_infoTransitionTick <= MoveTicks)
                    fade.Tick();
                else
                    StartInfoLoad();
                break;

            case PokedexInfoTransitionPhase.FadingOut:
                if (fade.Active) fade.Tick();
                else if (_infoTransitionKind == PokedexInfoTransitionKind.Close)
                {
                    CompleteClose();
                    EndInfoTransition();
                }
                else StartInfoLoad();
                break;

            case PokedexInfoTransitionPhase.Loading:
                // Open creates its loader in the current task pass. Scroll
                // switches callbacks after teardown, so its loader starts a tick later.
                // Return goes through the list loader, which starts its fade at state 4.
                int fadeStart = _infoTransitionKind switch
                {
                    PokedexInfoTransitionKind.Scroll => 7,
                    PokedexInfoTransitionKind.SubPage => SubPageFadeStart,
                    // Search creates its child task before the fade. On exit,
                    // the parent starts the list loader after observing task teardown.
                    PokedexInfoTransitionKind.SearchScreen =>
                        _searchScreenTo == PokedexPage.Search ? 2 : _searchExitDelay ? 6 : 5,
                    _ => 6
                };
                int loadAge = _infoTransitionTick - _infoLoadStartTick;
                if (loadAge == fadeStart)
                {
                    _infoTransitionFade = new(16, 0);
                    _infoTransitionFade.Tick();
                }
                else if (loadAge == fadeStart + 1)
                {
                    if (_infoTransitionKind == PokedexInfoTransitionKind.ReturnToList)
                    {
                        _page = _search is null ? PokedexPage.List : PokedexPage.Results;
                        _listAnimationTick = 0;
                        ResetListScroll();
                    }
                    else if (_infoTransitionKind == PokedexInfoTransitionKind.SubPage)
                    {
                        _page = _subPageTo;
                        if (_page != PokedexPage.Info) _infoTab = _page - PokedexPage.Area;
                        if (_page == PokedexPage.Area)
                        {
                            _habitat = habitat?.Invoke(_rows[_selection].NationalNumber);
                            _playerMarker = playerMarker?.Invoke();
                            _areaGlow = new(_habitat?.Cells.Count > 0, _habitat?.Markers.Count > 0);
                            _areaGlowStarted = true;
                        }
                        if (_page == PokedexPage.Cry)
                        {
                            _cryRepeatDelay = _cryOverrideCountdown = 0;
                            _cryArrowActive = null; // The loader begins with the native BG palette.
                        }
                    }
                    else if (_infoTransitionKind == PokedexInfoTransitionKind.SearchScreen)
                        ShowSearchDestination(_searchScreenTo);
                    else
                        _page = PokedexPage.Info;
                    _infoTransitionPhase = PokedexInfoTransitionPhase.FadingIn;
                    fade.Tick();
                }
                break;

            case PokedexInfoTransitionPhase.FadingIn:
                if (fade.Active)
                    fade.Tick();
                else if (_infoTransitionKind == PokedexInfoTransitionKind.ReturnToList)
                    EndInfoTransition();
                else if (_infoTransitionKind == PokedexInfoTransitionKind.SubPage)
                {
                    if (_page == PokedexPage.Info)
                        _infoTransitionPhase = PokedexInfoTransitionPhase.Finishing;
                    else
                        EndInfoTransition();
                }
                else if (_infoTransitionKind == PokedexInfoTransitionKind.SearchScreen)
                {
                    if (_page == PokedexPage.Search)
                        _infoTransitionPhase = PokedexInfoTransitionPhase.Finishing;
                    else
                        EndInfoTransition();
                }
                else
                {
                    _crySequence++;
                    _infoTransitionPhase = PokedexInfoTransitionPhase.WaitingForCry;
                }
                break;

            case PokedexInfoTransitionPhase.WaitingForCry:
                if (isCryPlaying?.Invoke() != true)
                    _infoTransitionPhase = PokedexInfoTransitionPhase.Finishing;
                break;

            case PokedexInfoTransitionPhase.Finishing:
                EndInfoTransition();
                break;
        }
        Changed(null);
        return true;
    }
}
