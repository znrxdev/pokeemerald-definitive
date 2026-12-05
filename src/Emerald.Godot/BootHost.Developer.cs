using Emerald.Application;
using Godot;

public partial class BootHost
{
    private DeveloperMenuPanel? _developerFrontend;
    private string? _developerFrontendProof;
    private int _developerProofStep;

    private void InitializeDeveloperFrontend(string[] arguments)
    {
        _developerFrontend = new();
        AddChild(_developerFrontend);
        _developerFrontendProof = DeveloperPlaytestArguments.Read(arguments);
    }

    private bool HandleDeveloperFrontend(GameAction001? action)
    {
        if (_developerFrontend is not { Visible: true } menu) return false;
        menu.Handle(action);
        return true;
    }

    private void ShowDeveloperScenarios()
    {
        _developerFrontend!.ShowEntries("Escenarios de desarrollo", DeveloperScenario.All.Select(scenario =>
            new DeveloperMenuEntry(scenario.Name, scenario.Details, () => ShowDeveloperScenario(scenario))).ToArray(),
            () => { _developerFrontend.Hide(); _session.Cancel(); Render(); });
    }

    private void ShowDeveloperScenario(DeveloperScenario scenario)
    {
        var saved = new GameSaveStore(_saveDirectory).ReadSummary(scenario.SaveSlot);
        var entries = new List<DeveloperMenuEntry>();
        if (saved is not null)
            entries.Add(new("Continuar", scenario.Details, () => StartDeveloperScenario(scenario, restore: false)));
        if (System.IO.File.Exists(Path.Combine(_saveDirectory, scenario.SaveSlot)))
            entries.Add(new("Restaurar escenario", "Recupera el equipo y la posición iniciales de esta partida de desarrollo.",
                () => _developerFrontend!.ShowEntries("¿Restaurar el escenario?",
                    [new("Cancelar", "Conserva tu partida guardada.", () => ShowDeveloperScenario(scenario)),
                     new("Restaurar", "Vuelve a generar la partida con la versión actual del juego.", () => StartDeveloperScenario(scenario, restore: true))],
                    () => ShowDeveloperScenario(scenario))));
        else
            entries.Add(new("Iniciar escenario", scenario.Details, () => StartDeveloperScenario(scenario, restore: false)));
        _developerFrontend!.ShowEntries(scenario.Name, entries, ShowDeveloperScenarios);
    }

    private void StartDeveloperScenario(DeveloperScenario scenario, bool restore)
    {
        if (_finishing) return;
        var owner = SessionOwner();
        owner.Session = null;
        owner.NewGameProfile = null;
        owner.RequestedContinue = false;
        owner.Options = _session.Options;
        owner.Bindings = _bindings;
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
            "battle" => DeveloperScenarioId.Battle,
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
