using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using Godot;

public partial class TraversalHost
{
    private bool _developerFieldProofStarted;

    private async void DriveDeveloperFieldProof()
    {
        if (_developerFieldProof is null or "mega" || _developerFieldProofStarted) return;
        _developerFieldProofStarted = true;
        try
        {
            if (_developerScenario is null || _evidence is null ||
                !Path.GetFileName(_saveDirectory).Equals("developer", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Expected the isolated developer scenario.");
            await WaitDeveloperFrame(() => _session.SaveBlockedReason is null, "scenario ready");
            if (_developerFieldProof == "battle") await VerifyDeveloperBattlePreset();
            else if (_developerFieldProof == "battle-outcomes") await VerifyDeveloperCaptureAndDefeat();
            else if (_developerFieldProof == "ordinary-encounters") await VerifyOrdinaryFieldEncounters();
            else if (_developerFieldProof == "battle-lifecycle") await VerifyDeveloperBattleLifecycle();
            else if (_developerFieldProof == "fixed-damage") await VerifyDeveloperFixedDamage();
            else if (_developerFieldProof == "slakoth") await VerifySlakothBattle();
            else if (_developerFieldProof == "rematch") await VerifyDeveloperRematch();
            else if (_developerFieldProof is "evolution-battle" or "evolution-trainer")
                await VerifyBattleEvolution(trainer: _developerFieldProof == "evolution-trainer");
            else await VerifyDeveloperEvolutionSave();

            GD.Print("DEVELOPER_MODE PASS " + _developerFieldProof);
            GetTree().Quit();
        }
        catch (Exception error) { Fail(error); }
    }

    private async Task VerifyDeveloperBattlePreset()
    {
        if (_developerScenario?.Id != DeveloperScenarioId.Battle || _session.Party.Active?.Pokemon.Species != SpeciesId.Ralts)
            throw new InvalidOperationException("Expected the prepared Ralts and singles scenario.");
        OpenDeveloperTool(DeveloperText.Battle, DeveloperText.StartBattle);
        TrainerProofKey(Key.Z);
        await WaitDeveloperFrame(() => !_battleVisual003.Busy && _session.WildMenu?.Phase == "Actions", "select a move", 1500);
        TrainerProofKey(Key.Z);
        await CaptureDeveloperViewport("developer-battle-moves");
        TrainerProofKey(Key.Z);
        if (LastResolvedBattleTurn()?.Player is not { Executed: true, Move: MoveId.Hypnosis })
            throw new InvalidOperationException("The first prepared move did not execute: " +
                (_session.WildMenu?.Diagnostic ?? _session.WildMenu?.Snapshot.Message));
    }

    private async Task VerifyDeveloperFixedDamage()
    {
        OpenDeveloperTool(DeveloperText.Team, DeveloperText.ChooseLead, DeveloperText.AtLevel("Duskull", 22));
        if (_session.Party.Active?.Pokemon.Species != SpeciesId.Duskull)
            throw new InvalidOperationException("The Battle scenario needs Duskull as its lead for Night Shade.");
        TrainerProofKey(Key.F10);
        OpenDeveloperTool(DeveloperText.Battle, DeveloperText.StartBattle,
            TraversalSession.DeveloperOpponents.Single(opponent => opponent.Species == SpeciesId.Nosepass).Name);
        await WaitDeveloperFrame(() => !_battleVisual003.Busy && _session.WildMenu?.Phase == "Actions", "start the Night Shade battle", 1500);
        var before = _session.WildMenu!.Snapshot;
        TrainerProofKey(Key.Z);
        TrainerProofKey(Key.Z);
        if (LastResolvedBattleTurn() is not { Player: { Executed: true, Move: MoveId.NightShade } } turn ||
            before.OpponentHp - turn.OpponentHp != before.PlayerLevel)
            throw new InvalidOperationException("Night Shade did not apply damage equal to Duskull's level: " + _session.WildMenu.Diagnostic);
        await WaitDeveloperFrame(() => _battleVisual003.Sample.Event is { Kind: BattleVisualKind.Hp, Actor: 1 },
            "render the fixed damage");
        await CaptureDeveloperViewport("battle-night-shade");
    }

    private async Task VerifyDeveloperRematch()
    {
        if (_developerScenario?.Id != DeveloperScenarioId.SurveyRematch || _session.Snapshot.Map != "MAP_SURVEY_CAMP")
            throw new InvalidOperationException("Expected the prepared Survey Camp scenario.");
        TrainerProofKey(Key.Z);
        await WaitDeveloperFrame(() => _session.Events?.Choice is not null, "Noa offers the rematch");
        await CaptureDeveloperViewport("developer-rematch");
        TrainerProofKey(Key.Z);
        await WaitDeveloperFrame(() => _session.Events?.TrainerBattles?.Request?.TrainerSymbol == "TRAINER_PROJECT_SURVEY_NOA_REMATCH",
            "start Noa's rematch");
    }

    private async Task VerifyDeveloperEvolutionSave()
    {
        if (_developerScenario?.Id != DeveloperScenarioId.Evolution)
            throw new InvalidOperationException("Expected the evolution scenario.");
        bool restoredProgress = _developerFieldProof == "read";
        var expectedSpecies = restoredProgress ? SpeciesId.Grovyle : SpeciesId.Treecko;
        int expectedLevel = restoredProgress ? 16 : 15;
        if (_session.Party.Active?.Pokemon.Species != expectedSpecies || _session.Party.Active?.Pokemon.Level != expectedLevel ||
            _session.Snapshot.Map != (restoredProgress ? "MAP_ROUTE102" : "MAP_PETALBURG_CITY") ||
            _session.GameState.Wallet.Money < 200_000 || _session.GameState.CampaignServices?.Storage.Count < 1)
            throw new InvalidOperationException("The scenario did not load its expected saved state.");
        if (restoredProgress && !_session.Party.Active!.Moves.Any(move => move.MoveId == (int)MoveId.Pursuit))
            throw new InvalidOperationException("The trained move did not survive loading the scenario.");

        var follower = _session.Party.Slots.OfType<PartyPokemon>()
            .Single(member => member.Pokemon.Species == SpeciesId.Zigzagoon);
        if (restoredProgress && _session.FollowerPersonality != follower.Personality)
            throw new InvalidOperationException("The restored scenario lost the selected follower.");

        if (_developerFieldProof != "write") return;
        VerifyDeveloperFieldPreferences();
        await VerifyDeveloperTeam();
        await VerifyDeveloperTrainingEditors();
        await VerifyDeveloperCandyLearningAndEvolution();
        OpenDeveloperTool(DeveloperText.Followers, DeveloperText.FollowerCoverage);
        if (_developerFieldMenu?.SelectedLabel?.StartsWith("Zigzagoon ·", StringComparison.Ordinal) != true)
            throw new InvalidOperationException("The integrated Zigzagoon art is missing from follower coverage.");
        await CaptureDeveloperViewport("developer-follower-coverage");
        TrainerProofKey(Key.F10);

        await VerifyDeveloperMap();
        OpenDeveloperTool(DeveloperText.Battle, DeveloperText.StartBattle);
        TrainerProofKey(Key.Z);
        await WaitDeveloperFrame(() => !_battleVisual003.Busy && _session.WildMenu?.Snapshot.Phase == "Actions",
            "open real battle", 1500);
        await CaptureDeveloperViewport("developer-battle");
        TrainerProofKey(Key.Down);
        TrainerProofKey(Key.Right);
        TrainerProofKey(Key.Z);
        await WaitDeveloperFrame(() => _session.SaveBlockedReason is null && !_battleVisual003.Busy, "return from battle", 1200);
        var trained = _session.Party.Slots.OfType<PartyPokemon>().Single(member => member.Personality == follower.Personality);
        OpenDeveloperTool(DeveloperText.Followers, DeveloperMemberLabel(trained));
        if (_session.FollowerPersonality != trained.Personality)
            throw new InvalidOperationException("The follower menu did not select the trained reserve.");
        TrainerProofKey(Key.F10);
        OpenDeveloperTool(DeveloperText.Scenario, DeveloperText.SaveScenario);
        TrainerProofKey(Key.F10);
        var candidate = _saveStore.Load(_saveSlot, _session).Candidate;
        if (candidate?.FollowerPersonality != trained.Personality)
            throw new InvalidOperationException("The scenario save did not preserve the selected follower.");
        var loaded = candidate?.Party.Active;
        if (loaded?.Pokemon.Species != SpeciesId.Grovyle || !loaded.Moves.Any(move => move.MoveId == (int)MoveId.Pursuit))
            throw new InvalidOperationException("The development save did not persist the evolution and learned move.");
    }

    private async Task VerifyDeveloperTrainingEditors()
    {
        int slot = _session.Party.Slots.ToList().FindIndex(member => member?.Pokemon.Species == SpeciesId.Zigzagoon);
        if (slot < 0) throw new InvalidOperationException("Expected the scenario's reserve Zigzagoon.");
        var before = _session.Party.Slots[slot]!;
        uint exp = before.Pokemon.Experience;
        byte target = (byte)(before.Pokemon.Level + 1);

        OpenDeveloperTool(DeveloperText.Team, DeveloperText.GiveExp, DeveloperMemberLabel(before));
        TypeDeveloperNumber(7);
        await CaptureDeveloperViewport("developer-give-exp");
        TrainerProofKey(Key.Enter);
        if (_session.Party.Slots[slot]!.Pokemon.Experience != exp + 7 || _session.EvolutionOwnsInput)
            throw new InvalidOperationException("Give EXP did not apply the requested amount to the reserve slot.");

        TrainerProofKey(Key.X);
        SelectDeveloperEntry(DeveloperText.SetLevel);
        SelectDeveloperEntry(DeveloperMemberLabel(before));
        TypeDeveloperNumber(target);
        await CaptureDeveloperViewport("developer-set-level");
        TrainerProofKey(Key.Enter);
        var updated = _session.Party.Slots[slot]!;
        if (updated.Pokemon.Level != target || updated.Pokemon.Experience !=
                ExperienceTables.For(updated.Pokemon.GetSpeciesFacts().GrowthRate, target) ||
            !updated.Moves.SequenceEqual(before.Moves) || updated.MaxHp <= before.MaxHp || _session.EvolutionOwnsInput)
            throw new InvalidOperationException("Set Level did not update the requested level and stats while keeping the moves.");
        TrainerProofKey(Key.F10);
    }

    private static void TypeDeveloperNumber(int value)
    {
        foreach (char digit in value.ToString(System.Globalization.CultureInfo.InvariantCulture))
        {
            var code = (Key)((int)Key.Key0 + digit - '0');
            using var down = new InputEventKey { PhysicalKeycode = code, Keycode = code, Unicode = digit, Pressed = true };
            using var up = new InputEventKey { PhysicalKeycode = code, Keycode = code, Unicode = digit, Pressed = false };
            Input.ParseInputEvent(down);
            Input.ParseInputEvent(up);
            Input.FlushBufferedEvents();
        }
    }

    private async Task VerifyDeveloperCandyLearningAndEvolution()
    {
        var before = _session.Party.Active!;
        var moves = MovePpPersistence.Learn([], SourceProgressionRules067.InitialMoves(before.Pokemon.Species, before.Pokemon.Level));
        if (before.Pokemon.Species != SpeciesId.Treecko || before.Pokemon.Level != 15 || moves.Length != 4)
            throw new InvalidOperationException("Expected Treecko's four level-15 moves for the candy fixture.");
        moves[0] = moves[0] with { CurrentPp = (byte)(moves[0].MaxPp - 1) };
        _session.Party.SetSlot(_session.Party.ActiveSlot, before with { Moves = moves });
        ushort candies = _session.GameState.Inventory.Count(ItemId.RareCandy);

        OpenDeveloperTool(DeveloperText.Team);
        await CaptureDeveloperViewport("developer-tools");
        SelectDeveloperEntry(DeveloperText.UseRareCandy);
        SelectDeveloperEntry(DeveloperMemberLabel(before));
        await WaitDeveloperFrame(() => _session.CurrentEvolution?.Phase == EvolutionPhase.YesNo, "offer a move replacement", 500);
        if (_session.Party.Active?.Pokemon is not { Species: SpeciesId.Treecko, Level: 16 } ||
            _session.GameState.Inventory.Count(ItemId.RareCandy) != candies - 1)
            throw new InvalidOperationException("The candy did not raise Treecko by one level and consume one item.");
        await CaptureDeveloperViewport("developer-rare-candy-choice");
        TrainerProofKey(Key.Z);
        await WaitDeveloperFrame(() => _session.CurrentEvolution?.MoveSummary?.Summary?.LearningMove is not null,
            "render the move summary picker");
        TrainerProofKey(Key.Down);
        if (_session.CurrentEvolution?.SelectedMove != 1)
            throw new InvalidOperationException("The Summary picker did not select the second move.");
        await CaptureDeveloperViewport("developer-rare-candy-summary");
        TrainerProofKey(Key.Z);
        await WaitDeveloperFrame(() => _session.CurrentEvolution?.Phase == EvolutionPhase.IntroText, "start the real evolution", 750);
        if (_session.Party.Active!.Moves[0] != moves[0] || _session.Party.Active.Moves[1].MoveId != (int)MoveId.Pursuit)
            throw new InvalidOperationException("Treecko did not replace only the requested move before evolution.");
        await CaptureDeveloperViewport("developer-evolution");
        await WaitDeveloperFrame(() => !_session.EvolutionOwnsInput, "finish the real evolution", 1800);
        if (_session.Party.Active.Pokemon is not { Species: SpeciesId.Grovyle, Level: 16 } ||
            _session.Party.Active.Personality != before.Personality)
            throw new InvalidOperationException("The candy did not commit the actual evolution by identity.");
    }

    private void VerifyDeveloperFieldPreferences()
    {
        var arguments = OS.GetCmdlineUserArgs();
        var profile = ProjectSettings.GlobalizePath("user://");
        var developer = GameLaunchStorage.Resolve(profile, arguments);
        var normal = GameLaunchStorage.Resolve(profile, arguments.Where(argument => argument != "--developer-mode").ToArray());
        var developerStore = new FrontendPreferencesStore(developer.PreferencesDirectory);
        var normalStore = new FrontendPreferencesStore(normal.PreferencesDirectory);
        byte[] ReadNormal() => System.IO.File.Exists(normalStore.Path) ? System.IO.File.ReadAllBytes(normalStore.Path) : [];
        var normalBefore = ReadNormal();
        var speed = _session.EffectiveOptions.TextSpeed;

        TrainerProofKey(Key.Enter);
        var menu = _session.Events!.Menus!;
        int remaining = menu.Snapshot.Entries.Count;
        while (remaining-- > 0 && menu.Snapshot.Entries[menu.Snapshot.Selection] != "OPTION") TrainerProofKey(Key.Down);
        TrainerProofKey(Key.Z);
        if (_fieldOptions008 is null) throw new InvalidOperationException("The ordinary field options did not open.");
        TrainerProofKey(Key.Right);
        TrainerProofKey(Key.X);
        TrainerProofKey(Key.X);
        if (developerStore.Load().EffectiveOptions.TextSpeed == speed || !normalBefore.SequenceEqual(ReadNormal()) || _productPause)
            throw new InvalidOperationException("The development options did not save in their own profile.");
    }

    private void OpenDeveloperTool(params string[] path)
    {
        TrainerProofKey(Key.F10);
        if (_developerFieldMenu?.Visible != true) throw new InvalidOperationException("F10 did not open the development tools.");
        foreach (var entry in path) SelectDeveloperEntry(entry);
    }

    private void SelectDeveloperEntry(string label)
    {
        if (_developerFieldMenu is not { Visible: true } menu)
            throw new InvalidOperationException("Expected the development menu to be visible.");
        for (int item = 0; item < menu.EntryCount; item++)
        {
            if (menu.SelectedLabel == label)
            {
                TrainerProofKey(Key.Z);
                return;
            }
            TrainerProofKey(Key.Down);
        }
        throw new InvalidOperationException("Development menu entry is unavailable: " + label);
    }

    private async Task WaitDeveloperFrame(Func<bool> ready, string stage, int frames = 240)
    {
        for (int i = 0; i < frames; i++)
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            if (ready()) return;
            if (_battleVisual003.WaitingForConfirmation || _session.CurrentEvolution?.WaitingForConfirmation == true ||
                (!_battleVisual003.Busy && _session.WildMenu?.Phase is "Message" or "Result"))
                TrainerProofKey(Key.Z);
        }
        throw new InvalidOperationException("Development playtest timed out: " + stage);
    }

    private async Task CaptureDeveloperViewport(string name)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        Directory.CreateDirectory(_evidence!);
        using var image = GetViewport().GetTexture().GetImage();
        if (image.SavePng(Path.Combine(_evidence!, name + ".png")) != Error.Ok)
            throw new IOException("Could not capture the development menu.");
    }
}
