using Emerald.Application;
using Godot;

public partial class BootHost
{
    private static readonly int ControlCount = Enum.GetValues<GameAction001>().Length;
    private bool _controls;
    private bool _bindingCapture;
    private int _controlSelection;

    public override void _Input(InputEvent input)
    {
        if (!_ready || _finishing || input is not InputEventKey key)
            return;

        if (ProductControls001.HandleWindowShortcut(key))
        {
            GetViewport().SetInputAsHandled();
            return;
        }

        // Leave text entry to the focused LineEdit while the code dialog is open.
        if (_codeDialog is { Visible: true } dialog)
        {
            dialog.HandleEscape(key);
            return;
        }

        var snapshot = _session.Snapshot;
        if (!key.Pressed || (key.Echo && snapshot.Phase != FrontendPhase.NameEntry))
            return;

        try
        {
            Key code = key.PhysicalKeycode != Key.None ? key.PhysicalKeycode : key.Keycode;
            if (IsFrontendReplay)
                RecordReplayInput(snapshot.Tick, code, key.Unicode);

            if (snapshot.Phase == FrontendPhase.NameEntry)
                HandleNameEntry(code, key);
            else if (_bindingCapture)
                CaptureBinding(code);
            else
            {
                var action = ResolveFrontendAction(code, snapshot.Phase);
                if (HandleDeveloperFrontend(action))
                {
                    GetViewport().SetInputAsHandled();
                    return;
                }
                if (!HandleOriginalOpeningInput012(action))
                    HandleMenuAction(action, snapshot.Phase);
            }

            GetViewport().SetInputAsHandled();
            Render();
        }
        catch (Exception error)
        {
            Fail(error);
        }
    }

    private void HandleNameEntry(Key code, InputEventKey key)
    {
        if (code == Key.Backspace)
            _naming.Backspace();
        else if (code == Key.Enter)
        {
            if (_naming.Submit())
                _session.SubmitName(_naming.Name);
            else
                _notice = "PLEASE TYPE YOUR NAME";
        }
        else if (!key.CtrlPressed && !key.AltPressed && !key.MetaPressed &&
            key.Unicode <= char.MaxValue && char.IsLetterOrDigit((char)key.Unicode))
        {
            _notice = _naming.Type((char)key.Unicode) ? "" : "MAXIMUM 7 CHARACTERS";
        }
    }

    private void CaptureBinding(Key code)
    {
        if (code == Key.Escape)
        {
            _bindingCapture = false;
            _notice = "CANCELLED";
            return;
        }

        try
        {
            _bindings = _bindings.Rebind((GameAction001)_controlSelection, code.ToString());
            _bindingCapture = false;
            _notice = "KEY UPDATED";
        }
        catch (InvalidDataException)
        {
            _notice = "KEY IN USE / RESERVED";
        }
    }

    private GameAction001? ResolveFrontendAction(Key code, FrontendPhase phase)
    {
        var action = _bindings.Resolve(code.ToString());
        if (_session.Options.ButtonMode == ButtonMode001.LEqualsA && action == GameAction001.L)
            return GameAction001.A;
        if (_session.Options.ButtonMode != ButtonMode001.LR || phase != FrontendPhase.Options)
            return action;

        return action switch
        {
            GameAction001.L => GameAction001.Left,
            GameAction001.R => GameAction001.Right,
            _ => action
        };
    }

    private void HandleMenuAction(GameAction001? action, FrontendPhase phase)
    {
        if (_controls)
            HandleControls(action);
        else if (phase == FrontendPhase.Options)
            HandleOptions(action);
        else if (action is GameAction001.Up or GameAction001.Left)
            _session.Navigate(-1);
        else if (action is GameAction001.Down or GameAction001.Right)
            _session.Navigate(1);
        else if (action is GameAction001.A or GameAction001.Start)
            _session.Confirm();
        else if (action == GameAction001.B)
            _session.Cancel();
    }

    private void HandleControls(GameAction001? action)
    {
        switch (action)
        {
            case GameAction001.Up:
                _controlSelection = (_controlSelection + ControlCount - 1) % ControlCount;
                break;
            case GameAction001.Down:
                _controlSelection = (_controlSelection + 1) % ControlCount;
                break;
            case GameAction001.A or GameAction001.Start:
                _bindingCapture = true;
                _notice = "";
                break;
            case GameAction001.B:
                _controls = false;
                SavePreferences();
                break;
        }
    }

    private void HandleOptions(GameAction001? action)
    {
        switch (action)
        {
            case GameAction001.Up:
                _session.MoveOption(-1);
                break;
            case GameAction001.Down:
                _session.MoveOption(1);
                break;
            case GameAction001.Left:
                _session.ChangeOption(-1);
                break;
            case GameAction001.Right:
                _session.ChangeOption(1);
                break;
            case GameAction001.A or GameAction001.Start:
                ConfirmOption();
                break;
            case GameAction001.B:
                _session.Cancel();
                SavePreferences();
                break;
        }
    }

    private void ConfirmOption()
    {
        switch (_session.OptionSelection)
        {
            case FrontendSession.ControlsOptionIndex:
                _controls = true;
                _controlSelection = 0;
                _notice = "";
                break;
            case FrontendSession.EnterCodeOptionIndex:
                OpenDeveloperCode();
                break;
            case FrontendSession.SaveOptionIndex:
                _session.Cancel();
                SavePreferences();
                break;
            default:
                _session.ChangeOption(1);
                break;
        }
    }
}
