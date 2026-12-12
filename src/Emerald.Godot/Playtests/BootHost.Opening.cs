using Emerald.Application;
using Godot;

public partial class BootHost
{
    private bool TestingOpening => _startupValidation is "opening-repeat" or "opening-auto" or "opening-layout"
        or "opening-journey" or "opening-cry" or "opening-reveal";

    private int _openingCheckTicks;
    private bool _awaitingRestart;
    private bool _restarted;
    private bool _sentSkip;
    private bool _returnedFromMenu;
    private readonly HashSet<OpeningScene> _seenScenes = [];

    private void DriveOpeningCheck(OpeningSequence opening, FrontendPhase phase)
    {
        if (++_openingCheckTicks > 11_000)
            throw new InvalidOperationException($"Opening check stalled at {opening.Scene}.");

        if ((opening.Scene == OpeningScene.Journey) != opening.JourneyActive)
            throw new InvalidOperationException("Journey viewport outlived its shot.");

        if (phase == FrontendPhase.Opening)
        {
            if (_awaitingRestart)
            {
                if (opening.Scene != OpeningScene.Copyright || opening.MusicPlaying || opening.EffectPlaying)
                    throw new InvalidOperationException("Replay retained a title cue.");
                _awaitingRestart = false;
                _restarted = true;
                _seenScenes.Clear();
            }
            _seenScenes.Add(opening.Scene);
            bool skip = _startupValidation switch
            {
                "opening-journey" => opening.Scene == OpeningScene.Journey && opening.SceneTick == 228,
                "opening-cry" => opening.Scene == OpeningScene.Rayquaza && opening.SceneTick == 25,
                "opening-reveal" => false,
                _ => !_restarted && opening.Scene == OpeningScene.Expansion && opening.SceneTick == 79
            };
            if (skip)
            {
                if (_startupValidation == "opening-cry" && !opening.EffectPlaying)
                    throw new InvalidOperationException("The skip test missed the cry.");
                ProofAction(GameAction001.Start);
                _sentSkip = true;
            }
            return;
        }

        if (opening.TitleLeaving)
            return;
        if (_sentSkip || (_returnedFromMenu && opening.TitleReady))
        {
            if (!opening.TitleReady || !opening.MusicPlaying || opening.CurrentMusic != "mus_title" || opening.EffectPlaying)
                throw new InvalidOperationException("Skip did not hand audio and input to the title.");
            _sentSkip = false;
        }
        if (!opening.TitleReady)
        {
            if ((_startupValidation == "opening-reveal" || _returnedFromMenu) && opening.SceneTick == 44)
            {
                ProofAction(GameAction001.A);
                _sentSkip = true;
            }
            return;
        }

        if (!_restarted && _startupValidation is ("opening-repeat" or "opening-auto"))
        {
            if (!_awaitingRestart)
            {
                _awaitingRestart = true;
                if (_startupValidation == "opening-repeat")
                    ProofAction(GameAction001.B);
            }
            return;
        }
        if (_restarted && (!_seenScenes.Contains(OpeningScene.Journey) || !_seenScenes.Contains(OpeningScene.Rayquaza)))
            throw new InvalidOperationException("The replay bypassed a required scene.");
        if (!_returnedFromMenu && _startupValidation == "opening-layout" && CheckOpeningLayout(opening))
            return;
        if (!CaptureBeforeInput(_returnedFromMenu ? "returned-title" : "title"))
            ProofAction(_returnedFromMenu ? GameAction001.A : GameAction001.Start);
    }

    private static readonly Vector2I[] OpeningSizes = [new(1013, 821), new(1536, 865), new(1240, 900)];
    private int _resizeTick;

    private bool CheckOpeningLayout(OpeningSequence opening)
    {
        int step = _resizeTick / 12;
        if (step >= OpeningSizes.Length)
            return false;
        int age = _resizeTick++ % 12;
        if (age == 0)
            GetWindow().Size = OpeningSizes[step];
        if (age != 10)
            return true;

        var physical = GetViewport().GetStretchTransform() * opening.GetGlobalTransformWithCanvas();
        var window = (Vector2)GetWindow().Size;
        var margin = (window - physical.Scale * opening.Size) / 2;
        if (!physical.Scale.IsEqualApprox(physical.Scale.Round()) ||
            !Mathf.IsEqualApprox(physical.Scale.X, physical.Scale.Y) ||
            margin.X < -.01f || margin.Y < -.01f || (margin - physical.Origin).Length() > 1)
            throw new InvalidOperationException($"Opening layout failed in {window} at {physical}.");
        GD.Print($"OPENING_FIT {window} scale {physical.Scale} margins {margin}");
        CaptureStartup($"fit-{step}");
        return true;
    }

    private void CheckMenuHandoff(FrontendPhase phase)
    {
        if (phase != FrontendPhase.MainMenu || _opening is not
            {
                Visible: false, MusicPlaying: false,
                EffectPlaying: false, JourneyActive: false
            })
            throw new InvalidOperationException($"Opening kept control in {phase}.");

        if (!_returnedFromMenu)
        {
            _returnedFromMenu = true;
            ProofAction(GameAction001.B);
            return;
        }

        FinishStartupProof("OPENING_RETURNED_TO_MENU", exit: true);
    }
}
