using Emerald.Application;
using Godot;

public partial class TraversalHost
{
    private GameLaunchStorage _launchStorage = null!;
    private OverworldSessionOwner? _overworldOwner;
    private DeveloperCodeDialog? _fieldCodeDialog;
    private bool ShowFieldDeveloperOptions => _overworldOwner?.DeveloperAccessEnabled == true;

    private void OpenFieldDeveloperCode()
    {
        if (_fieldCodeDialog is null)
        {
            var layer = new CanvasLayer { Layer = 102 };
            AddChild(layer);
            _fieldCodeDialog = new();
            layer.AddChild(_fieldCodeDialog);
        }
        _fieldCodeDialog.Open(() =>
        {
            _overworldOwner!.EnableDeveloperAccess();
            _fieldOptionsCanvas008!.Notice = DeveloperText.DeveloperModeUnlocked;
            RenderFieldOptions008();
        });
    }

    private void OpenFieldDeveloperOptions()
    {
        if (ShowFieldDeveloperOptions)
            ShowDeveloperTools();
    }

    private void DisableDeveloperMode() => _overworldOwner!.DisableDeveloperAccess();

    private void OpenDeveloperScenariosFromField()
    {
        _overworldOwner!.RequestDeveloperScenarios(_productOptions ?? _session.EffectiveOptions008, _productBindings);
        if (_session.Events?.Menus001 is { } menus)
            menus.ReadPokedexCryPlaying002 = null;
        ChangeDeveloperHost("res://BootHost.tscn");
    }

    private void ReturnToPersonalPlayFromField()
    {
        bool resumed = _overworldOwner!.ReturnToPersonalPlay();
        ChangeDeveloperHost(resumed ? "res://TraversalHost.tscn" : "res://BootHost.tscn");
    }

    private void ChangeDeveloperHost(string scene)
    {
        CloseDeveloperField();
        _finishing = true;
        GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, scene);
    }
}
