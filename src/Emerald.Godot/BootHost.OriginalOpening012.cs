using Emerald.Application;
using Godot;

public partial class BootHost
{
    private OriginalOpening012? _originalOpening012;
    private bool _openingSkipped;

    private void InitializeOriginalOpening012()
    {
        _originalOpening012 = new();
        _canvas.OriginalOpening012 = true;
        AddChild(_originalOpening012);
        _originalOpening012.Resize(Size);
    }

    private bool HandleOriginalOpeningInput012(GameAction001? action)
    {
        if (_originalOpening012 is not {} opening) return false;
        switch (_session.Snapshot.Phase)
        {
            case FrontendPhase.Opening:
                if (action is not null && opening.SkipOpening())
                {
                    _openingSkipped = true;
                    _session.Confirm();
                }
                return true;
            case FrontendPhase.Title:
                if (opening.TitleLeaving) return true;
                if (!opening.TitleReady && action is GameAction001.A or GameAction001.B or GameAction001.Start or GameAction001.Select)
                    opening.SkipTitleReveal();
                else if (opening.TitleReady && action is GameAction001.A or GameAction001.Start)
                    opening.LeaveTitle();
                return true;
            default:
                return _canvas.BirchInputLocked012;
        }
    }

    private bool ProcessOriginalOpening012()
    {
        if (_originalOpening012 is not {} opening) return false;
        var phase = _session.Snapshot.Phase;
        if (phase is FrontendPhase.Opening or FrontendPhase.Title)
        {
            if (opening.Step())
            {
                if (phase == FrontendPhase.Title && opening.TitleRepeating)
                {
                    _session.ReplayOpeningFromTitle();
                    opening.Restart();
                }
                else _session.Confirm();
                Render();
            }
            else if (_replay || _startupValidation is not null)
            {
                if (phase == FrontendPhase.Opening && opening.CanSkipOpening)
                    Send(Enum.Parse<Key>(_bindings.Start));
                if (phase == FrontendPhase.Title && opening.TitleReady)
                {
                    if (_startupValidation is not null && CaptureBeforeInput("title")) return true;
                    Send(Enum.Parse<Key>(_bindings.Start));
                }
            }
            return true;
        }

        if (phase is FrontendPhase.Dialogue or FrontendPhase.Gender or FrontendPhase.NameEntry
            or FrontendPhase.NameConfirmation or FrontendPhase.ReadyForTruck)
        {
            if (_canvas.BirchCue012 is {} cue) opening.PlayEffect(cue);
            if (_canvas.IsBirchShrink012) opening.FadeMusic(1-_canvas.BirchTick012/48f);
            if (_canvas.BirchInputLocked012)
            {
                _canvas.TickBirch012();
                _canvas.QueueRedraw();
                return true;
            }
            _canvas.TickBirch012();
        }
        return false;
    }

    private void RenderOriginalOpening012(FrontendSnapshot snapshot, bool phaseChanged)
    {
        if (_originalOpening012 is not {} opening) return;
        opening.Visible = snapshot.Phase is FrontendPhase.Opening or FrontendPhase.Title;
        if (phaseChanged)
        {
            if (snapshot.Phase==FrontendPhase.Title)
            {
                opening.EnterTitle(_openingSkipped);
                _openingSkipped = false;
            }
            else if (snapshot.Phase is FrontendPhase.MainMenu or FrontendPhase.ContinueRequested)
                opening.PlayMusic(null);
            else if (snapshot.Phase==FrontendPhase.Dialogue)
                opening.PlayMusic("mus_route122");
        }
        _canvas.ObserveBirch012(snapshot);
    }
}
