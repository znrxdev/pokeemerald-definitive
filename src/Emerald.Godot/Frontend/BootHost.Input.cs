using Emerald.Application;
using Godot;

public partial class BootHost
{
    private static readonly int ControlCount = Enum.GetValues<GameAction>().Length;
    private bool _controls;
    private bool _bindingCapture;
    private int _controlSelection;

    public override void _Input(InputEvent input)
    {
        if (!_ready || _finishing)
            return;
        if (input is InputEventJoypadButton && _session.Snapshot.Phase == FrontendPhase.Options)
        {
            GetViewport().SetInputAsHandled();
            if (_codeDialog is not { Visible: true } && OptionsController.Translate(input, _bindings, _bindingCapture) is { } menuKey)
                _Input(menuKey);
            return;
        }
        if (input is not InputEventKey key)
            return;

        if (ProductControls.HandleWindowShortcut(key))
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
                if (!HandleOpeningInput(action))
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
            _bindings = _bindings.Rebind((GameAction)_controlSelection, code.ToString());
            _bindingCapture = false;
            _notice = "KEY UPDATED";
        }
        catch (InvalidDataException)
        {
            _notice = "KEY IN USE / RESERVED";
        }
    }

    private GameAction? ResolveFrontendAction(Key code, FrontendPhase phase)
    {
        var action = _bindings.Resolve(code.ToString());
        if (_session.Options.ButtonMode == ButtonMode.LEqualsA && action == GameAction.L)
            return GameAction.A;
        if (_session.Options.ButtonMode != ButtonMode.LR || phase != FrontendPhase.Options)
            return action;

        return action switch
        {
            GameAction.L => GameAction.Left,
            GameAction.R => GameAction.Right,
            _ => action
        };
    }

    private void HandleMenuAction(GameAction? action, FrontendPhase phase)
    {
        if (_controls)
            HandleControls(action);
        else if (phase == FrontendPhase.Options)
            HandleOptions(action);
        else if (action is GameAction.Up or GameAction.Left)
            _session.Navigate(-1);
        else if (action is GameAction.Down or GameAction.Right)
            _session.Navigate(1);
        else if (action is GameAction.A or GameAction.Start)
            _session.Confirm();
        else if (action == GameAction.B)
            _session.Cancel();
    }

    private void HandleControls(GameAction? action)
    {
        switch (action)
        {
            case GameAction.Up:
                _controlSelection = (_controlSelection + ControlCount - 1) % ControlCount;
                break;
            case GameAction.Down:
                _controlSelection = (_controlSelection + 1) % ControlCount;
                break;
            case GameAction.A or GameAction.Start:
                _bindingCapture = true;
                _notice = "";
                break;
            case GameAction.B:
                _controls = false;
                SavePreferences();
                break;
        }
    }

    private void HandleOptions(GameAction? action)
    {
        if (_session.ControlResetPending)
        {
            if (action is GameAction.A or GameAction.Start)
            {
                _bindings = _session.FinishControlReset(true, _bindings);
                _notice = "CONTROLS RESET";
            }
            else if (action == GameAction.B)
            {
                _bindings = _session.FinishControlReset(false, _bindings);
                _notice = "RESET CANCELLED";
            }
            return;
        }

        _notice = "";

        switch (action)
        {
            case GameAction.Select:
                _session.MoveOptionTab();
                break;
            case GameAction.Up:
                _session.MoveOptionRow(-1);
                break;
            case GameAction.Down:
                _session.MoveOptionRow(1);
                break;
            case GameAction.Left:
                _session.ChangeOption(-1);
                break;
            case GameAction.Right:
                _session.ChangeOption(1);
                break;
            case GameAction.A or GameAction.Start:
                ConfirmOption();
                break;
            case GameAction.B:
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
            case FrontendSession.ResetControlsOptionIndex:
                _session.BeginControlReset();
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
