namespace Emerald.Application;

public enum PokedexInfoTransitionKind002 { Open, Scroll, ReturnToList, SubPage, SearchScreen, Close }
public enum PokedexInfoTransitionPhase002 { Moving, FadingOut, Loading, FadingIn, WaitingForCry, Finishing }

public sealed record PokedexInfoTransitionView002(PokedexInfoTransitionKind002 Kind, PokedexInfoTransitionPhase002 Phase,
    int Tick, int CenterX, int CenterY, int BackgroundFade, int OtherSpriteFade)
{
    public PokedexPage002? Destination { get; init; }
    public bool DestinationLoading { get; init; }
    public bool DestinationBar { get; init; }
}

public sealed partial class PokedexSession002
{
    private const int ListCenterX002 = 96, ListCenterY002 = 80;
    private const int InfoCenterX002 = 48, InfoCenterY002 = 56;
    private const int MoveTicks002 = ListCenterX002 - InfoCenterX002;
    private PokedexInfoTransitionKind002 _infoTransitionKind002;
    private PokedexInfoTransitionPhase002? _infoTransitionPhase002;
    private int _infoTransitionTick002, _infoLoadStartTick002, _nextInfoSelection002;
    private PokedexPage002 _subPageFrom002, _subPageTo002;
    private PokedexPage002 _searchScreenTo002;
    private bool _searchExitDelay002;
    private SourcePaletteFade005? _infoTransitionFade002;
    private int _cryRepeatDelay002, _cryOverrideCountdown002;
    private long _cryStopSequence002;
    private long _cryControlTick002, _cryDelayedRestartSequence002;
    private bool? _cryArrowActive002;
    private SourcePokedexAreaGlow002? _areaGlow002;
    private bool _areaGlowStarted002;
    private Emerald.Core.PokedexHabitatMarker002? _playerMarker002;

    private void TickAreaGlow002()
    {
        if (_page != PokedexPage002.Area) return;
        if (_areaGlowStarted002) { _areaGlowStarted002 = false; return; }
        bool loading = _infoTransitionPhase002 == PokedexInfoTransitionPhase002.Loading;
        bool waitingForHandler = _infoTransitionPhase002 == PokedexInfoTransitionPhase002.FadingIn &&
            _infoTransitionTick002 - _infoLoadStartTick002 < SubPageFadeStart002 + 3;
        if (loading || waitingForHandler) return;
        _areaGlow002?.Tick();
    }

    private PokedexInfoTransitionView002? InfoTransition002 => _infoTransitionPhase002 is { } phase
        ? new(_infoTransitionKind002, phase, _infoTransitionTick002,
            phase == PokedexInfoTransitionPhase002.Moving ? Math.Max(InfoCenterX002, ListCenterX002 - _infoTransitionTick002) : InfoCenterX002,
            phase == PokedexInfoTransitionPhase002.Moving ? Math.Max(InfoCenterY002, ListCenterY002 - _infoTransitionTick002) : InfoCenterY002,
            phase == PokedexInfoTransitionPhase002.Loading ? 16 : _infoTransitionFade002!.Background,
            phase == PokedexInfoTransitionPhase002.Loading ? 16 : _infoTransitionFade002!.Sprites)
        {
            Destination = _infoTransitionKind002 switch
            {
                PokedexInfoTransitionKind002.SubPage => _subPageTo002,
                PokedexInfoTransitionKind002.SearchScreen => _searchScreenTo002,
                _ => null
            },
            DestinationLoading = _infoTransitionKind002 == PokedexInfoTransitionKind002.SubPage &&
                (phase == PokedexInfoTransitionPhase002.FadingIn ||
                    phase == PokedexInfoTransitionPhase002.Loading &&
                    _infoTransitionTick002 - _infoLoadStartTick002 >= SubPageLoadOffset002),
            DestinationBar = _infoTransitionKind002 == PokedexInfoTransitionKind002.SubPage &&
                phase == PokedexInfoTransitionPhase002.Loading &&
                _infoTransitionTick002 - _infoLoadStartTick002 >= SubPageLoadOffset002 +
                    (_subPageTo002 == PokedexPage002.Area ? 1 : 2)
        }
        : null;

    // Area's child task reports its result before the parent selects the next
    // loader. The other pages switch directly after the outgoing fade.
    private int SubPageLoadOffset002 => _subPageFrom002 == PokedexPage002.Area ? 3 : 1;
    private int SubPageFadeStart002 => SubPageLoadOffset002 + (_subPageTo002 switch
    {
        PokedexPage002.Info => 6,
        PokedexPage002.Area => 16, // Original map and glow loader states, with projected data ready.
        PokedexPage002.Cry => 11, // Waveform uses three callbacks and meter uses two.
        PokedexPage002.Size => 7,
        _ => throw new InvalidOperationException("Invalid Pokédex subpage transition.")
    });

    private void BeginInfoTransition002(PokedexInfoTransitionKind002 kind, string sound, string? precedingSound = null)
    {
        _infoTransitionKind002 = kind;
        _infoTransitionPhase002 = kind == PokedexInfoTransitionKind002.Open
            ? PokedexInfoTransitionPhase002.Moving
            : PokedexInfoTransitionPhase002.FadingOut;
        _infoTransitionTick002 = 1;
        _infoTransitionFade002 = new(0, 16);
        // CB2_Pokedex animates sprites and updates the fade after the confirm task.
        bool nextCallback = kind == PokedexInfoTransitionKind002.SubPage && _subPageFrom002 == PokedexPage002.Area ||
            kind == PokedexInfoTransitionKind002.SearchScreen && _searchExitDelay002;
        if (!nextCallback)
            _infoTransitionFade002.Tick();
        Changed(sound, precedingSound);
    }

    private void BeginSearchScreen002(PokedexPage002 next, string sound, string? precedingSound = null)
    {
        _searchScreenTo002 = next;
        _searchExitDelay002 = _page == PokedexPage002.Search;
        BeginInfoTransition002(PokedexInfoTransitionKind002.SearchScreen, sound, precedingSound);
    }

    private void BeginSubPage002(PokedexPage002 next, string sound)
    {
        _subPageFrom002 = _page;
        _subPageTo002 = next;
        BeginInfoTransition002(PokedexInfoTransitionKind002.SubPage, sound);
    }

    private bool CryAcceptsPlaybackDuringFade002 =>
        _infoTransitionKind002 == PokedexInfoTransitionKind002.SubPage &&
        _infoTransitionPhase002 == PokedexInfoTransitionPhase002.FadingIn &&
        _subPageTo002 == PokedexPage002.Cry &&
        _infoTransitionTick002 - _infoLoadStartTick002 >= SubPageFadeStart002 + 3;

    private void TickCryPlayback002()
    {
        if (_page != PokedexPage002.Cry ||
            _infoTransitionPhase002 is not null && !CryAcceptsPlaybackDuringFade002) return;
        _cryControlTick002++;
        if (_cryRepeatDelay002 > 0) _cryRepeatDelay002--;
        bool restarting = _cryOverrideCountdown002 > 0 && --_cryOverrideCountdown002 == 0;
        if (restarting) _cryDelayedRestartSequence002 = ++_crySequence;
        bool active = restarting || isCryPlaying?.Invoke() == true;
        if (!restarting && _cryArrowActive002 == active) return;
        _cryArrowActive002 = active;
        Changed(null);
    }

    private void PressCryPlayback002()
    {
        // The input callback lights the arrow even if the replay delay rejects A.
        _cryArrowActive002 = true;
        if (_cryRepeatDelay002 == 0 && _cryOverrideCountdown002 == 0)
        {
            _cryRepeatDelay002 = 4;
            if (isCryPlaying?.Invoke() == true)
            {
                _cryStopSequence002++;
                _cryOverrideCountdown002 = 2;
            }
            else _crySequence++;
        }
        Changed(null);
    }

    private void StartInfoLoad002()
    {
        _infoTransitionPhase002 = PokedexInfoTransitionPhase002.Loading;
        _infoLoadStartTick002 = _infoTransitionTick002;
        if (_infoTransitionKind002 != PokedexInfoTransitionKind002.Scroll) return;
        int distance = _nextInfoSelection002 - _selection;
        // TryDoInfoScreenScroll advances the wheel one entry even across unseen rows.
        _wheelCorrection002 = (_wheelCorrection002 + 16 * (Math.Sign(distance) - distance)) & 255;
        _selection = _nextInfoSelection002;
        RememberMainList002();
    }

    private void EndInfoTransition002()
    {
        _infoTransitionPhase002 = null;
        _infoTransitionFade002 = null;
    }

    private bool TickInfoTransition002()
    {
        if (_infoTransitionPhase002 is not { } phase) return false;
        _infoTransitionTick002++;
        var fade = _infoTransitionFade002!;

        switch (phase)
        {
            case PokedexInfoTransitionPhase002.Moving:
                if (_infoTransitionTick002 <= MoveTicks002)
                    fade.Tick();
                else
                    StartInfoLoad002();
                break;

            case PokedexInfoTransitionPhase002.FadingOut:
                if (fade.Active) fade.Tick();
                else if (_infoTransitionKind002 == PokedexInfoTransitionKind002.Close)
                {
                    CompleteClose002();
                    EndInfoTransition002();
                }
                else StartInfoLoad002();
                break;

            case PokedexInfoTransitionPhase002.Loading:
                // Open creates its loader in the current task pass. Scroll
                // switches callbacks after teardown, so its loader starts a tick later.
                // Return goes through the list loader, which starts its fade at state 4.
                int fadeStart = _infoTransitionKind002 switch
                {
                    PokedexInfoTransitionKind002.Scroll => 7,
                    PokedexInfoTransitionKind002.SubPage => SubPageFadeStart002,
                    // Search creates its child task before the fade. On exit,
                    // the parent starts the list loader after observing task teardown.
                    PokedexInfoTransitionKind002.SearchScreen =>
                        _searchScreenTo002 == PokedexPage002.Search ? 2 : _searchExitDelay002 ? 6 : 5,
                    _ => 6
                };
                int loadAge = _infoTransitionTick002 - _infoLoadStartTick002;
                if (loadAge == fadeStart)
                {
                    _infoTransitionFade002 = new(16, 0);
                    _infoTransitionFade002.Tick();
                }
                else if (loadAge == fadeStart + 1)
                {
                    if (_infoTransitionKind002 == PokedexInfoTransitionKind002.ReturnToList)
                    {
                        _page = _search is null ? PokedexPage002.List : PokedexPage002.Results;
                        _listAnimationTick002 = 0;
                        ResetListScroll002();
                    }
                    else if (_infoTransitionKind002 == PokedexInfoTransitionKind002.SubPage)
                    {
                        _page = _subPageTo002;
                        if (_page != PokedexPage002.Info) _infoTab = _page - PokedexPage002.Area;
                        if (_page == PokedexPage002.Area)
                        {
                            _habitat = habitat?.Invoke(_rows[_selection].NationalNumber);
                            _playerMarker002 = playerMarker?.Invoke();
                            _areaGlow002 = new(_habitat?.Cells.Count > 0, _habitat?.Markers.Count > 0);
                            _areaGlowStarted002 = true;
                        }
                        if (_page == PokedexPage002.Cry)
                        {
                            _cryRepeatDelay002 = _cryOverrideCountdown002 = 0;
                            _cryArrowActive002 = null; // The loader begins with the native BG palette.
                        }
                    }
                    else if (_infoTransitionKind002 == PokedexInfoTransitionKind002.SearchScreen)
                        ShowSearchDestination002(_searchScreenTo002);
                    else
                        _page = PokedexPage002.Info;
                    _infoTransitionPhase002 = PokedexInfoTransitionPhase002.FadingIn;
                    fade.Tick();
                }
                break;

            case PokedexInfoTransitionPhase002.FadingIn:
                if (fade.Active)
                    fade.Tick();
                else if (_infoTransitionKind002 == PokedexInfoTransitionKind002.ReturnToList)
                    EndInfoTransition002();
                else if (_infoTransitionKind002 == PokedexInfoTransitionKind002.SubPage)
                {
                    if (_page == PokedexPage002.Info)
                        _infoTransitionPhase002 = PokedexInfoTransitionPhase002.Finishing;
                    else
                        EndInfoTransition002();
                }
                else if (_infoTransitionKind002 == PokedexInfoTransitionKind002.SearchScreen)
                {
                    if (_page == PokedexPage002.Search)
                        _infoTransitionPhase002 = PokedexInfoTransitionPhase002.Finishing;
                    else
                        EndInfoTransition002();
                }
                else
                {
                    _crySequence++;
                    _infoTransitionPhase002 = PokedexInfoTransitionPhase002.WaitingForCry;
                }
                break;

            case PokedexInfoTransitionPhase002.WaitingForCry:
                if (isCryPlaying?.Invoke() != true)
                    _infoTransitionPhase002 = PokedexInfoTransitionPhase002.Finishing;
                break;

            case PokedexInfoTransitionPhase002.Finishing:
                EndInfoTransition002();
                break;
        }
        Changed(null);
        return true;
    }
}
