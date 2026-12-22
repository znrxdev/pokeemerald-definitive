using Emerald.Battle;
using Emerald.Content;
using Emerald.Core;
using Emerald.World;
using Xunit;
using MapPosition = Emerald.World.MapPosition;

namespace Emerald.Application.Tests;

public sealed class ForgeNativeCampaignTests
{
    private static string Fixture => Path.Combine(AppContext.BaseDirectory, "ForgeCampaign");
    private static NativeProject Project() => NativeContentFiles.Parse<NativeProject>(
        File.ReadAllBytes(Path.Combine(Fixture, "native-campaign.json")));

    [Theory]
    [InlineData(SpeciesId.Carvanha, MoveId.Bite)]
    [InlineData(SpeciesId.Zubat, MoveId.Astonish)]
    public void TrainerWithAnExecutableRuntimeProfileDoesNotRequireAuthoringMetadata(SpeciesId species, MoveId move)
    {
        var project = Project();
        var trainer = Assert.Single(project.Trainers!);
        project.Trainers![0] = trainer with { Party = [new((ushort)species, 14, [(ushort)move])] };
        Assert.Empty(Validate(project));
        var game = Start(project, 3);
        var events = game.Events!;
        var campaign = events.TrainerBattles!;
        Wait(game, () => events.Snapshot.Dialogue is not null, () => game.Tick(Facing.Up));
        Confirm(game);
        Wait(game, () => campaign.Phase == TrainerCampaignPhase.Intro);
        Confirm(game);
        var encounter = campaign.ActiveSession!;
        var turn = encounter.Battle;
        Assert.Equal(MoveCatalog.Get(move).Pp, turn.OpponentPp[move]);
        var menu = new TrainerBattleMenu(events);
        foreach (var command in new[] { CampaignBattleCommand.Confirm, CampaignBattleCommand.Confirm })
        {
            var view = menu.Snapshot!;
            Assert.True(menu.Handle(view.ExecutionId, view.Revision, command));
        }
        Assert.NotNull(encounter.LastResolvedTurn);
    }

    [Theory]
    [InlineData(MoveId.Supersonic)]
    [InlineData(MoveId.Astonish)]
    public void TrainerCanResolveTheFirstTurnOfAMixedRoster(MoveId opponentMove)
    {
        var project = Project();
        var trainer = Assert.Single(project.Trainers!);
        project.Trainers![0] = trainer with
        {
            Party = [new((ushort)SpeciesId.Zubat, 14, [(ushort)opponentMove]),
                new((ushort)SpeciesId.Carvanha, 14, [(ushort)MoveId.Bite])]
        };
        var game = Start(project, 3);
        game.Party.UpdateSlot(0, member => member with { Moves = [BattleMove(MoveId.Thunderbolt)] });
        var events = game.Events!;
        Wait(game, () => events.Snapshot.Dialogue is not null, () => game.Tick(Facing.Up));
        Confirm(game);
        Wait(game, () => events.TrainerBattles!.Phase == TrainerCampaignPhase.Intro);
        Confirm(game);
        var turn = events.SubmitTrainerMove(events.Snapshot.ExecutionId!, MoveId.Thunderbolt, false, out var rejected);
        Assert.True(turn is not null, rejected ?? events.Snapshot.LastResult);
    }

    [Fact]
    public void TrainerDrainContinuesAfterTheFirstFaintAndAnUnsupportedMoveCanBeRetried()
    {
        var project = Project();
        var ranger = Assert.Single(project.Trainers!);
        project.Trainers![0] = ranger with
        {
            Party = [new(129, 5, [150], Ability: 33), new(129, 6, [150], Ability: 33), new(129, 7, [150], Ability: 33)]
        };
        Assert.Empty(Validate(project));
        var game = Start(project, 3);
        game.Party.UpdateSlot(0, member => member with
        {
            CurrentHp = (ushort)(member.MaxHp - 12),
            Moves = [BattleMove(MoveId.MegaDrain), BattleMove(MoveId.MudSport)]
        });
        var events = game.Events!;
        var campaign = events.TrainerBattles!;
        Wait(game, () => events.Snapshot.Dialogue is not null, () => game.Tick(Facing.Up));
        Confirm(game);
        Wait(game, () => campaign.Phase == TrainerCampaignPhase.Intro);
        Confirm(game);
        var menu = new TrainerBattleMenu(events);
        var battle = campaign.ActiveSession!.Battle;
        uint experience = game.Party.Active!.Pokemon.Experience;
        ushort firstOpponentHp = battle.OpponentHp;
        ushort hp = battle.PlayerHp;
        Press(CampaignBattleCommand.Confirm);
        Press(CampaignBattleCommand.Confirm);
        var turn = campaign.ActiveSession.LastResolvedTurn!.Value;
        Assert.Equal(hp + Math.Min(12, firstOpponentHp / 2), turn.PlayerHp);
        Assert.Equal(0, turn.OpponentHp);
        Assert.Equal(TrainerCampaignPhase.Active, campaign.Phase);
        Assert.Equal(1, campaign.ActiveSession.TrainerActiveSlot);
        Assert.Equal(MoveCatalog.Get(MoveId.MegaDrain).Pp - 1, battle.PlayerPp[MoveId.MegaDrain]);
        Assert.True(game.Party.Active!.Pokemon.Experience > experience);
        Assert.Equal(0u, campaign.Wallet.Money);

        Press(CampaignBattleCommand.Confirm); // Return from the successful turn.
        var before = menu.Snapshot!;
        var random = campaign.RandomState;
        Press(CampaignBattleCommand.Confirm);
        Press(CampaignBattleCommand.Right);
        Press(CampaignBattleCommand.Confirm);
        var rejected = menu.Snapshot!;
        Assert.Equal("Message", rejected.Phase);
        Assert.Contains("unavailable", rejected.Message);
        Assert.Equal(before.ExecutionId, rejected.ExecutionId);
        Assert.Equal((before.PlayerHp, before.OpponentHp), (rejected.PlayerHp, rejected.OpponentHp));
        Assert.Equal(random, campaign.RandomState);
        Assert.Equal(MoveCatalog.Get(MoveId.MudSport).Pp, battle.PlayerPp[MoveId.MudSport]);
        Assert.Equal(turn, campaign.ActiveSession.LastResolvedTurn);
        Assert.True(events.Snapshot.InputLocked);
        Assert.Equal(0u, campaign.Wallet.Money);

        Press(CampaignBattleCommand.Confirm);
        for (int i = 0; i < 2; i++)
        {
            Assert.Equal("Actions", menu.Snapshot!.Phase);
            Press(CampaignBattleCommand.Confirm);
            Press(CampaignBattleCommand.Confirm);
            if (i == 0) Press(CampaignBattleCommand.Confirm);
        }
        Assert.Equal(TrainerCampaignPhase.DefeatText, campaign.Phase);
        Confirm(game);
        Wait(game, () => events.Snapshot.Dialogue is not null);
        Assert.Equal("The meadow is open for field practice.", events.Snapshot.Dialogue!.RawText);
        Confirm(game);
        Wait(game, () => game.SaveBlockedReason is null);
        Assert.Equal(120u, campaign.Wallet.Money);
        Assert.Equal(1, game.GameState.Inventory.Count(ItemId.GreatBall));
        Assert.False(events.IsActive);
        Wait(game, () => !events.RequiresNeutralInput);
        Wait(game, () => game.WorldSnapshot.Position.Y == 4 && game.Snapshot.Phase == "Idle", () => game.Tick(Facing.Down));

        void Press(CampaignBattleCommand command)
        {
            var view = menu.Snapshot!;
            Assert.True(menu.Handle(view.ExecutionId, view.Revision, command));
        }
    }

    [Fact]
    public void WildDrainRejectionKeepsTheSameEncounterAndGigaDrainCanFinishIt()
    {
        var game = Start(Project(), 3);
        game.Party.UpdateSlot(0, member => member with
        {
            CurrentHp = (ushort)(member.MaxHp - 12),
            Moves = [BattleMove(MoveId.GigaDrain), BattleMove(MoveId.MudSport)]
        });
        var seed = new Sfc32Random(32);
        var foe = SourceProgressionRules.CreateOrdinaryWild(SpeciesId.Magikarp, 6, ref seed);
        var session = new EncounterBattleSession("wild-drain", game.GameState, foe, new(0, 0));
        var random = session.RandomState;
        var rejected = session.Submit(new(session.Id, session.Revision, EncounterActionKind.Move, MoveId.MudSport));
        Assert.False(rejected.Accepted);
        Assert.Equal(EncounterOutcome.Active, rejected.Outcome);
        Assert.False(session.RewardsPending);
        Assert.Equal(0, session.Revision);
        Assert.Equal(random, session.RandomState);
        Assert.Equal(MoveCatalog.Get(MoveId.MudSport).Pp, session.Battle.PlayerPp[MoveId.MudSport]);

        var accepted = session.Submit(new(session.Id, session.Revision, EncounterActionKind.Move, MoveId.GigaDrain));
        Assert.True(accepted.Accepted);
        Assert.Equal(EncounterOutcome.Won, accepted.Outcome);
        Assert.True(accepted.Turn?.Player.DrainHealHp > 0);
        Assert.NotEqual(random, session.RandomState);
    }

    private static MoveState BattleMove(MoveId move)
    {
        byte pp = MoveCatalog.Get(move).Pp;
        return new((int)move, pp, pp);
    }

    [Theory]
    [InlineData(3, false, false)]
    [InlineData(5, true, true)]
    public void TrialSuspendsForRealVictoryThenPersistsRewardsAndActorVisibility(ushort x, bool bagFull, bool noIntro)
    {
        var project = Project();
        var map = project.Maps[0];
        if (noIntro)
        {
            var trial = map.Events[0];
            map.Events[0] = trial with { Actions = trial.Actions.Select(action => action is TrainerBattleAction trainer
                ? trainer with { Intro = null } : action).ToArray() };
        }
        Assert.Empty(Validate(project));
        var game = Start(project, x);
        if (bagFull) Assert.True(game.GameState.Inventory.TryAdd(ItemId.GreatBall, ushort.MaxValue));
        uint beforeExp = game.Party.Active!.Pokemon.Experience;
        var events = game.Events!;
        Wait(game, () => events.Snapshot.Dialogue is not null, () => game.Tick(Facing.Up));
        Assert.Equal(new MapPosition(map.Id, x, 3), game.WorldSnapshot.Position);
        Assert.Contains(game.Actors, actor => actor is { LocalId: "guide", X: 4, Y: 3 });
        long step = game.Snapshot.StepId;
        game.Tick(Facing.Left);
        Assert.Equal(step, game.Snapshot.StepId);
        Assert.True(events.Snapshot.InputLocked);
        Assert.Throws<InvalidOperationException>(() => game.CaptureGameSave());

        Confirm(game);
        var battle = events.TrainerBattles!;
        Wait(game, () => battle.Phase is TrainerCampaignPhase.Intro or TrainerCampaignPhase.Active);
        Assert.Contains(game.Actors, actor => actor is { LocalId: "ranger", X: 7, Y: 4 });
        Assert.Equal("SuspendedForBattle", events.Snapshot.Phase);
        Assert.Equal(noIntro ? TrainerCampaignPhase.Active : TrainerCampaignPhase.Intro, battle.Phase);
        if (!noIntro) Confirm(game);
        string owner = events.Snapshot.ExecutionId!;
        for (int turnIndex = 0; turnIndex < 10 && battle.Phase == TrainerCampaignPhase.Active; turnIndex++)
        {
            var turn = events.SubmitTrainerMove(owner, MoveId.QuickAttack);
            Assert.True(turn?.Player.Executed, events.Snapshot.LastResult);
        }
        Assert.Equal(TrainerCampaignPhase.DefeatText, battle.Phase);
        Assert.True(game.Party.Active!.Pokemon.Experience > beforeExp);
        Assert.Equal(0u, game.GameState.Wallet.Money);
        Confirm(game);
        Wait(game, () => events.Snapshot.Dialogue is not null);
        if (bagFull)
        {
            Assert.Equal("Your Bag is full. The trial is complete.", events.Snapshot.Dialogue!.Text);
            Assert.Equal($"forge://{project.Id}/{map.Id}/trial/9/ifFull/0", events.LastActionSource);
            Assert.Equal(events.LastActionSource, events.Snapshot.Dialogue.SourcePath);
            Confirm(game);
            Wait(game, () => events.Snapshot.Dialogue is not null);
        }
        Assert.Equal("The meadow is open for field practice.", events.Snapshot.Dialogue!.Text);
        Assert.Equal($"forge://{project.Id}/{map.Id}/trial/14", events.LastActionSource);
        Confirm(game);
        Wait(game, () => game.SaveBlockedReason is null);
        Assert.Equal(120u, game.GameState.Wallet.Money);
        Assert.Equal(bagFull ? ushort.MaxValue : 1, game.GameState.Inventory.Count(ItemId.GreatBall));
        Assert.Equal(new MapPosition(map.Id, x, 3), game.WorldSnapshot.Position);

        var restored = game.CreateGameSaveCandidate(GameSaveSerializer.Decode(GameSaveSerializer.Encode(game)));
        Assert.Equal(1, restored.WorldSnapshot.Vars[NativeWorldAdapter.VariableKey("garden-stage")]);
        Assert.Contains(NativeWorldAdapter.FlagKey("trial-finished"), restored.WorldSnapshot.Flags);
        Assert.Equal("notice", Assert.Single(restored.Actors).LocalId);
        Wait(restored, () => restored.WorldSnapshot.Position.Y == 4 && restored.Snapshot.Phase == "Idle", () => restored.Tick(Facing.Down));
        Assert.False(restored.Events!.IsActive);
        Assert.Equal(120u, restored.GameState.Wallet.Money);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InterruptedSceneRestoresActorsAndFieldOwnership(bool blocked)
    {
        var project = Project();
        var map = project.Maps[0];
        if (blocked) map.Terrain[map.Index(new(7, 4))] = NativeTerrain.Blocked;
        var game = Start(project, 3);
        var events = game.Events!;
        Wait(game, () => events.Snapshot.Dialogue is not null, () => game.Tick(Facing.Up));
        Confirm(game);
        if (blocked)
        {
            Wait(game, () => !events.IsActive);
            string action = $"forge://{project.Id}/{map.Id}/trial/5";
            Assert.Equal(action, events.LastActionSource);
            Assert.Contains(action, events.Snapshot.LastResult);
        }
        else
        {
            Wait(game, () => events.TrainerBattles?.Phase == TrainerCampaignPhase.Intro);
            Assert.True(events.DiagnosticAbort(events.Snapshot.ExecutionId!).Accepted);
        }
        Wait(game, () => game.SaveBlockedReason is null);
        Assert.False(events.Snapshot.InputLocked);
        Assert.DoesNotContain(game.Actors, actor => actor.LocalId == "ranger");
        Assert.Contains(game.Actors, actor => actor is { LocalId: "guide", X: 4, Y: 1 });
        Assert.Equal(new MapPosition(map.Id, 3, 4), game.WorldSnapshot.Position);
        Assert.Equal(0u, game.GameState.Wallet.Money);
        Assert.Equal(0, game.WorldSnapshot.Vars.GetValueOrDefault(NativeWorldAdapter.VariableKey("garden-stage")));
        game.Tick(null);
        Wait(game, () => game.WorldSnapshot.Position.Y == 5 && game.Snapshot.Phase == "Idle", () => game.Tick(Facing.Down));
        game.Tick(null);
        Wait(game, () => events.Snapshot.Dialogue is not null, () => game.Tick(Facing.Up));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AuthoredTrainerUsesNormalDefeatAndForcedSwitchOwnership(bool hasReserve)
    {
        var project = Project();
        project.Trainers![0].Party[0] = project.Trainers[0].Party[0] with { Level = 22 };
        var game = Start(project, 3);
        game.Party.SetSlot(0, game.Party.Active! with { CurrentHp = 1 });
        if (hasReserve)
        {
            var seed = new Sfc32Random(3);
            var reserve = SourceProgressionRules.CreateOrdinaryWild(SpeciesId.Treecko, 70, ref seed);
            game.Party.Add(reserve);
        }
        var events = game.Events!;
        var battle = events.TrainerBattles!;
        Wait(game, () => events.Snapshot.Dialogue is not null, () => game.Tick(Facing.Up));
        Confirm(game);
        Wait(game, () => battle.Phase == TrainerCampaignPhase.Intro);
        Confirm(game);
        string owner = events.Snapshot.ExecutionId!;
        Assert.NotNull(events.SubmitTrainerMove(owner, MoveId.QuickAttack));
        Assert.True(game.Party.Slots[0]!.IsFainted);
        if (hasReserve)
        {
            Assert.Equal(TrainerBattlePhase.AwaitingForcedPlayerSwitch, battle.ActiveSession!.Phase);
            Assert.True(events.Snapshot.InputLocked);
            Assert.True(events.SwitchTrainerPlayer(owner, 1, forced: true));
            Assert.Equal(1, game.Party.ActiveSlot);
            Assert.Equal(TrainerBattlePhase.Active, battle.ActiveSession.Phase);
            Assert.True(events.DiagnosticAbort(owner).Accepted);
        }
        else
        {
            Assert.Equal(TrainerCampaignPhase.Lost, battle.Phase);
            Assert.Equal("TrainerLost", events.Snapshot.LastResult);
        }
        game.Tick(null);
        Assert.False(events.IsActive);
        Assert.False(events.Snapshot.InputLocked);
        Assert.DoesNotContain(game.Actors, actor => actor.LocalId == "ranger");
        Assert.Equal(0u, game.GameState.Wallet.Money);
        Assert.Equal(0, game.GameState.Inventory.Count(ItemId.GreatBall));
        Assert.Equal(0, game.WorldSnapshot.Vars.GetValueOrDefault(NativeWorldAdapter.VariableKey("garden-stage")));
    }

    [Fact]
    public void NativeLandSlotsUseOrderedWeightsInclusiveLevelsAndOrdinaryRepel()
    {
        var project = Project();
        var game = Start(project, 3);
        var map = game.Catalogue.Find(project.Maps[0].Id)!;
        var wild = new LandWildEncounter(game.GameState);
        var lead = game.Party.Active!;
        for (int step = 0; step < 4; step++)
            Assert.Equal(WildStepStatus.Immunity, wild.Step(map.Id, 2, lead, authoredLand: map.LandEncounters).Status);
        var before = wild.RandomState;
        Assert.Equal(WildStepStatus.NoEncounter, wild.Step(map.Id, 0, lead, authoredLand: map.LandEncounters).Status);
        Assert.Equal(before, wild.RandomState);
        WildStepResult? chosen = null;
        for (int step = 0; step < 12 && chosen?.Slot is null; step++)
        {
            chosen = wild.Step(map.Id, 2, lead, repelSteps: 3, authoredLand: map.LandEncounters);
            Assert.NotEqual(WildStepStatus.Unsupported, chosen.Status);
        }
        Assert.Equal(WildStepStatus.NoEncounter, chosen!.Status);
        Assert.Contains("Repel", chosen.Reason);
        var speciesSeen = new HashSet<SpeciesId>();
        var levelsSeen = new HashSet<byte>();
        for (int step = 0; step < 80; step++)
        {
            var result = wild.Step(map.Id, 2, lead, authoredLand: map.LandEncounters);
            if (result.Opponent is not { } opponent) continue;
            bool first = result.SlotRoll < 70;
            Assert.Equal(first ? 0 : 1, result.Slot);
            Assert.Equal(first ? SpeciesId.Poochyena : SpeciesId.Zigzagoon, opponent.Pokemon.Species);
            Assert.InRange(opponent.Pokemon.Level, (byte)4, (byte)5);
            speciesSeen.Add(opponent.Pokemon.Species);
            levelsSeen.Add(opponent.Pokemon.Level);
        }
        Assert.Equal(2, speciesSeen.Count);
        Assert.Equal(2, levelsSeen.Count);
    }

    [Fact]
    public void InvalidBattleReferencesAndSlotWeightsAreReportedAtBuildTime()
    {
        var project = Project();
        var map = project.Maps[0];
        var table = Assert.Single(map.Encounters!);
        table.Slots[0] = table.Slots[0] with { Weight = 20 };
        var diagnostics = Validate(project with { Trainers = [] });
        Assert.Contains(diagnostics, issue => issue.Code == "encounter-weight-total");
        Assert.Contains(diagnostics, issue => issue.Code == "unknown-trainer");
    }

    [Theory]
    [InlineData(NativeTerrain.Grass)]
    [InlineData(NativeTerrain.EncounterGround)]
    public void NativeLandSlakothCanBeCaughtAndRestoredThroughCampaignSave(NativeTerrain encounterTerrain)
    {
        var project = Project();
        var map = project.Maps[0];
        for (int index = 0; index < map.Terrain.Length; index++)
            if (map.Terrain[index] == NativeTerrain.Grass) map.Terrain[index] = encounterTerrain;
        project.Maps[0] = map with
        {
            CampaignRegion = "MAPSEC_PETALBURG_WOODS",
            Encounters = [new(NativeEncounterMethod.Land, 180, [new((ushort)SpeciesId.Slakoth, 5, 6, 100)])]
        };
        Assert.Empty(Validate(project));
        var (maps, events, reset, scripts, doors) = LegalNewGameTests.Content();
        var native = NativeWorldAdapter.Adapt(project, new string('a', 64), maps.Maps, events);
        var session = NewGameSessionFactory.Create(native.Maps, native.Events, new("HOENN", PlayerAvatar.Brendan),
            reset, scripts, doors, _ => WarpResourceStatus.Available, new(TextSpeed.Instant), 1, new WorldClock(() => 0));
        session.PrepareForgeCampaign(new MapPosition(map.Id, 6, 6), _ => false);
        foreach (var item in new[] { ItemId.PokeBall, ItemId.GreatBall, ItemId.PremierBall })
            Assert.True(session.GameState.Inventory.TryRemove(item, session.GameState.Inventory.Count(item)));

        for (int attempt = 0; attempt < 24 && session.WildMenu is null; attempt++)
        {
            Facing direction = session.WorldSnapshot.Position.X == 6 ? Facing.Right : Facing.Left;
            long step = session.Snapshot.StepId;
            Wait(session, () => session.Snapshot.StepId > step, () => session.Tick(direction));
            Wait(session, () => session.Snapshot.Phase == "Idle");
        }
        var battle = Assert.IsType<EncounterBattleMenu>(session.WildMenu);
        Assert.Equal(SpeciesId.Slakoth, battle.Snapshot.Opponent);
        var at = session.WorldSnapshot.Position;
        int count = session.Party.Count;
        ushort balls = session.GameState.Inventory.Count(ItemId.MasterBall);

        Press(CampaignBattleCommand.Right);
        Press(CampaignBattleCommand.Confirm);
        Press(CampaignBattleCommand.Right);
        Press(CampaignBattleCommand.Confirm);
        Press(CampaignBattleCommand.Confirm);
        for (int i = 0; session.WildMenu is { } menu && i < 12; i++)
            Press(menu.Phase == "CaptureNameQuestion" ? CampaignBattleCommand.Cancel : CampaignBattleCommand.Confirm);
        Assert.Null(session.WildMenu);
        Assert.Equal(at, session.WorldSnapshot.Position);
        Assert.Equal(balls - 1, session.GameState.Inventory.Count(ItemId.MasterBall));
        Assert.Equal(count + 1, session.Party.Count);
        var caught = Assert.Single(session.Party.Slots, member => member?.Pokemon.Species == SpeciesId.Slakoth)!;
        Assert.Equal(SourceTruantRules.Truant, caught.Pokemon.AbilityId);
        Assert.Equal((byte)ItemId.MasterBall, caught.Origin005!.BallId);
        Assert.Contains(caught.Moves, move => (MoveId)move.MoveId == MoveId.Yawn);
        Wait(session, () => session.SaveBlockedReason is null);
        var restored = session.CreateGameSaveCandidate(GameSaveSerializer.Decode(GameSaveSerializer.Encode(session)));
        Assert.Equal(at, restored.WorldSnapshot.Position);
        Assert.Contains(restored.Party.Slots, member => member?.Personality == caught.Personality);

        void Press(CampaignBattleCommand command)
        {
            var view = session.WildMenu!.Snapshot;
            Assert.True(session.SubmitWildCommand(view.ExecutionId, view.Revision, command), $"{view.Phase}: {command}");
        }
    }

    [Fact]
    public void AuthoredLedgeUsesTheOrdinaryJumpAndRejectsReverseTraversal()
    {
        var project = Project();
        var map = project.Maps[0];
        var ledge = new NativePoint(3, 4);
        map.Terrain[map.Index(ledge)] = NativeTerrain.LedgeUp;
        project.Maps[0] = map with { StepTriggers = null };
        Assert.Empty(Validate(project));
        var game = Start(project, 3);
        game.Tick(Facing.Up);
        Assert.Equal("LedgeJump", game.Snapshot.Phase);
        Wait(game, () => game.Snapshot.Phase == "Idle");
        Assert.Equal(new MapPosition(map.Id, 3, 3), game.WorldSnapshot.Position);
        Assert.Equal(1, game.Snapshot.CompletedSteps);
        for (int tick = 0; tick < TraversalSession.TurnTicks + 3; tick++) game.Tick(Facing.Down);
        Assert.Equal(new MapPosition(map.Id, 3, 3), game.WorldSnapshot.Position);
        Assert.Equal(1, game.Snapshot.CompletedSteps);

        map.Terrain[map.Index(new(3, 3))] = NativeTerrain.Blocked;
        Assert.Contains(Validate(project), issue => issue.Code == "ledge-landing");
    }

    [Fact]
    public void StudioAuthoredSceneFieldsSurviveNativeProjectRoundTrip()
    {
        var project = Project();
        var map = project.Maps[0];
        var actors = map.Actors.Select(actor => actor.Id == "guide"
            ? actor with { VisibleWhen = new NativeActorVisibility("guide-on-stage", false) }
            : actor).ToArray();
        var events = map.Events.Select(entry => entry.Id switch
        {
            "trial" => entry with
            {
                Actions = entry.Actions.Select(action => action is MoveActorAction { Actor: "guide" } move
                    ? move with { Steps = [NativeFacing.Left, NativeFacing.Down, NativeFacing.Up] }
                    : action).ToArray()
            },
            "notice" => entry with
            {
                Actions = [new IfTrainerDefeatedAction("garden-ranger",
                    [new FaceActorAction("ranger", NativeFacing.Right), new SayAction("Recorded.")],
                    [new SetActorVisibleAction("ranger", false)])]
            },
            _ => entry
        }).ToArray();
        var triggers = map.StepTriggers!.Select((trigger, index) =>
            trigger with { Variable = "garden-stage", Value = (ushort)(index + 1) }).ToArray();
        var edited = project with { Maps = [map with { Actors = actors, Events = events, StepTriggers = triggers }] };

        var reopened = NativeContentFiles.Parse<NativeProject>(NativeContentFiles.Encode(edited));
        var roundTripMap = Assert.Single(reopened.Maps);
        Assert.Equal(new NativeActorVisibility("guide-on-stage", false),
            roundTripMap.Actors.Single(actor => actor.Id == "guide").VisibleWhen);
        Assert.Equal(new[] { NativeFacing.Left, NativeFacing.Down, NativeFacing.Up },
            Assert.IsType<MoveActorAction>(roundTripMap.Events.Single(entry => entry.Id == "trial").Actions
                .First(action => action is MoveActorAction { Actor: "guide" })).Steps);
        var trainerBattle = Assert.Single(roundTripMap.Events.Single(entry => entry.Id == "trial").Actions
            .OfType<TrainerBattleAction>());
        Assert.Equal(("garden-ranger", "Let's test your team.", "Well done, trainer."),
            (trainerBattle.Trainer, trainerBattle.Intro, trainerBattle.Defeat));
        var defeated = Assert.IsType<IfTrainerDefeatedAction>(Assert.Single(
            roundTripMap.Events.Single(entry => entry.Id == "notice").Actions));
        Assert.Equal("garden-ranger", defeated.Trainer);
        var face = Assert.IsType<FaceActorAction>(defeated.Then[0]);
        Assert.Equal("ranger", face.Actor);
        Assert.Equal(NativeFacing.Right, face.Direction);
        Assert.Equal(new SetActorVisibleAction("ranger", false), Assert.IsType<SetActorVisibleAction>(Assert.Single(defeated.Otherwise!)));
        Assert.Equal(
            new[] { ("west", new NativePoint(3, 4), "trial", "garden-stage", (ushort)1),
                ("east", new NativePoint(5, 4), "trial", "garden-stage", (ushort)2) },
            roundTripMap.StepTriggers!.Select(trigger =>
                (trigger.Id, trigger.At, trigger.Event, trigger.Variable, trigger.Value)));
        Assert.Empty(NativeContentValidation.Validate(reopened,
            image => NativeContentFiles.ReadImage(Fixture, image)));
    }

    private static IReadOnlyList<ContentDiagnostic> Validate(NativeProject project) =>
        NativeContentValidation.Validate(project, image => NativeContentFiles.ReadImage(Fixture, image));

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void CutTreeRequiresBadgeAndUserAndOnlyClearsAfterConfirmation(bool badge, bool knows)
    {
        var project = Project();
        var id = project.Maps[0].Id;
        project.Maps[0] = project.Maps[0] with { StepTriggers = [] };
        var edit = Forge.Core.ForgeWorkspace.PlaceCutTree(project, id, "sapling", new(3, 4));
        var reopened = NativeContentFiles.Parse<NativeProject>(NativeContentFiles.Encode(edit));
        Assert.Empty(Validate(reopened));
        var content = NativeWorldAdapter.Adapt(reopened, new string('a', 64));
        var state = ApplicationGameState.Empty(1);
        var seed = new Sfc32Random(2);
        var user = SourceProgressionRules.CreateOrdinaryWild(SpeciesId.Treecko, 18, ref seed);
        var move = knows ? MoveId.Cut : MoveId.QuickAttack;
        state.Party.Add(user with { Nickname = "Fern", CurrentHp = 0, Moves = [new((int)move, 0, MoveCatalog.Get(move).Pp)] });
        state.Party.Add(SourceProgressionRules.CreateOrdinaryWild(SpeciesId.Treecko, 18, ref seed) with
            { Moves = [BattleMove(move)] });
        state.Party.SelectActive(1);
        var game = new TraversalSession(content.Maps, id, 3, 5, Facing.Up,
            startup: new(0, badge ? ["FLAG_BADGE01_GET"] : [], "test", []), eventContent: content.Events, gameState: state);
        var events = game.Events!;
        for (int i = 0; i < 8; i++) game.Tick(null);
        Assert.True(EventProductCommands.Activate(game).Accepted);
        if (!badge || !knows)
        {
            Assert.Null(events.AuthoredChoice);
            Confirm(game);
            Wait(game, () => !events.IsActive);
            Assert.Contains(game.Actors, a => a.LocalId == "sapling");
            return;
        }
        if (events.CanConfirmDialogue) Confirm(game);
        Wait(game, () => events.AuthoredChoice is not null);
        var prompt = events.AuthoredChoice!;
        Assert.True(events.SelectAuthoredChoice(prompt.ExecutionId, prompt.Revision, cancel: true).Accepted);
        Wait(game, () => !events.IsActive);
        Assert.Contains(game.Actors, a => a.LocalId == "sapling");
        Assert.True(EventProductCommands.Activate(game).Accepted);
        if (events.CanConfirmDialogue) Confirm(game);
        Wait(game, () => events.AuthoredChoice is not null);
        prompt = events.AuthoredChoice!;
        Assert.True(events.SelectAuthoredChoice(prompt.ExecutionId, prompt.Revision).Accepted);
        Wait(game, () => events.CanConfirmDialogue);
        Assert.Null(events.LastFieldEffect);
        Assert.Contains("Fern", events.Snapshot.Dialogue!.Text);
        Confirm(game);
        Wait(game, () => !events.IsActive);
        Assert.DoesNotContain(game.Actors, a => a.LocalId == "sapling");
        game.Tick(null);
        Assert.Equal(new MapPosition(id, 3, 4), events.LastFieldEffect?.Target);
        for (int i = 0; i < 35 && game.WorldSnapshot.Position.Y != 4; i++) game.Tick(Facing.Up);
        Assert.True(game.WorldSnapshot.Position.Y == 4, game.Snapshot.ToString());
        Wait(game, () => game.SaveBlockedReason == null);
        var restored = game.CreateGameSaveCandidate(GameSaveSerializer.Decode(GameSaveSerializer.Encode(game)));
        Assert.DoesNotContain(restored.Actors, a => a.LocalId == "sapling");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RockSmashMenuUsesConfiguredActorAndRequiresBadge(bool authorized)
    {
        var project = Project();
        var map = project.Maps[0];
        const string obstacle = "test-obstacle";
        var actor = new NativeActor(obstacle, new(3, 4), NativeFacing.Down, "guide", obstacle)
        {
            VisibleWhen = new NativeActorVisibility(obstacle, false)
        };
        var access = new AllCondition([new HasBadgeCondition(3), new FieldMoveCondition(FieldMove.RockSmash)]);
        var action = new NativeEvent(obstacle, [new IfAction(access,
            [new SetFlagAction(obstacle)], [new SayAction("Access denied.")])]);
        project.Maps[0] = map with { Actors = [.. map.Actors, actor], Events = [.. map.Events, action], StepTriggers = [] };
        var resources = LegalNewGameTests.Content();
        var content = NativeWorldAdapter.Adapt(project, new string('a', 64), resources.Maps.Maps, resources.Events);
        var state = ApplicationGameState.Empty(1);
        var seed = new Sfc32Random(2);
        state.Party.Add(SourceProgressionRules.CreateOrdinaryWild(SpeciesId.Treecko, 18, ref seed)
            with { Moves = [BattleMove(MoveId.RockSmash)] });
        state.Party.SelectActive(0);
        var game = new TraversalSession(content.Maps, map.Id, 3, 5, Facing.Up,
            startup: new(0, authorized ? ["FLAG_BADGE03_GET"] : ["FLAG_BADGE02_GET"], "test", []),
            eventContent: content.Events, gameState: state, options: new(TextSpeed.Instant));
        for (int i = 0; i < 8; i++) game.Tick(null);
        var menu = game.Events!.Menus!;
        void Press(CampaignMenuCommand command) => Assert.True(menu.Handle(menu.Snapshot.Revision, command));
        void Choose(string entry)
        {
            for (int i = 0; i < 12 && menu.Snapshot.Entries[menu.Snapshot.Selection] != entry; i++)
                Press(CampaignMenuCommand.Down);
            Assert.Equal(entry, menu.Snapshot.Entries[menu.Snapshot.Selection]);
            Press(CampaignMenuCommand.Confirm);
        }
        menu.OpenField();
        Choose("POKéMON");
        Press(CampaignMenuCommand.Confirm);
        Choose("ROCK SMASH");
        if (authorized)
        {
            Wait(game, () => !game.Events.IsActive);
            Assert.DoesNotContain(game.Actors, a => a.LocalId == obstacle);
            Assert.False(menu.IsOpen);
        }
        else
        {
            Assert.Equal("Notice", menu.Page);
            Assert.Contains(game.Actors, a => a.LocalId == obstacle);
        }
    }

    [Fact]
    public void PartyCutRejectsUnrelatedActorsAndUsesTheSelectedMemberForTheTree()
    {
        var project = Project();
        var map = project.Maps[0];
        project.Maps[0] = map with
        {
            StepTriggers = [],
            Actors = [.. map.Actors, new NativeActor("neighbor", new(2, 5), NativeFacing.Right, "guide", "notice")]
        };
        var edit = Forge.Core.ForgeWorkspace.PlaceCutTree(project, map.Id, "sapling", new(3, 4));
        var resources = LegalNewGameTests.Content();
        var content = NativeWorldAdapter.Adapt(edit, new string('a', 64), resources.Maps.Maps, resources.Events);
        var state = ApplicationGameState.Empty(1);
        var seed = new Sfc32Random(2);
        foreach (string name in new[] { "Fern", "Leaf" })
            state.Party.Add(SourceProgressionRules.CreateOrdinaryWild(SpeciesId.Treecko, 18, ref seed)
                with { Nickname = name, Moves = [BattleMove(MoveId.Cut)] });
        state.Party.SelectActive(0);
        var game = new TraversalSession(content.Maps, map.Id, 3, 5, Facing.Left,
            startup: new(0, ["FLAG_BADGE01_GET"], "test", []), eventContent: content.Events, gameState: state,
            options: new(TextSpeed.Instant));
        var events = game.Events!;
        var menu = events.Menus!;
        void Press(CampaignMenuCommand cmd) => Assert.True(menu.Handle(menu.Snapshot.Revision, cmd));
        void Choose(string label)
        {
            for (int i = 0; i < 12 && menu.Snapshot.Entries[menu.Snapshot.Selection] != label; i++)
                Press(CampaignMenuCommand.Down);
            Assert.Equal(label, menu.Snapshot.Entries[menu.Snapshot.Selection]);
            Press(CampaignMenuCommand.Confirm);
        }
        void Cut()
        {
            menu.OpenField();
            Choose("POKéMON");
            Press(CampaignMenuCommand.Down);
            Press(CampaignMenuCommand.Confirm);
            Choose("CUT");
        }
        for (int i = 0; i < 8; i++) game.Tick(null);
        Cut();
        Assert.Equal("Notice", menu.Page);
        Assert.False(events.IsActive);
        for (int i = 0; menu.IsOpen && i < 6; i++) Press(CampaignMenuCommand.Cancel);
        Assert.False(menu.IsOpen);
        game.Tick(Facing.Up);
        Wait(game, () => game.Snapshot.Facing == Facing.Up && game.Snapshot.Phase == "Idle");
        Cut();
        Assert.False(menu.IsOpen);
        void AdvanceDialogue()
        {
            if (events.CanConfirmDialogue) Assert.True(EventProductCommands.Activate(game).Accepted);
            game.Tick(null);
        }
        Wait(game, () => events.AuthoredChoice != null, AdvanceDialogue);
        var prompt = events.AuthoredChoice!;
        Assert.True(events.SelectAuthoredChoice(prompt.ExecutionId, prompt.Revision).Accepted);
        Wait(game, () => events.CanConfirmDialogue);
        Assert.Contains("Leaf", events.Snapshot.Dialogue!.Text);
        Assert.True(EventProductCommands.Activate(game).Accepted);
        Wait(game, () => !events.IsActive, AdvanceDialogue);
        game.Tick(null);
        Assert.DoesNotContain(game.Actors, a => a.LocalId == "sapling");
        Wait(game, () => game.Snapshot.Y == 4, () => game.Tick(Facing.Up));
    }

    [Fact]
    public void ChangingMapsRestoresVisitFlagsOnly()
    {
        var north = new NativeMap("MAP_NORTH", "North", 5, 5, "garden", new(0, 0), new NativeTerrain[25], [])
        {
            Connections = [new(NativeFacing.Down, "MAP_SOUTH")],
            Actors = [new("switch", new(2, 3), NativeFacing.Down, "guide", "toggle"),
                new NativeActor("gate", new(1, 3), NativeFacing.Down, "guide", "toggle")
                    { VisibleWhen = new("open", false) { ResetOnExit = true } }],
            Events = [new("toggle", [new SetFlagAction("open"), new SetFlagAction("reward")])]
        };
        var south = new NativeMap("MAP_SOUTH", "South", 5, 5, "garden", new(0, 0), new NativeTerrain[25], [])
            { Connections = [new(NativeFacing.Up, north.Id)] };
        var content = NativeWorldAdapter.Adapt(new(1, "crossing", "Crossing", [], [north, south]), new string('a', 64));
        var game = new TraversalSession(content.Maps, north.Id, 2, 4, Facing.Up,
            eventContent: content.Events, gameState: ApplicationGameState.Empty(1));
        Assert.True(EventProductCommands.Activate(game).Accepted);
        game.Tick(null);
        Assert.DoesNotContain(game.Actors, a => a.LocalId == "gate");
        Wait(game, () => game.Snapshot.Map == south.Id && game.Snapshot.Phase == "Idle", () => game.Tick(Facing.Down));
        Wait(game, () => game.Snapshot.Map == north.Id && game.Snapshot.Phase == "Idle", () => game.Tick(Facing.Up));
        Assert.Contains(game.Actors, a => a.LocalId == "gate");
        Assert.Contains(NativeWorldAdapter.FlagKey("reward"), game.WorldSnapshot.Flags);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void FlashRequiresBadgeAndMapPermissionAndClearsOnExit(bool badge, bool allow)
    {
        var dark = new NativeMap("MAP_DARK", "Dark", 5, 5, "garden", new(0, 0), new NativeTerrain[25], [])
            { Connections = [new(NativeFacing.Down, "MAP_DAY")] };
        var day = new NativeMap("MAP_DAY", "Day", 5, 5, "garden", new(0, 0), new NativeTerrain[25], [])
            { Connections = [new(NativeFacing.Up, dark.Id)] };
        var project = new NativeProject(1, "light", "Light", [], [dark, day]);
        Assert.Throws<ArgumentException>(() => Forge.Core.ForgeWorkspace.SetLighting(project, dark.Id, new(-1)));
        var edit = Forge.Core.ForgeWorkspace.SetLighting(project, dark.Id, new(28, allow));
        var reopened = NativeContentFiles.Parse<NativeProject>(NativeContentFiles.Encode(edit));
        var source = LegalNewGameTests.Content();
        var content = NativeWorldAdapter.Adapt(reopened, new string('a', 64), source.Maps.Maps, source.Events);
        var state = ApplicationGameState.Empty(1);
        var seed = new Sfc32Random(2);
        state.Party.Add(SourceProgressionRules.CreateOrdinaryWild(SpeciesId.Treecko, 18, ref seed)
            with { Moves = [BattleMove(MoveId.Flash)] });
        state.Party.SelectActive(0);
        var game = new TraversalSession(content.Maps, dark.Id, 2, 4, Facing.Down,
            startup: new(0, badge ? ["FLAG_BADGE02_GET"] : [], "test", []), eventContent: content.Events, gameState: state);
        Assert.Equal(28, game.FieldLightRadius);
        var menu = game.Events!.Menus!;
        void Press(CampaignMenuCommand cmd) => Assert.True(menu.Handle(menu.Snapshot.Revision, cmd));
        void Choose(string label)
        {
            for (int i = 0; i < 12 && menu.Snapshot.Entries[menu.Snapshot.Selection] != label; i++)
                Press(CampaignMenuCommand.Down);
            Assert.Equal(label, menu.Snapshot.Entries[menu.Snapshot.Selection]);
            Press(CampaignMenuCommand.Confirm);
        }
        menu.OpenField();
        Choose("POKéMON");
        Press(CampaignMenuCommand.Confirm);
        Choose("FLASH");
        if (!badge || !allow)
        {
            Assert.Equal(28, game.FieldLightRadius);
            Assert.True(menu.IsOpen);
            return;
        }
        Assert.Null(game.FieldLightRadius);
        Assert.False(menu.IsOpen);
        var restored = game.CreateGameSaveCandidate(GameSaveSerializer.Decode(GameSaveSerializer.Encode(game)));
        Assert.Null(restored.FieldLightRadius);
        Wait(restored, () => restored.Snapshot.Map == day.Id && restored.Snapshot.Phase == "Idle", () => restored.Tick(Facing.Down));
        Wait(restored, () => restored.Snapshot.Map == dark.Id && restored.Snapshot.Phase == "Idle", () => restored.Tick(Facing.Up));
        Assert.Equal(28, restored.FieldLightRadius);
    }

    [Fact]
    public void BadgeClearsOnlyConfiguredDarkness()
    {
        var project = Project();
        var map = project.Maps[0];
        Assert.False(new NativeLighting(24, ClearOnBadge: 9).IsValid);
        project.Maps[0] = map with { Lighting = new(24, false, 12, 2) };
        var content = NativeWorldAdapter.Adapt(project, new string('a', 64));
        TraversalSession WithBadge(string badge) => new(content.Maps, map.Id, 3, 5, Facing.Up,
            startup: new(0, [badge], "test", []), eventContent: content.Events,
            gameState: ApplicationGameState.Empty(1));
        Assert.Equal(24, WithBadge("FLAG_BADGE01_GET").FieldLightRadius);
        Assert.Null(WithBadge("FLAG_BADGE02_GET").FieldLightRadius);
    }

    [Fact]
    public void DarknessCountsEachLocalSightTrainerOnce()
    {
        var project = Project();
        var map = project.Maps[0];
        var trainer = Assert.Single(project.Trainers!);
        var sight = new NativeTrainerSight(trainer.Id, 2, "Well played.");
        project.Maps[0] = map with
        {
            Lighting = new(24, false, 12),
            Actors = map.Actors.Select(a => a with { TrainerSight = sight }).ToArray()
        };
        var content = NativeWorldAdapter.Adapt(project, new string('a', 64));
        var flag = Assert.Single(content.Maps.Find(map.Id)!.LightingTrainerFlags);
        Assert.Equal(24, Start(project, 3).FieldLightRadius);
        var game = new TraversalSession(content.Maps, map.Id, 3, 5, Facing.Up,
            startup: new(0, [flag], "test", []), eventContent: content.Events, gameState: ApplicationGameState.Empty(1));
        Assert.Equal(36, game.FieldLightRadius);
    }

    private static TraversalSession Start(NativeProject project, ushort x)
    {
        var content = NativeWorldAdapter.Adapt(project, new string('a', 64));
        var state = ApplicationGameState.Empty(1);
        var seed = new Sfc32Random(2);
        var lead = SourceProgressionRules.CreateOrdinaryWild(SpeciesId.Treecko, 18, ref seed);
        byte pp = MoveCatalog.Get(MoveId.QuickAttack).Pp;
        state.Party.Add(lead with { Moves = [new((int)MoveId.QuickAttack, pp, pp)] });
        state.Party.SelectActive(0);
        return new(content.Maps, project.Maps[0].Id, x, 5, Facing.Up, eventContent: content.Events, gameState: state);
    }

    private static void Confirm(TraversalSession game)
    {
        var dialogue = game.Events!.Snapshot.Dialogue!;
        var result = game.Events.Confirm(dialogue.ExecutionId, dialogue.Revision);
        Assert.True(result.Accepted, result.Reason);
    }

    private static void Wait(TraversalSession game, Func<bool> ready, Action? advance = null)
    {
        for (int tick = 0; tick < 240 && !ready(); tick++)
        {
            if (advance is null) game.Tick(null);
            else advance();
        }
        Assert.True(ready(), game.Events!.Snapshot.LastResult);
    }
}
