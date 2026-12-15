using Emerald.Battle;
using Emerald.Content;
using Emerald.Core;
using Emerald.World;
using Xunit;
using MapPosition = Emerald.World.MapPosition;

namespace Emerald.Application.Tests;

public sealed class NativeWildBattleTests
{
    private const ushort Magikarp = (ushort)SpeciesId.Magikarp;
    private const ushort Zigzagoon = (ushort)SpeciesId.Zigzagoon;
    private static string Fixture => Path.Combine(AppContext.BaseDirectory, "ForgeCampaign");

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OpponentDepartureResumesOnlyTheSelectedBranch(bool separate)
    {
        var game = Prepare([
            new WildBattleAction(Zigzagoon, 2, AllowEscape: false, FleeOnLowPlayerHp: true,
                OnEscape: [new SetFlagAction("shared")],
                OnOpponentFlee: separate ? [new SetFlagAction("opponent")] : null),
            new SetFlagAction("finished")
        ]);
        AddLead(game, 5, MoveId.Harden);
        game.Party.UpdateSlot(0, mon => mon with { CurrentHp = 1 });
        Interact(game);
        Command(game, CampaignBattleCommand.Confirm);
        Command(game, CampaignBattleCommand.Confirm);
        Assert.Equal(EncounterOutcome.OpponentEscaped, game.WildBattle!.Outcome);
        Assert.DoesNotContain(Flag("finished"), game.WorldSnapshot.Flags);
        FinishBattle(game);
        game.Tick(null);
        game.Tick(null);
        Assert.Equal(separate, game.WorldSnapshot.Flags.Contains(Flag("opponent")));
        Assert.Equal(!separate, game.WorldSnapshot.Flags.Contains(Flag("shared")));
        Assert.Contains(Flag("finished"), game.WorldSnapshot.Flags);
        Assert.False(game.Events!.IsActive);
    }

    [Fact]
    public void VictoryGivesExperienceAndOnlyResumesAfterResultAndNeutralInput()
    {
        var game = Prepare([
            new WildBattleAction(Magikarp, 5, AllowEscape: false, AllowCapture: true,
                OnWin: [new SetFlagAction("won")],
                OnEscape: [new SetFlagAction("escaped")],
                OnCapture: [new SetFlagAction("captured")]),
            new SetFlagAction("finished")
        ]);
        AddLead(game, 30, MoveId.GigaDrain);
        var before = game.Party.Active!;
        var point = game.WorldSnapshot.Position;
        Interact(game);
        Assert.False(game.WildBattle!.RunAllowed);
        Assert.False(game.WildBattle.CaptureAllowed);
        Assert.True(game.WildOwnsInput);
        Assert.NotNull(game.SaveBlockedReason);
        Assert.False(game.TryCommand(Facing.Right));

        Command(game, CampaignBattleCommand.Down);
        Command(game, CampaignBattleCommand.Right);
        Command(game, CampaignBattleCommand.Confirm);
        Assert.Equal(EncounterOutcome.Active, game.WildBattle.Outcome);
        Assert.Contains("prohibited", game.WildMenu!.Snapshot.Message);
        Command(game, CampaignBattleCommand.Confirm);
        Command(game, CampaignBattleCommand.Left);
        Command(game, CampaignBattleCommand.Up);
        Command(game, CampaignBattleCommand.Confirm);
        Command(game, CampaignBattleCommand.Confirm);
        Assert.Equal(EncounterOutcome.Won, game.WildBattle.Outcome);
        Assert.Contains(game.WildMenu!.Snapshot.Phase, new[] { "Message", "Result" });
        Assert.DoesNotContain(Flag("won"), game.WorldSnapshot.Flags);
        Assert.DoesNotContain(Flag("finished"), game.WorldSnapshot.Flags);

        FinishBattle(game);
        game.Tick(Facing.Right);
        Assert.DoesNotContain(Flag("won"), game.WorldSnapshot.Flags);
        Assert.Equal(point, game.WorldSnapshot.Position);
        game.Tick(null);
        game.Tick(null);
        Assert.Contains(Flag("won"), game.WorldSnapshot.Flags);
        Assert.Contains(Flag("finished"), game.WorldSnapshot.Flags);
        Assert.DoesNotContain(Flag("escaped"), game.WorldSnapshot.Flags);
        Assert.DoesNotContain(Flag("captured"), game.WorldSnapshot.Flags);
        Assert.Equal(before.Personality, game.Party.Active!.Personality);
        Assert.True(game.Party.Active.Pokemon.Experience > before.Pokemon.Experience);
        Assert.False(game.Events!.IsActive);
        Assert.Null(game.SaveBlockedReason);
        Walk(game, Facing.Right);
        Assert.NotEqual(point, game.WorldSnapshot.Position);

        // Un segundo encuentro conserva la ruta ordinaria de entrada tras la devolución del control.
        Walk(game, Facing.Left);
        Assert.Equal(point, game.WorldSnapshot.Position);
        Assert.True(game.TryCommand(Facing.Up));
        for (int tick = 0; tick < 32; tick++)
            game.Tick(null);
        Interact(game);
        Assert.NotEqual("wild:1", game.WildBattle!.Id);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void VictoryWaitsForEvolutionOrReleasesItIfTheEventIsCancelled(bool abort)
    {
        var game = Prepare([new WildBattleAction(Magikarp, 5, OnWin: [new SetFlagAction("won")])]);
        AddLead(game, 15, MoveId.GigaDrain);
        var growth = SpeciesCatalog.Get(SpeciesId.Treecko).GrowthRate;
        game.Party.UpdateSlot(0, mon => mon with
        {
            Pokemon = mon.Pokemon with { Experience = ExperienceTables.For(growth, 16) - 1 }
        });
        var original = game.Party.Active!.Pokemon;
        var random = game.GameState.RandomState;
        Interact(game);
        Command(game, CampaignBattleCommand.Confirm);
        Command(game, CampaignBattleCommand.Confirm);
        FinishBattle(game);
        Assert.True(game.BattleEvolutionOwnsInput105);
        game.Tick(null);
        Assert.DoesNotContain(Flag("won"), game.WorldSnapshot.Flags);

        game.StartEvolutionScene105();
        if (abort)
            Assert.True(game.Events!.DiagnosticAbort(game.Events.Snapshot.ExecutionId!).Accepted);
        else
        {
            for (int tick = 0; tick < 6000 && game.Evolution105 is { } scene; tick++)
            {
                if (scene.WaitingForConfirmation)
                    scene.Handle(CampaignMenuCommand001.Confirm);
                bool effect = scene.Phase == EvolutionPhase105.Transformation &&
                    scene.AnimationTick == SourceEvolutionPresentation105.ExpSoundTick;
                game.TickEvolution105(new(scene.Cues.Count, effect, false));
            }
        }

        Assert.False(game.EvolutionOwnsInput105);
        Assert.False(game.BattleEvolutionOwnsInput105);
        Assert.Null(game.WildEvolutionResult105);
        Assert.Null(game.Evolution105);
        Assert.Null(game.WildBattle);
        game.Tick(null);
        game.Tick(null);
        if (abort)
        {
            Assert.DoesNotContain(Flag("won"), game.WorldSnapshot.Flags);
            Assert.Equal(original, game.Party.Active!.Pokemon);
            Assert.Equal(random, game.GameState.RandomState);
        }
        else
        {
            Assert.Contains(Flag("won"), game.WorldSnapshot.Flags);
            Assert.Equal(SpeciesId.Grovyle, game.Party.Active!.Pokemon.Species);
        }
        Assert.Null(game.SaveBlockedReason);
    }

    [Fact]
    public void EscapeRoutesOnlyToEscapeAndContinuesOnTheSameMap()
    {
        var game = Prepare([
            new WildBattleAction(Magikarp, 1,
                OnWin: [new SetFlagAction("won")],
                OnEscape: [new SetFlagAction("escaped")]),
            new SetFlagAction("finished")
        ]);
        AddLead(game, 30, MoveId.GigaDrain);
        var point = game.WorldSnapshot.Position;
        Interact(game);
        Assert.True(game.WildBattle!.RunAllowed);
        Command(game, CampaignBattleCommand.Down);
        Command(game, CampaignBattleCommand.Right);
        Command(game, CampaignBattleCommand.Confirm);
        Assert.Equal(EncounterOutcome.Escaped, game.WildBattle.Outcome);
        FinishBattle(game);
        game.Tick(null);
        game.Tick(null);
        Assert.Contains(Flag("escaped"), game.WorldSnapshot.Flags);
        Assert.Contains(Flag("finished"), game.WorldSnapshot.Flags);
        Assert.DoesNotContain(Flag("won"), game.WorldSnapshot.Flags);
        Assert.Equal(point, game.WorldSnapshot.Position);
        Assert.Null(game.SaveBlockedReason);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LossEitherResumesTheAuthoredBranchOrRecoversSafelyWhenWhiteoutUnavailable(bool authoredRecovery)
    {
        NativeAction[]? onLoss = authoredRecovery ? [new HealPartyAction(), new SetFlagAction("lost")] : null;
        var game = Prepare([
            new WildBattleAction(Zigzagoon, 8, OnLoss: onLoss, OnWin: [new SetFlagAction("won")]),
            new SetFlagAction("finished")
        ]);
        AddLead(game, 5, MoveId.Harden);
        game.Party.UpdateSlot(0, mon => mon with { CurrentHp = 1 });
        var point = game.WorldSnapshot.Position;
        var random = game.GameState.RandomState;
        Interact(game);
        for (int turn = 0; turn < 30 && game.WildBattle!.Outcome == EncounterOutcome.Active; turn++)
            Command(game, CampaignBattleCommand.Confirm);
        Assert.Equal(EncounterOutcome.Lost, game.WildBattle!.Outcome);
        Assert.DoesNotContain(Flag("lost"), game.WorldSnapshot.Flags);
        FinishBattle(game);
        game.Tick(null);
        game.Tick(null);
        Assert.Null(game.Whiteout);
        Assert.Null(game.WildBattle);
        Assert.Null(game.SaveBlockedReason);
        Assert.Equal(point, game.WorldSnapshot.Position);
        Assert.DoesNotContain(Flag("won"), game.WorldSnapshot.Flags);
        if (authoredRecovery)
        {
            Assert.Contains(Flag("finished"), game.WorldSnapshot.Flags);
            Assert.Contains(Flag("lost"), game.WorldSnapshot.Flags);
            Assert.Equal(game.Party.Active!.MaxHp, game.Party.Active.CurrentHp);
        }
        else
        {
            Assert.DoesNotContain(Flag("finished"), game.WorldSnapshot.Flags);
            Assert.DoesNotContain(Flag("lost"), game.WorldSnapshot.Flags);
            Assert.Equal((ushort)1, game.Party.Active!.CurrentHp);
            Assert.Equal(random, game.GameState.RandomState);
            Assert.StartsWith("EventFailed:", game.Events!.Snapshot.LastResult);
        }
    }

    [Fact]
    public void MissingUsablePartyFailsBeforeConsumingRandomnessOrContinuing()
    {
        var game = Prepare([new WildBattleAction(Magikarp, 5), new SetFlagAction("finished")]);
        var before = game.GameState.RandomState;
        var result = EventProductCommands.Activate(game);
        Assert.False(result.Accepted);
        Assert.Contains("usable Pokémon", result.Reason);
        game.Tick(null);
        Assert.Null(game.WildBattle);
        Assert.Equal(before, game.GameState.RandomState);
        Assert.DoesNotContain(Flag("finished"), game.WorldSnapshot.Flags);
        Assert.Null(game.SaveBlockedReason);
    }

    [Fact]
    public void AuthorizedCaptureUsesCampaignAcquisitionThenResumesTheCaptureBranch()
    {
        var project = Project([
            new WildBattleAction((ushort)SpeciesId.Slakoth, 5, AllowCapture: true,
                OnWin: [new SetFlagAction("won")], OnCapture: [new SetFlagAction("captured")]),
            new SetFlagAction("finished")
        ]);
        var map = project.Maps[0];
        project.Maps[0] = map with { CampaignRegion = "MAPSEC_PETALBURG_WOODS" };
        var (maps, events, reset, scripts, doors) = LegalNewGameTests.Content();
        var content = NativeWorldAdapter.Adapt(project, new string('a', 64), maps.Maps, events, scopeProgressToPackage: true);
        var game = NewGameSessionFactory.Create(content.Maps, content.Events, new("HOENN", PlayerAvatar.Brendan),
            reset, scripts, doors, _ => WarpResourceStatus.Available, new(TextSpeed.Instant), 1, new WorldClock(() => 0));
        var position = new MapPosition(map.Id, 4, 5);
        game.PrepareForgeCampaign(position, _ => false);
        foreach (var item in new[] { ItemId.PokeBall, ItemId.GreatBall, ItemId.PremierBall })
            Assert.True(game.GameState.Inventory.TryRemove(item, game.GameState.Inventory.Count(item)));

        Assert.True(game.TryCommand(Facing.Up));
        for (int tick = 0; tick < 36; tick++)
            game.Tick(null);
        int count = game.Party.Count;
        ushort balls = game.GameState.Inventory.Count(ItemId.MasterBall);
        Interact(game);
        Assert.True(game.WildBattle!.CaptureAllowed);
        Command(game, CampaignBattleCommand.Right);
        Command(game, CampaignBattleCommand.Confirm);
        Command(game, CampaignBattleCommand.Right);
        Command(game, CampaignBattleCommand.Confirm);
        Command(game, CampaignBattleCommand.Confirm);
        for (int step = 0; step < 40 && game.WildMenu is { } menu; step++)
            Command(game, menu.Phase == "CaptureNameQuestion" ? CampaignBattleCommand.Cancel : CampaignBattleCommand.Confirm);

        Assert.Null(game.WildMenu);
        Assert.DoesNotContain(Flag("captured"), game.WorldSnapshot.Flags);
        game.Tick(null);
        game.Tick(null);
        Assert.Contains(Flag("captured"), game.WorldSnapshot.Flags);
        Assert.Contains(Flag("finished"), game.WorldSnapshot.Flags);
        Assert.DoesNotContain(Flag("won"), game.WorldSnapshot.Flags);
        Assert.Equal(position, game.WorldSnapshot.Position);
        Assert.Equal(balls - 1, game.GameState.Inventory.Count(ItemId.MasterBall));
        Assert.Equal(count + 1, game.Party.Count);
        var captured = Assert.Single(game.Party.Slots, mon => mon?.Pokemon.Species == SpeciesId.Slakoth)!;
        Assert.Equal((byte)ItemId.MasterBall, captured.Origin005!.BallId);
        Assert.Null(game.SaveBlockedReason);
    }

    [Fact]
    public void AuthoredEncounterAfterChampionDoesNotChangeRandomEncounterNews()
    {
        var game = Prepare([new WildBattleAction(Magikarp, 5, OnWin: [new SetFlagAction("won")])]);
        AddLead(game, 30, MoveId.GigaDrain);
        var save = game.CaptureGameSave();
        game = game.CreateGameSaveCandidate(save with
        {
            World = save.World with
            {
                Flags = [.. save.World.Flags, "FLAG_SYS_GAME_CLEAR"],
                Variables = new(save.World.Variables) { ["VAR_DAILY_WILDS"] = 6 }
            }
        });
        Interact(game);
        Command(game, CampaignBattleCommand.Confirm);
        Command(game, CampaignBattleCommand.Confirm);
        FinishBattle(game);
        game.Tick(null);
        game.Tick(null);
        Assert.Contains(Flag("won"), game.WorldSnapshot.Flags);
        Assert.Equal(6, game.WorldSnapshot.Vars["VAR_DAILY_WILDS"]);
        Assert.Null(game.GameState.TelevisionRestriction002);
        Assert.Null(game.SaveBlockedReason);
    }

    [Fact]
    public void CancellingAnActiveEncounterRestoresItsCheckpointAndFieldControl()
    {
        var game = Prepare([
            new SetFlagAction("before-battle"),
            new WildBattleAction(Magikarp, 5),
            new SetFlagAction("after-battle")
        ]);
        AddLead(game, 30, MoveId.GigaDrain);
        var before = game.Party.Active!.Pokemon;
        var random = game.GameState.RandomState;
        Interact(game);
        var events = game.Events!;
        Assert.True(events.DiagnosticAbort(events.Snapshot.ExecutionId!).Accepted);
        game.Tick(null);
        Assert.Contains(Flag("before-battle"), game.WorldSnapshot.Flags);
        Assert.DoesNotContain(Flag("after-battle"), game.WorldSnapshot.Flags);
        Assert.Equal(before, game.Party.Active!.Pokemon);
        Assert.Equal(random, game.GameState.RandomState);
        Assert.Null(game.WildBattle);
        Assert.Null(game.SaveBlockedReason);
        Assert.True(game.TryCommand(Facing.Right));
    }

    [Fact]
    public void InvalidOpponentsAndDormantBranchesAreValidated()
    {
        var project = Project([new WildBattleAction(Magikarp, 0, AllowCapture: false,
            OnCapture: [new SetActorVisibleAction("missing-actor", true)])]);
        var diagnostics = NativeContentValidation.Validate(project, image => NativeContentFiles.ReadImage(Fixture, image));
        Assert.Contains(diagnostics, diagnostic => diagnostic.Code == "wild-battle-opponent");
        Assert.Contains(diagnostics, diagnostic => diagnostic.Location.Contains("/onCapture/", StringComparison.Ordinal));
    }

    private static NativeProject Project(NativeAction[] actions)
    {
        var project = NativeContentFiles.Parse<NativeProject>(File.ReadAllBytes(Path.Combine(Fixture, "native-campaign.json")));
        var map = project.Maps[0];
        int index = Array.FindIndex(map.Events, entry => entry.Id == "notice");
        map.Events[index] = map.Events[index] with { Actions = actions };
        return NativeContentFiles.Parse<NativeProject>(NativeContentFiles.Encode(project));
    }

    private static TraversalSession Prepare(NativeAction[] actions)
    {
        var project = Project(actions);
        Assert.Empty(NativeContentValidation.Validate(project, image => NativeContentFiles.ReadImage(Fixture, image)));
        var content = NativeWorldAdapter.Adapt(project, new string('f', 64), scopeProgressToPackage: true);
        return new(content.Maps, project.Maps[0].Id, 4, 5, Facing.Up, eventContent: content.Events,
            gameState: ApplicationGameState.Empty(1));
    }

    private static void AddLead(TraversalSession game, byte level, MoveId move)
    {
        var random = new Sfc32Random(27);
        var lead = SourceProgressionRules067.CreateOrdinaryWild(SpeciesId.Treecko, level, ref random);
        byte pp = MoveCatalog.Get(move).Pp;
        game.Party.Add(lead with { Moves = [new((int)move, pp, pp)] });
        game.Party.SelectActive(0);
    }

    private static void Interact(TraversalSession game)
    {
        var result = EventProductCommands.Activate(game);
        Assert.True(result.Accepted, result.Reason);
        Assert.True(game.Events!.IsActive);
        Assert.Equal(WorldEventPhase.SuspendedForWildBattle.ToString(), game.Events.Snapshot.Phase);
    }

    private static void Command(TraversalSession game, CampaignBattleCommand command)
    {
        var view = game.WildMenu!.Snapshot;
        Assert.True(game.SubmitWildCommand(view.ExecutionId, view.Revision, command), view.Message);
    }

    private static void Walk(TraversalSession game, Facing direction)
    {
        for (int tick = 0; tick < 20; tick++)
            game.Tick(direction);
        for (int tick = 0; tick < 32; tick++)
            game.Tick(null);
    }

    private static void FinishBattle(TraversalSession game)
    {
        for (int index = 0; index < 80 && game.WildMenu is not null; index++)
            Command(game, CampaignBattleCommand.Confirm);
        Assert.Null(game.WildMenu);
    }

    private static string Flag(string id) => NativeWorldAdapter.FlagKey("forge-native-campaign-lab:" + id);
}
