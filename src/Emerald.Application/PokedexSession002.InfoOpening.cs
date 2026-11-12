namespace Emerald.Application;

public enum PokedexInfoOpeningPhase002 { Moving, Loading, FadingIn, WaitingForCry, Finishing }

public sealed record PokedexInfoOpeningView002(PokedexInfoOpeningPhase002 Phase, int Tick, int CenterX, int CenterY,
    int BackgroundFade, int OtherSpriteFade);

public sealed partial class PokedexSession002
{
    private const int ListCenterX002 = 96, ListCenterY002 = 80;
    private const int InfoCenterX002 = 48, InfoCenterY002 = 56;
    private const int MoveTicks002 = ListCenterX002 - InfoCenterX002;
    private const int BeginInfoFadeTick002 = MoveTicks002 + 7;
    private const int ShowInfoTick002 = BeginInfoFadeTick002 + 1;

    private PokedexInfoOpeningPhase002? _infoOpeningPhase002;
    private int _infoOpeningTick002;
    private SourcePaletteFade005? _infoOpeningFade002;

    private PokedexInfoOpeningView002? InfoOpening002 => _infoOpeningPhase002 is { } phase
        ? new(phase, _infoOpeningTick002, Math.Max(InfoCenterX002, ListCenterX002 - _infoOpeningTick002),
            Math.Max(InfoCenterY002, ListCenterY002 - _infoOpeningTick002),
            phase == PokedexInfoOpeningPhase002.Loading ? 16 : _infoOpeningFade002!.Background,
            phase == PokedexInfoOpeningPhase002.Loading ? 16 : _infoOpeningFade002!.Sprites)
        : null;

    private void BeginInfoOpening002()
    {
        _infoTab = 0;
        _infoOpeningPhase002 = PokedexInfoOpeningPhase002.Moving;
        _infoOpeningTick002 = 1;
        _infoOpeningFade002 = new(0, 16);
        // CB2_Pokedex animates sprites and updates the fade after the confirm task.
        _infoOpeningFade002.Tick();
        Changed("SE_PIN");
    }

    private bool TickInfoOpening002()
    {
        if (_infoOpeningPhase002 is not { } phase) return false;
        _infoOpeningTick002++;
        var fade = _infoOpeningFade002!;

        switch (phase)
        {
            case PokedexInfoOpeningPhase002.Moving:
                if (_infoOpeningTick002 <= MoveTicks002)
                    fade.Tick();
                else
                    _infoOpeningPhase002 = PokedexInfoOpeningPhase002.Loading;
                break;

            case PokedexInfoOpeningPhase002.Loading:
                // Task_LoadInfoScreen states 0–6 retain only the selected OBJ.
                // State 6 starts the fade and state 7 enables the info BGs.
                if (_infoOpeningTick002 == BeginInfoFadeTick002)
                {
                    _infoOpeningFade002 = new(16, 0);
                    _infoOpeningFade002.Tick();
                }
                else if (_infoOpeningTick002 == ShowInfoTick002)
                {
                    _page = PokedexPage002.Info;
                    _infoOpeningPhase002 = PokedexInfoOpeningPhase002.FadingIn;
                    fade.Tick();
                }
                break;

            case PokedexInfoOpeningPhase002.FadingIn:
                if (fade.Active)
                    fade.Tick();
                else
                {
                    _crySequence++;
                    _infoOpeningPhase002 = PokedexInfoOpeningPhase002.WaitingForCry;
                }
                break;

            case PokedexInfoOpeningPhase002.WaitingForCry:
                if (isCryPlaying?.Invoke() != true)
                    _infoOpeningPhase002 = PokedexInfoOpeningPhase002.Finishing;
                break;

            case PokedexInfoOpeningPhase002.Finishing:
                _infoOpeningPhase002 = null;
                _infoOpeningFade002 = null;
                break;
        }
        Changed(null);
        return true;
    }
}
