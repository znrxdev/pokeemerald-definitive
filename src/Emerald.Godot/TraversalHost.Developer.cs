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
        session.PrepareDeveloperScenario(scenario, member => FindFollowerArt(member) is not null,
            scenario.Id == DeveloperScenarioId.Mega ? (_battleForms ??= new()).DeveloperSetup() : null);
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
        _developerFieldMenu = new() { PlaySelect = () => _sourceSounds005?.PlayUiCue013("SE_SELECT") };
        AddChild(_developerFieldMenu);
        _developerFieldProof = DeveloperPlaytestArguments.Read(arguments);
    }

    private bool CanOpenDeveloperTools => ShowFieldDeveloperOptions && _developerFieldMenu is not null && !_finishing &&
        !_productPause && !_battleVisual003.Busy && _session.SaveBlockedReason is null &&
        !_session.IsSurfing002 && !_session.IsPlayerHidden;

    private bool HandleDeveloperShortcut(InputEventKey input, Key physical)
    {
        if (physical != Key.F10 || !CanOpenDeveloperTools) return false;
        if (input is { Pressed: true, Echo: false }) ShowDeveloperTools();
        return true;
    }

    private static GameAction001? DeveloperMenuAction(Key physical, Key logical) =>
        physical == Key.Escape ? GameAction001.B : logical switch
        {
            Key.Up => GameAction001.Up, Key.Down => GameAction001.Down, Key.Z => GameAction001.A,
            Key.X => GameAction001.B, Key.Enter => GameAction001.Start, _ => null
        };

    private void ShowDeveloperTools()
    {
        if (_developerFieldMenu is null || !_developerFieldMenu.Visible && !CanOpenDeveloperTools) return;
        bool opening = !_developerFieldMenu.Visible;
        _held.Clear();
        if (opening) _sourceSounds005?.PlayUiCue013("SE_WIN_OPEN");
        DeveloperMenuEntry[] entries =
        [
            new(DeveloperText.Team, DeveloperText.TeamDetails, ShowDeveloperTeam),
            new(DeveloperText.Pokemon, DeveloperText.PokemonToolsDetails, ShowDeveloperPokemon),
            new(DeveloperText.Battle, DeveloperText.BattleDetails, ShowDeveloperBattle),
            new(DeveloperText.Map, DeveloperText.MapDetails, ShowDeveloperMap),
            new(DeveloperText.Inventory, DeveloperText.InventoryDetails, ShowDeveloperInventory),
            new(DeveloperText.Followers, DeveloperText.FollowersDetails, ShowDeveloperFollowers),
            new(DeveloperText.Progression, DeveloperText.ProgressionDetails, ShowDeveloperProgression),
            new(DeveloperText.Scenario, DeveloperText.ScenarioDetails, ShowDeveloperScenarioActions),
            new(DeveloperText.System, DeveloperText.SystemDetails, ShowDeveloperSystem)
        ];
        _developerFieldMenu.ShowEntries(DeveloperText.DevOptions, _forgeLaunch is null
            ? entries : entries.Where(entry => entry.Label != DeveloperText.Scenario).ToArray(), CloseDeveloperField);
    }

    private void ShowDeveloperTeam() => _developerFieldMenu!.ShowEntries(DeveloperText.Team,
    [
        new(DeveloperText.HealParty, DeveloperText.HealPartyDetails, () => ApplyDeveloperTool(_session.HealDeveloperParty, DeveloperText.PartyHealed)),
        new(DeveloperText.RestoreHp, DeveloperText.RestoreHpDetails, () => ApplyDeveloperTool(_session.RestoreDeveloperPartyHp, DeveloperText.HpRestored)),
        new(DeveloperText.RestorePp, DeveloperText.RestorePpDetails, () => ApplyDeveloperTool(_session.RestoreDeveloperPartyPp, DeveloperText.PpRestored)),
        new(DeveloperText.HealStatus, DeveloperText.HealStatusDetails, () => ApplyDeveloperTool(_session.ClearDeveloperPartyStatus, DeveloperText.StatusHealed)),
        new(DeveloperText.ReviveParty, DeveloperText.RevivePartyDetails, () => ApplyDeveloperTool(_session.ReviveDeveloperParty, DeveloperText.PartyRevived)),
        new(DeveloperText.UseRareCandy, DeveloperText.UseRareCandyDetails, ShowDeveloperCandyTargets),
        new(DeveloperText.GiveExp, DeveloperText.GiveExpDetails, ShowDeveloperExpTargets),
        new(DeveloperText.SetLevel, DeveloperText.SetLevelDetails, ShowDeveloperLevelTargets),
        new(DeveloperText.ChooseLead, DeveloperText.ChooseLeadDetails, ShowDeveloperLeads),
        new(DeveloperText.RefillSupplies, DeveloperText.RefillSuppliesDetails, () => ApplyDeveloperTool(_session.SupplyDeveloperParty, DeveloperText.SuppliesRestocked))
    ], ShowDeveloperTools);

    private void ApplyDeveloperTool(Action apply, string result)
    {
        apply();
        _developerFieldMenu!.Status(result);
    }

    private void ShowDeveloperPartyTargets(string title, string details, Func<PartyPokemon, bool> eligible,
        Action<int, PartyPokemon> choose, Action back, string empty = DeveloperText.NoPartyMembers) =>
        _developerFieldMenu!.ShowEntries(title, _session.Party.Slots.Select((member, slot) => (member, slot))
            .Where(entry => entry.member is { } member && member.Origin005?.IsEgg != true && eligible(member))
            .Select(entry => new DeveloperMenuEntry(DeveloperMemberLabel(entry.member!), details,
                () => choose(entry.slot, entry.member!))).ToArray(), back, empty);

    private void ShowDeveloperCandyTargets() => ShowDeveloperPartyTargets(DeveloperText.UseRareCandy,
        DeveloperText.UseRareCandyDetails, member => !member.IsFainted && member.Pokemon.Level < 100,
        (slot, _) => ApplyDeveloperTraining(() => _session.UseDeveloperRareCandy(slot), ShowDeveloperCandyTargets,
            DeveloperText.CandySpent), ShowDeveloperTeam, DeveloperText.NoCandyTargets);

    private void ShowDeveloperExpTargets() => ShowDeveloperPartyTargets(DeveloperText.GiveExp, DeveloperText.GiveExpDetails,
        member => !member.IsFainted && member.Pokemon.Level < 100, (slot, member) =>
        {
            int remaining = checked((int)(ExperienceTables.For(member.Pokemon.GetSpeciesFacts().GrowthRate, 100) -
                member.Pokemon.Experience));
            _developerFieldMenu!.ShowNumber(DeveloperText.GiveExp, DeveloperText.GiveExpDetails, Math.Min(remaining, 100),
                1, remaining, amount => ApplyDeveloperTraining(() => _session.GiveDeveloperExperience(slot, (uint)amount),
                    ShowDeveloperExpTargets, DeveloperText.ExpGiven), ShowDeveloperExpTargets);
        }, ShowDeveloperTeam);

    private void ShowDeveloperLevelTargets() => ShowDeveloperPartyTargets(DeveloperText.SetLevel,
        DeveloperText.SetLevelDetails, _ => true, (slot, member) =>
        {
            int floor = member.Origin005?.MetLevel ?? 1;
            _developerFieldMenu!.ShowNumber(DeveloperText.SetLevel, DeveloperText.SetLevelDetails,
                member.Pokemon.Level, floor, 100, level =>
                {
                    _session.SetDeveloperLevel(slot, (byte)level);
                    ShowDeveloperLevelTargets();
                    _developerFieldMenu.Status(DeveloperText.LevelSet);
                }, ShowDeveloperLevelTargets);
        }, ShowDeveloperTeam);

    private void ApplyDeveloperTraining(Action training, Action refresh, string feedback)
    {
        TransferFromDeveloperMenu(training);
        if (_session.EvolutionOwnsInput105) return;
        refresh();
        _developerFieldMenu!.Status(feedback);
    }

    private void ShowDeveloperLeads() => ShowDeveloperPartyTargets(DeveloperText.ChooseLead,
        DeveloperText.ChooseLeadDetails, member => !member.IsFainted, (slot, _) =>
        {
            _session.SelectDeveloperLead(slot);
            ShowDeveloperTeam();
            _developerFieldMenu!.Status(DeveloperText.LeadSelected);
        }, ShowDeveloperTeam, DeveloperText.NeedUsableParty);

    private void ShowDeveloperBattle()
    {
        var entries = new List<DeveloperMenuEntry>
        {
            new(DeveloperText.StartBattle, DeveloperText.StartBattleDetails, ShowDeveloperOpponents),
            new(DeveloperText.BattleSetup, DeveloperText.BattleSetupDetails, () => ChooseDeveloperSpecies(
                species => ShowDeveloperPokemonEditor(new(species, 15), ShowDeveloperBattle, opponentTerrain: CampaignBattleTerrain002.Grass),
                ShowDeveloperBattle))
        };
        if (_battleForms?.Rules.Count > 0)
            entries.Add(new(DeveloperText.PrepareMega, DeveloperText.PrepareMegaDetails, ShowDeveloperBattleForms));
        else entries.Add(new(DeveloperText.PrepareMega, DeveloperText.MegaArtMissing, null));
        _developerFieldMenu!.ShowEntries(DeveloperText.Battle, entries, ShowDeveloperTools);
    }

    private void ShowDeveloperBattleForms() => _developerFieldMenu!.ShowEntries(DeveloperText.PrepareMega,
        _battleForms!.Rules.Select(rule => new DeveloperMenuEntry(rule.FormData?.Name ?? rule.BaseSpecies.ToString(),
            DeveloperText.PrepareMegaDetails, () =>
            {
                _session.PrepareDeveloperBattleForm(rule, _battleForms.NeedsShinySetup(rule));
                ShowDeveloperBattle();
                _developerFieldMenu.Status(DeveloperText.MegaReady);
            })).ToArray(), ShowDeveloperBattle);

    private void ShowDeveloperOpponents() => _developerFieldMenu!.ShowEntries(DeveloperText.StartBattle,
        TraversalSession.DeveloperOpponents.Select(opponent => new DeveloperMenuEntry(opponent.Name,
            opponent.Details, () => TransferFromDeveloperMenu(() => _session.StartDeveloperEncounter(opponent)))).ToArray(),
        ShowDeveloperBattle);

    private void ShowDeveloperFollowers()
    {
        List<DeveloperMenuEntry> entries =
        [
            new(DeveloperText.DisableFollower, DeveloperText.DisableFollowerDetails, () => ChooseDeveloperFollower(null)),
            new(DeveloperText.FollowerCoverage, DeveloperText.FollowerCoverageDetails, ShowDeveloperFollowerCoverage)
        ];
        foreach (var member in _session.Party.Slots.OfType<PartyPokemon>())
        {
            bool available = member is { IsFainted: false } && member.Origin005?.IsEgg != true;
            bool hasArt = available && FindFollowerArt(member) is not null;
            string details = !available ? DeveloperText.FollowerUnavailable : !hasArt ? DeveloperText.MissingFollowerGraphics
                : member.Personality == _session.FollowerPersonality ? DeveloperText.CurrentFollower : DeveloperText.ChooseFollower;
            entries.Add(new(DeveloperMemberLabel(member), details, hasArt ? () => ChooseDeveloperFollower(member.Personality) : null));
        }
        _developerFieldMenu!.ShowEntries(DeveloperText.Followers, entries, ShowDeveloperTools);
    }

    private void ChooseDeveloperFollower(uint? personality)
    {
        _session.SelectDeveloperFollower(personality);
        ShowDeveloperFollowers();
        _developerFieldMenu!.Status(personality.HasValue ? DeveloperText.FollowerSelected : DeveloperText.FollowerDisabled);
    }

    private void ShowDeveloperScenarioActions()
    {
        List<DeveloperMenuEntry> entries =
        [
            new(DeveloperText.SelectScenario, DeveloperText.SelectScenarioDetails, ConfirmDeveloperScenarioSelection)
        ];
        if (_developerScenario is not null)
        {
            entries.Add(new(DeveloperText.SaveScenario, DeveloperText.SaveScenarioDetails, SaveDeveloperScenario));
            entries.Add(new(DeveloperText.RestoreScenario, DeveloperText.RegenerateScenario, ShowDeveloperReset));
            entries.Add(new(DeveloperText.ReturnToPersonalPlay, DeveloperText.ReturnPersonalWarning, ConfirmReturnToPersonal));
        }
        _developerFieldMenu!.ShowEntries(DeveloperText.Scenario, entries, ShowDeveloperTools);
    }

    private void ConfirmDeveloperScenarioSelection() => _developerFieldMenu!.ShowEntries(DeveloperText.ConfirmIsolatedScenario,
        [new(DeveloperText.Cancel, DeveloperText.StayInScenario, ShowDeveloperScenarioActions),
         new(DeveloperText.OpenIsolatedScenario,
             _developerScenario is null ? DeveloperText.OpenIsolatedScenarioDetails : DeveloperText.LeaveScenarioDetails,
             OpenDeveloperScenariosFromField)], ShowDeveloperScenarioActions, rememberSelection: false);

    private void ConfirmReturnToPersonal() => _developerFieldMenu!.ShowEntries(DeveloperText.ConfirmReturnPersonal,
        [new(DeveloperText.Cancel, DeveloperText.KeepCurrentScenario, ShowDeveloperScenarioActions),
         new(DeveloperText.ReturnToPersonalPlay, DeveloperText.ReturnPersonalWarning, ReturnToPersonalPlayFromField)],
        ShowDeveloperScenarioActions, rememberSelection: false);

    private void SaveDeveloperScenario()
    {
        var saved = _saveStore.Save(_saveSlot, _session);
        _developerFieldMenu!.Status(saved.Success ? DeveloperText.ScenarioSaved : saved.Reason);
    }

    private void ShowDeveloperReset() => _developerFieldMenu!.ShowEntries(DeveloperText.ConfirmRestoreScenario,
        [new(DeveloperText.Cancel, DeveloperText.KeepScenario, ShowDeveloperScenarioActions),
         new(DeveloperText.RestoreScenario, DeveloperText.RegenerateScenario, ResetDeveloperScenario)],
        ShowDeveloperScenarioActions, rememberSelection: false);

    private void ResetDeveloperScenario()
    {
        if (_developerScenario is null) throw new InvalidOperationException(DeveloperText.NoCurrentScenarios);
        var owner = GetTree().Root.GetNode<OverworldSessionOwner>("OverworldSessionOwner");
        owner.Session = null;
        owner.Options = _productOptions;
        owner.RestoreDeveloperScenario = true;
        ChangeDeveloperHost("res://TraversalHost.tscn");
    }

    private static string DeveloperMemberLabel(PartyPokemon member) =>
        DeveloperText.AtLevel(member.Nickname ?? SpeciesCatalog.Get(member.Pokemon.Species).Name, member.Pokemon.Level);

    private void CloseDeveloperField()
    {
        _held.Clear();
        _developerFieldMenu?.Close();
    }

    private void TransferFromDeveloperMenu(Action transfer)
    {
        CloseDeveloperField();
        try { transfer(); }
        catch
        {
            _developerFieldMenu!.Show();
            throw;
        }
    }
}
