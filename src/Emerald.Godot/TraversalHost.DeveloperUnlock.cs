using Emerald.Application;
using Godot;

public partial class TraversalHost
{
    private GameLaunchStorage _launchStorage = null!;
    private bool _developerModeUnlocked;
    private DeveloperCodeDialog? _fieldCodeDialog;
    private DeveloperMenuPanel? _leaveForDeveloper;
    private bool ShowFieldDeveloperOptions => _developerModeUnlocked || _developerScenario is not null;

    private void OpenFieldDeveloperCode()
    {
        if (_fieldCodeDialog is null)
        {
            var layer = new CanvasLayer { Layer = 102 };
            AddChild(layer);
            _fieldCodeDialog = new();
            layer.AddChild(_fieldCodeDialog);
        }
        _fieldCodeDialog.Open(_fieldPreferences008!, () =>
        {
            _developerModeUnlocked = true;
            GetTree().Root.GetNode<OverworldSessionOwner>("OverworldSessionOwner").DeveloperModeUnlocked = true;
            _fieldOptionsCanvas008!.Notice = DeveloperText.DeveloperModeUnlocked;
            RenderFieldOptions008();
        });
    }

    private void OpenFieldDeveloperOptions()
    {
        if (_developerScenario is not null)
        {
            ShowDeveloperTools();
            return;
        }

        if (_leaveForDeveloper is null)
        {
            _leaveForDeveloper = new();
            AddChild(_leaveForDeveloper);
        }
        _leaveForDeveloper.ShowEntries(DeveloperText.ConfirmLeaveForScenarios,
        [
            new(DeveloperText.Cancel, DeveloperText.LeaveForScenariosPrompt, CancelLeaveForDeveloper),
            new(DeveloperText.LeaveForScenarios, DeveloperText.LeaveForScenariosPrompt, LeaveForDeveloperScenarios)
        ], CancelLeaveForDeveloper, rememberSelection: false);
    }

    private bool HandleLeaveForDeveloper(InputEventKey key, Key physical)
    {
        if (_leaveForDeveloper is not { Visible: true } menu) return false;
        if (key.Pressed && !key.Echo)
            menu.Handle(physical == Key.Escape ? GameAction001.B : _productBindings.Resolve(physical.ToString()));
        return true;
    }

    private void CancelLeaveForDeveloper()
    {
        _leaveForDeveloper!.Hide();
        _session.Events!.Menus001!.ReturnFromDeveloperOptions();
        _productPause = true;
        UpdateServicesOverlay001();
    }

    private void LeaveForDeveloperScenarios()
    {
        var owner = GetTree().Root.GetNode<OverworldSessionOwner>("OverworldSessionOwner");
        owner.Session = null;
        owner.RequestedDeveloperScenarios = true;
        _finishing = true;
        GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, "res://BootHost.tscn");
    }
}
