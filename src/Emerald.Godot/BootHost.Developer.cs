using Emerald.Application;
using Godot;

public partial class BootHost
{
    private DeveloperMenuPanel? _developerFrontend;
    private DeveloperCodeDialog? _codeDialog;
    private GameLaunchStorage _developerStorage = null!;
    private string? _developerFrontendProof;
    private int _developerProofStep;

    private void InitializeDeveloperFrontend(string[] arguments)
    {
        _developerStorage = GameLaunchStorage.Resolve(ProjectSettings.GlobalizePath("user://"), arguments,
            enterDeveloperMode: true);
        _developerFrontendProof = DeveloperPlaytestArguments.Read(arguments);
        var owner = GetTree().Root.GetNodeOrNull<OverworldSessionOwner>("OverworldSessionOwner");
        if (owner?.RequestedDeveloperScenarios == true)
        {
            owner.RequestedDeveloperScenarios = false;
            owner.DeveloperScenario = null;
            _session.OpenDeveloperScenarios();
        }
    }

    private void OpenDeveloperCode()
    {
        if (_codeDialog is null)
        {
            _codeDialog = new();
            AddChild(_codeDialog);
        }
        _codeDialog.Open(_preferencesStore, () =>
        {
            _preferencesBlocked = false;
            _session.UnlockDeveloperOptions();
            _notice = DeveloperText.DeveloperModeUnlocked;
            Render();
        });
    }

    private bool HandleDeveloperFrontend(GameAction001? action)
    {
        if (_developerFrontend is not { Visible: true } menu) return false;
        menu.Handle(action);
        return true;
    }

    private void ShowDeveloperScenarios()
    {
        if (_developerFrontend is null)
        {
            _developerFrontend = new();
            AddChild(_developerFrontend);
        }
        var entries = DeveloperScenario.All.Select(scenario =>
            new DeveloperMenuEntry(scenario.Name, scenario.Details, () => ShowDeveloperScenario(scenario))).ToList();
        if (!_session.DeveloperMode)
            entries.Add(new(DeveloperText.ReturnToPersonalPlay, DeveloperText.ReturnToPersonalPlayDetails, CloseDeveloperScenarios));
        _developerFrontend.ShowEntries(DeveloperText.DeveloperScenarios, entries, CloseDeveloperScenarios);
    }

    private void CloseDeveloperScenarios()
    {
        _developerFrontend!.Hide();
        _session.Cancel();
        Render();
    }

    private void ShowDeveloperScenario(DeveloperScenario scenario)
    {
        var saved = new GameSaveStore(_developerStorage.SaveDirectory).ReadSummary(scenario.SaveSlot);
        var entries = new List<DeveloperMenuEntry>();
        if (saved is not null)
            entries.Add(new(DeveloperText.ContinueScenario, scenario.Details, () => StartDeveloperScenario(scenario, restore: false)));
        if (System.IO.File.Exists(Path.Combine(_developerStorage.SaveDirectory, scenario.SaveSlot)))
            entries.Add(new(DeveloperText.RestoreScenario, DeveloperText.RegenerateScenario,
                () => _developerFrontend!.ShowEntries(DeveloperText.ConfirmRestoreScenario,
                    [new(DeveloperText.Cancel, DeveloperText.KeepScenario, () => ShowDeveloperScenario(scenario)),
                     new(DeveloperText.RestoreScenario, DeveloperText.RegenerateScenario, () => StartDeveloperScenario(scenario, restore: true))],
                    () => ShowDeveloperScenario(scenario), rememberSelection: false)));
        else
            entries.Add(new(DeveloperText.StartScenario, scenario.Details, () => StartDeveloperScenario(scenario, restore: false)));
        _developerFrontend!.ShowEntries(scenario.Name, entries, ShowDeveloperScenarios);
    }

    private void StartDeveloperScenario(DeveloperScenario scenario, bool restore)
    {
        if (_finishing) return;
        if (_developerFrontendProof == "evolution-trainer" && scenario.Id == DeveloperScenarioId.Evolution)
            scenario = scenario with { Spawn = new("MAP_ROUTE102", 25, 16), Facing = Emerald.World.Facing.Up };
        var owner = SessionOwner();
        owner.Session = null;
        owner.NewGameProfile = null;
        owner.RequestedContinue = false;
        if (_session.DeveloperMode)
        {
            owner.Options = _session.Options;
            owner.Bindings = _bindings;
        }
        else
        {
            var preferences = LoadFrontendPreferences(new(_developerStorage.PreferencesDirectory), out _);
            owner.Options = preferences.EffectiveOptions;
            owner.Bindings = preferences.EffectiveBindings;
        }
        owner.DeveloperScenario = scenario;
        owner.RestoreDeveloperScenario = restore;
        _finishing = true;
        GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, "res://TraversalHost.tscn");
    }

    private void DriveDeveloperFrontendProof()
    {
        if (_developerFrontendProof is null || _session.Snapshot.Tick % 7 != 0 || _finishing) return;
        var scenario = _developerFrontendProof switch
        {
            "mega" => DeveloperScenarioId.General,
            "battle" or "fixed-damage" => DeveloperScenarioId.Battle,
            "rematch" => DeveloperScenarioId.SurveyRematch,
            _ => DeveloperScenarioId.Evolution
        };
        int index = DeveloperScenario.All.ToList().FindIndex(entry => entry.Id == scenario);
        int step = _developerProofStep++;
        Key? input = step == 0 || step == index + 1 ? Key.Enter : step <= index ? Key.Down : (step - index - 2) switch
        {
            0 => _developerFrontendProof == "reset" ? Key.Down : Key.Enter,
            1 or 3 when _developerFrontendProof == "reset" => Key.Enter,
            2 when _developerFrontendProof == "reset" => Key.Down,
            _ => null
        };
        if (input is { } key) Send(key);
    }
}
