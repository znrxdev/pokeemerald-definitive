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
        if (_developerFieldMenu is null) return;
        _held.Clear();
        _developerFieldMenu.ShowEntries(DeveloperText.DevOptions,
        [
            new(DeveloperText.Team, DeveloperText.TeamDetails, ShowDeveloperTeam),
            new(DeveloperText.Map, DeveloperText.MapDetails, ShowDeveloperMap),
            new(DeveloperText.Battle, DeveloperText.BattleDetails, ShowDeveloperBattle),
            new(DeveloperText.Followers, DeveloperText.FollowersDetails, ShowDeveloperFollowers),
            new(DeveloperText.Scenario, DeveloperText.ScenarioDetails, ShowDeveloperScenarioActions)
        ], CloseDeveloperField);
    }

    private void ShowDeveloperTeam() => _developerFieldMenu!.ShowEntries(DeveloperText.Team,
    [
        new(DeveloperText.HealParty, DeveloperText.HealPartyDetails, () => ApplyDeveloperTool(_session.HealDeveloperParty, DeveloperText.PartyHealed)),
        new(DeveloperText.HealStatus, DeveloperText.HealStatusDetails, () => ApplyDeveloperTool(_session.ClearDeveloperPartyStatus, DeveloperText.StatusHealed)),
        new(DeveloperText.UseRareCandy, DeveloperText.UseRareCandyDetails, ShowDeveloperCandyTargets),
        new(DeveloperText.RestorePp, DeveloperText.RestorePpDetails, () => ApplyDeveloperTool(_session.RestoreDeveloperPartyPp, DeveloperText.PpRestored)),
        new(DeveloperText.ReviveParty, DeveloperText.RevivePartyDetails, () => ApplyDeveloperTool(_session.ReviveDeveloperParty, DeveloperText.PartyRevived)),
        new(DeveloperText.RefillSupplies, DeveloperText.RefillSuppliesDetails, () => ApplyDeveloperTool(_session.SupplyDeveloperParty, DeveloperText.SuppliesRestocked)),
        new(DeveloperText.AddPokemon, DeveloperText.AddPokemonDetails, ShowDeveloperSpecies),
        new(DeveloperText.ChooseLead, DeveloperText.ChooseLeadDetails, ShowDeveloperLeads)
    ], ShowDeveloperTools);

    private void ApplyDeveloperTool(Action apply, string result)
    {
        apply();
        _developerFieldMenu!.Status(result);
    }

    private void ShowDeveloperMap() => _developerFieldMenu!.ShowEntries(DeveloperText.Map,
    [
        new(DeveloperText.FastTravel, DeveloperText.FastTravelDetails, ShowDeveloperDestinations),
        new(DeveloperText.WorldState, DeveloperText.WorldStateDetails, ShowDeveloperWorldState)
    ], ShowDeveloperTools);

    private void ShowDeveloperBattle()
    {
        List<DeveloperMenuEntry> entries =
        [
            new(DeveloperText.StartBattle, DeveloperText.StartBattleDetails, ShowDeveloperOpponents)
        ];
        if (_battleForms?.Rules.Count > 0)
            entries.Add(new(DeveloperText.PrepareMega, DeveloperText.PrepareMegaDetails, ShowDeveloperBattleForms));
        else
            entries.Add(new(DeveloperText.PrepareMega, DeveloperText.MegaArtMissing,
                () => _developerFieldMenu!.Status(DeveloperText.MegaArtMissing)));
        _developerFieldMenu!.ShowEntries(DeveloperText.Battle, entries, ShowDeveloperTools);
    }

    private void ShowDeveloperFollowers()
    {
        List<DeveloperMenuEntry> entries =
        [
            new(DeveloperText.DisableFollower, DeveloperText.DisableFollowerDetails, () => ChooseDeveloperFollower(null))
        ];
        entries.AddRange(_session.Party.Slots.OfType<PartyPokemon>()
            .Where(member => !member.IsFainted && member.Origin005?.IsEgg != true && FindFollowerArt(member) is not null)
            .Select(member => new DeveloperMenuEntry(DeveloperMemberLabel(member),
                member.Personality == _session.FollowerPersonality ? DeveloperText.CurrentFollower : DeveloperText.ChooseFollower,
                () => ChooseDeveloperFollower(member.Personality))));
        _developerFieldMenu!.ShowEntries(DeveloperText.Followers, entries, ShowDeveloperTools);
    }

    private void ChooseDeveloperFollower(uint? personality)
    {
        _session.SelectDeveloperFollower(personality);
        ShowDeveloperFollowers();
        _developerFieldMenu!.Status(personality.HasValue ? DeveloperText.FollowerSelected : DeveloperText.FollowerDisabled);
    }

    private void ShowDeveloperScenarioActions() => _developerFieldMenu!.ShowEntries(DeveloperText.Scenario,
    [
        new(DeveloperText.SaveScenario, DeveloperText.SaveScenarioDetails, SaveDeveloperScenario),
        new(DeveloperText.RestoreScenario, DeveloperText.RegenerateScenario, ShowDeveloperReset),
        new(DeveloperText.SelectScenario, DeveloperText.SelectScenarioDetails, ReturnToDeveloperScenarios)
    ], ShowDeveloperTools);

    private void ShowDeveloperBattleForms() => _developerFieldMenu!.ShowEntries(DeveloperText.PrepareMega,
        _battleForms!.Rules.Select(rule => new DeveloperMenuEntry(rule.FormData?.Name ?? rule.BaseSpecies.ToString(),
            DeveloperText.PrepareMegaDetails, () =>
            {
                _session.PrepareDeveloperBattleForm(rule);
                ShowDeveloperBattle();
                _developerFieldMenu.Status(DeveloperText.MegaReady);
            })).ToArray(), ShowDeveloperBattle);

    private void ShowDeveloperWorldState()
    {
        var world = _session.WorldSnapshot;
        var mapName = world.Map.StartsWith("MAP_", StringComparison.Ordinal) ? world.Map[4..] : world.Map;
        var entries = world.Vars.Where(variable => variable.Key.Contains(mapName, StringComparison.Ordinal) ||
                variable.Key is "VAR_BIRCH_LAB_STATE" or "VAR_SCOTT_PETALBURG_ENCOUNTER")
            .Select(variable => new DeveloperMenuEntry($"{variable.Key} = {variable.Value}", DeveloperText.CampaignVariable, () => { }))
            .Concat(world.Flags.Where(flag => flag.StartsWith("FLAG_BADGE", StringComparison.Ordinal) ||
                flag is "FLAG_ADVENTURE_STARTED" or "FLAG_SYS_POKEDEX_GET" or "FLAG_SYS_B_DASH")
                .Order(StringComparer.Ordinal).Select(flag => new DeveloperMenuEntry(flag, DeveloperText.ActiveFlag, () => { })))
            .ToArray();
        _developerFieldMenu!.ShowEntries(_session.SaveLocationName013(world.Map), entries, ShowDeveloperMap, DeveloperText.NoMapState);
    }

    private void ShowDeveloperOpponents() => _developerFieldMenu!.ShowEntries(DeveloperText.StartBattle,
        TraversalSession.DeveloperOpponents.Select(opponent => new DeveloperMenuEntry(opponent.Name,
            opponent.Details, () =>
            {
                _session.StartDeveloperEncounter(opponent);
                CloseDeveloperField();
            })).ToArray(), ShowDeveloperBattle);

    private void ShowDeveloperCandyTargets() => _developerFieldMenu!.ShowEntries(DeveloperText.UseRareCandy,
        _session.Party.UsableSlots().Where(slot => _session.Party.Slots[slot]!.Pokemon.Level < 100)
            .Select(slot => new DeveloperMenuEntry(DeveloperMemberLabel(_session.Party.Slots[slot]!),
                DeveloperText.UseRareCandyDetails, () =>
                {
                    _session.UseDeveloperRareCandy(slot);
                    if (_session.EvolutionOwnsInput105) CloseDeveloperField();
                    else
                    {
                        ShowDeveloperCandyTargets();
                        _developerFieldMenu.Status(DeveloperText.CandySpent);
                    }
                })).ToArray(), ShowDeveloperTeam, DeveloperText.NoCandyTargets);

    private static string DeveloperMemberLabel(PartyPokemon member) =>
        DeveloperText.AtLevel(member.Nickname ?? SpeciesCatalog.Get(member.Pokemon.Species).Name, member.Pokemon.Level);

    private void ShowDeveloperLeads() => _developerFieldMenu!.ShowEntries(DeveloperText.ChooseLead,
        _session.Party.UsableSlots().Select(slot => new DeveloperMenuEntry(DeveloperMemberLabel(_session.Party.Slots[slot]!),
            DeveloperText.ChooseLeadDetails, () =>
            {
                _session.SelectDeveloperLead(slot);
                ShowDeveloperTeam();
                _developerFieldMenu.Status(DeveloperText.LeadSelected);
            })).ToArray(), ShowDeveloperTeam, DeveloperText.NeedUsableParty);

    private void ShowDeveloperDestinations() => _developerFieldMenu!.ShowEntries(DeveloperText.FastTravel,
        _session.DeveloperDestinations().Select(destination => new DeveloperMenuEntry(destination.Name,
            $"{destination.Position.Map} ({destination.Position.X}, {destination.Position.Y})", () =>
            {
                _departingActorSprites008.Clear();
                _session.TravelForDevelopment(destination.Position);
                CloseDeveloperField();
            })).ToArray(), ShowDeveloperMap, DeveloperText.NoDestinations);

    private void ShowDeveloperSpecies() => _developerFieldMenu!.ShowEntries(DeveloperText.AddPokemon,
        Enum.GetValues<SpeciesId>().Select(species => (Id: species, Name: SpeciesCatalog.Get(species).Name))
            .OrderBy(species => species.Name, StringComparer.Ordinal)
            .Select(species => new DeveloperMenuEntry(species.Name, DeveloperText.ChooseLevel,
                () => ShowDeveloperLevels(species.Id))).ToArray(), ShowDeveloperTeam);

    private void ShowDeveloperLevels(SpeciesId species) => _developerFieldMenu!.ShowEntries(SpeciesCatalog.Get(species).Name,
        new byte[] { 5, 15, 30, 50 }.Select(level => new DeveloperMenuEntry(DeveloperText.Level(level),
            DeveloperText.ChooseAppearance, () => ShowDeveloperAppearance(species, level))).ToArray(),
        ShowDeveloperSpecies);

    private void ShowDeveloperAppearance(SpeciesId species, byte level) => _developerFieldMenu!.ShowEntries(
        DeveloperText.AtLevel(SpeciesCatalog.Get(species).Name, level),
        [new(DeveloperText.Regular, DeveloperText.RegularDetails, () => AddDeveloperPokemon(species, level, false)),
         new(DeveloperText.Shiny, DeveloperText.ShinyDetails, () => AddDeveloperPokemon(species, level, true))],
        () => ShowDeveloperLevels(species));

    private void AddDeveloperPokemon(SpeciesId species, byte level, bool shiny)
    {
        bool boxed = _session.AddDeveloperPokemon(species, level, shiny);
        ShowDeveloperTeam();
        _developerFieldMenu!.Status(DeveloperText.PokemonAdded(SpeciesCatalog.Get(species).Name, boxed));
    }

    private void SaveDeveloperScenario()
    {
        var saved = _saveStore.Save(_saveSlot, _session);
        _developerFieldMenu!.Status(saved.Success ? DeveloperText.ScenarioSaved : saved.Reason);
    }

    private void ShowDeveloperReset() => _developerFieldMenu!.ShowEntries(DeveloperText.ConfirmRestoreScenario,
        [new(DeveloperText.Cancel, DeveloperText.KeepScenario, ShowDeveloperScenarioActions),
         new(DeveloperText.RestoreScenario, DeveloperText.RegenerateScenario, () => ChangeDeveloperScene(restore: true))],
        ShowDeveloperScenarioActions, rememberSelection: false);

    private void ReturnToDeveloperScenarios() => _developerFieldMenu!.ShowEntries(DeveloperText.ConfirmScenarioSelection,
        [new(DeveloperText.Cancel, DeveloperText.StayInScenario, ShowDeveloperScenarioActions),
         new(DeveloperText.LeaveScenario, DeveloperText.LeaveScenarioDetails, () => ChangeDeveloperScene(restore: false))],
        ShowDeveloperScenarioActions, rememberSelection: false);

    private void ChangeDeveloperScene(bool restore)
    {
        var owner = GetTree().Root.GetNode<OverworldSessionOwner>("OverworldSessionOwner");
        owner.Session = null;
        owner.Options = _productOptions;
        owner.RestoreDeveloperScenario = restore;
        owner.RequestedDeveloperScenarios = !restore;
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
