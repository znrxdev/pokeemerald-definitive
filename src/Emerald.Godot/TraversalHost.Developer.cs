using Emerald.Application;
using Emerald.Core;
using Godot;

public partial class TraversalHost
{
    private DeveloperScenario? _developerScenario;
    private DeveloperMenuPanel? _developerFieldMenu;
    private string? _developerFieldProof;

    private void PublishDeveloperStart(TraversalSession session, DeveloperScenario scenario, bool restore)
    {
        session.PrepareDeveloperScenario(scenario, member => FindFollowerArt(member) is not null);
        var review = _saveStore.ReviewSlot008(scenario.SaveSlot, session);
        if (!restore && review.Sha256 is not null)
        {
            _session = session;
            _requestedLoad = scenario.SaveSlot;
            return;
        }
        var result = _saveStore.Save(scenario.SaveSlot, session, review);
        if (!result.Success) throw new IOException(result.Reason);
        _session = session;
    }

    private void SetupDeveloperField(string[] arguments)
    {
        _developerFieldMenu = new();
        AddChild(_developerFieldMenu);
        _developerFieldProof = DeveloperPlaytestArguments.Read(arguments);
    }

    private bool HandleDeveloperField(InputEventKey input, Key physical, Key logical)
    {
        if (_developerFieldMenu is null || _finishing) return false;
        if (physical == Key.F10)
        {
            if (input is { Pressed: true, Echo: false })
            {
                if (_developerFieldMenu.Visible) CloseDeveloperField();
                else if (_session.SaveBlockedReason is null && !_battleVisual003.Busy && !_productPause &&
                    !_session.IsSurfing002 && !_session.IsPlayerHidden)
                    ShowDeveloperTools();
            }
            return true;
        }
        if (!_developerFieldMenu.Visible) return false;
        if (input is { Pressed: true, Echo: false })
            _developerFieldMenu.Handle(logical switch
            {
                Key.Up => GameAction001.Up, Key.Down => GameAction001.Down, Key.Z => GameAction001.A,
                Key.X => GameAction001.B, Key.Enter => GameAction001.Start, _ => null
            });
        return true;
    }

    private void ShowDeveloperTools()
    {
        _held.Clear();
        var menu = _developerFieldMenu!;
        List<DeveloperMenuEntry> entries =
        [
            new("Curar equipo", "Recupera PS, PP y estados del equipo.", () => { _session.HealDeveloperParty(); menu.Status("Equipo curado."); }),
            new("Reponer suministros", "Repone objetos de prueba y hasta 250 000 de dinero.",
                () => { _session.SupplyDeveloperParty(); menu.Status("Suministros repuestos."); }),
            new("Combate individual", "Abre un encuentro con el motor y la presentación habituales.", ShowDeveloperOpponents),
            new("Usar un caramelo raro", "Elige un Pokémon para subir un nivel y comprobar su evolución.", ShowDeveloperCandyTargets),
            new("Viajar a otro mapa", "Busca una casilla libre de un mapa integrado.", ShowDeveloperDestinations),
            new("Añadir Pokémon", "Elige especie, nivel y apariencia. Si se llena el equipo, se envía al PC.", ShowDeveloperSpecies),
            new("Guardar escenario", "Guarda en el espacio de desarrollo actual.", SaveDeveloperScenario),
            new("Restaurar escenario", "Vuelve al equipo y la posición iniciales de este escenario.", ShowDeveloperReset),
            new("Volver a escenarios", "Regresa al menú de selección. Guarda antes para conservar el avance.", ReturnToDeveloperScenarios)
        ];
        if (_battleForms?.Rules.Count > 0)
            entries.Add(new("Preparar megaevolución", "Añade un Pokémon elegible con su piedra y entrega el Mega Ring.", ShowDeveloperBattleForms));
        entries.Add(new("Consultar estado del mapa", "Consulta las variables de la escena y los permisos de campo.", ShowDeveloperWorldState));
        menu.ShowEntries("Herramientas de desarrollo", entries, CloseDeveloperField);
    }

    private void ShowDeveloperBattleForms() => _developerFieldMenu!.ShowEntries("Preparar megaevolución",
        _battleForms!.Rules.Select(rule => new DeveloperMenuEntry(rule.FormData?.Name ?? rule.BaseSpecies.ToString(),
            "Añade el titular al equipo y déjalo listo para el próximo combate.", () =>
            {
                _session.PrepareDeveloperBattleForm(rule);
                ShowDeveloperTools();
                _developerFieldMenu.Status("Pokémon preparado. Abre Combate individual para probarlo.");
            })).ToArray(), ShowDeveloperTools);

    private void ShowDeveloperWorldState()
    {
        var world = _session.WorldSnapshot;
        var mapName = world.Map.StartsWith("MAP_", StringComparison.Ordinal) ? world.Map[4..] : world.Map;
        var entries = world.Vars.Where(variable => variable.Key.Contains(mapName, StringComparison.Ordinal) ||
                variable.Key is "VAR_BIRCH_LAB_STATE" or "VAR_SCOTT_PETALBURG_ENCOUNTER")
            .Select(variable => new DeveloperMenuEntry($"{variable.Key} = {variable.Value}", "Variable de campaña.", () => { }))
            .Concat(world.Flags.Where(flag => flag.StartsWith("FLAG_BADGE", StringComparison.Ordinal) ||
                flag is "FLAG_ADVENTURE_STARTED" or "FLAG_SYS_POKEDEX_GET" or "FLAG_SYS_B_DASH")
                .Order(StringComparer.Ordinal).Select(flag => new DeveloperMenuEntry(flag, "Permiso activo.", () => { })))
            .ToArray();
        _developerFieldMenu!.ShowEntries(_session.SaveLocationName013(world.Map), entries, ShowDeveloperTools);
    }

    private void ShowDeveloperOpponents() => _developerFieldMenu!.ShowEntries("Combate individual",
        TraversalSession.DeveloperOpponents.Select(opponent => new DeveloperMenuEntry(opponent.Name,
            opponent.Details, () =>
            {
                _session.StartDeveloperEncounter(opponent);
                CloseDeveloperField();
            })).ToArray(), ShowDeveloperTools);

    private void ShowDeveloperCandyTargets() => _developerFieldMenu!.ShowEntries("Usar un caramelo raro",
        _session.Party.Slots.Select((member, slot) => (Member: member, Slot: slot))
            .Where(entry => entry.Member is { IsFainted: false, Pokemon.Level: < 100 })
            .Select(entry => new DeveloperMenuEntry($"{entry.Member!.Pokemon.Species} · Nv. {entry.Member.Pokemon.Level}",
                "Consume un caramelo de la mochila.", () =>
                {
                    _session.UseDeveloperRareCandy(entry.Slot);
                    if (_session.EvolutionOwnsInput105) CloseDeveloperField();
                    else
                    {
                        ShowDeveloperCandyTargets();
                        _developerFieldMenu.Status("El Pokémon subió de nivel.");
                    }
                })).ToArray(), ShowDeveloperTools);

    private void ShowDeveloperDestinations() => _developerFieldMenu!.ShowEntries("Viajar a otro mapa",
        _session.DeveloperDestinations().Select(destination => new DeveloperMenuEntry(destination.Name,
            $"{destination.Position.Map} ({destination.Position.X}, {destination.Position.Y})", () =>
            {
                _departingActorSprites008.Clear();
                _session.TravelForDevelopment(destination.Position);
                CloseDeveloperField();
            })).ToArray(), ShowDeveloperTools);

    private void ShowDeveloperSpecies() => _developerFieldMenu!.ShowEntries("Añadir Pokémon",
        Enum.GetValues<SpeciesId>().OrderBy(species => species.ToString(), StringComparer.Ordinal)
            .Select(species => new DeveloperMenuEntry(species.ToString(), "Elige el nivel y la apariencia.",
                () => ShowDeveloperLevels(species))).ToArray(), ShowDeveloperTools);

    private void ShowDeveloperLevels(SpeciesId species) => _developerFieldMenu!.ShowEntries(species.ToString(),
        new byte[] { 5, 15, 30, 50 }.Select(level => new DeveloperMenuEntry($"Nivel {level}",
            "Elige entre apariencia normal o variocolor.", () => ShowDeveloperAppearance(species, level))).ToArray(),
        ShowDeveloperSpecies);

    private void ShowDeveloperAppearance(SpeciesId species, byte level) => _developerFieldMenu!.ShowEntries(
        $"{species} · Nv. {level}",
        [new("Normal", "Usa la paleta normal.", () => AddDeveloperPokemon(species, level, false)),
         new("Variocolor", "La apariencia visible depende de los gráficos disponibles.", () => AddDeveloperPokemon(species, level, true))],
        () => ShowDeveloperLevels(species));

    private void AddDeveloperPokemon(SpeciesId species, byte level, bool shiny)
    {
        bool boxed = _session.AddDeveloperPokemon(species, level, shiny);
        ShowDeveloperTools();
        _developerFieldMenu!.Status(boxed ? $"{species} enviado al PC." : $"{species} añadido al equipo.");
    }

    private void SaveDeveloperScenario()
    {
        var saved = _saveStore.Save(_saveSlot, _session);
        _developerFieldMenu!.Status(saved.Success ? "Escenario guardado." : saved.Reason);
    }

    private void ShowDeveloperReset() => _developerFieldMenu!.ShowEntries("¿Restaurar el escenario?",
        [new("Cancelar", "Conserva tu partida actual.", ShowDeveloperTools),
         new("Restaurar", "Vuelve a generar esta partida de desarrollo.", () => ChangeDeveloperScene(restore: true))],
        ShowDeveloperTools);

    private void ReturnToDeveloperScenarios() => _developerFieldMenu!.ShowEntries("¿Volver a la selección?",
        [new("Cancelar", "Vuelve a las herramientas.", ShowDeveloperTools),
         new("Volver", "Conserva el último guardado del escenario.", () => ChangeDeveloperScene(restore: false))],
        ShowDeveloperTools);

    private void ChangeDeveloperScene(bool restore)
    {
        var owner = GetTree().Root.GetNode<OverworldSessionOwner>("OverworldSessionOwner");
        owner.Session = null;
        owner.Options = _productOptions;
        owner.RestoreDeveloperScenario = restore;
        CloseDeveloperField();
        _finishing = true;
        GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile,
            restore ? "res://TraversalHost.tscn" : "res://BootHost.tscn");
    }

    private void CloseDeveloperField()
    {
        _held.Clear();
        _developerFieldMenu!.Hide();
    }
}
