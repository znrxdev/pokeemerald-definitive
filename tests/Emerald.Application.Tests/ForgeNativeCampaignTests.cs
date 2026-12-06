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
        Wait(game, () => battle.Phase is TrainerCampaignPhase098.Intro or TrainerCampaignPhase098.Active);
        Assert.Contains(game.Actors, actor => actor is { LocalId: "ranger", X: 7, Y: 4 });
        Assert.Equal("SuspendedForBattle", events.Snapshot.Phase);
        Assert.Equal(noIntro ? TrainerCampaignPhase098.Active : TrainerCampaignPhase098.Intro, battle.Phase);
        if (!noIntro) Confirm(game);
        string owner = events.Snapshot.ExecutionId!;
        for (int turnIndex = 0; turnIndex < 10 && battle.Phase == TrainerCampaignPhase098.Active; turnIndex++)
        {
            var turn = events.SubmitTrainerMove098(owner, MoveId.QuickAttack);
            Assert.True(turn?.Player.Executed, events.Snapshot.LastResult);
        }
        Assert.Equal(TrainerCampaignPhase098.DefeatText, battle.Phase);
        Assert.True(game.Party.Active!.Pokemon.Experience > beforeExp);
        Assert.Equal(0u, game.GameState.Wallet.Money);
        Confirm(game);
        Wait(game, () => events.Snapshot.Dialogue is not null);
        if (bagFull)
        {
            Assert.Equal("Your Bag is full. The trial is complete.", events.Snapshot.Dialogue!.Text);
            Confirm(game);
            Wait(game, () => events.Snapshot.Dialogue is not null);
        }
        Assert.Equal("The meadow is open for field practice.", events.Snapshot.Dialogue!.Text);
        Confirm(game);
        Wait(game, () => game.SaveBlockedReason is null);
        Assert.Equal(120u, game.GameState.Wallet.Money);
        Assert.Equal(bagFull ? ushort.MaxValue : 1, game.GameState.Inventory.Count(ItemId.GreatBall));
        Assert.Equal(new MapPosition(map.Id, x, 3), game.WorldSnapshot.Position);

        var restored = game.CreateGameSaveCandidate(GameSaveIdentityCodec001.Decode(GameSaveIdentityCodec001.Encode(game)));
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
        if (blocked) Wait(game, () => !events.IsActive);
        else
        {
            Wait(game, () => events.TrainerBattles?.Phase == TrainerCampaignPhase098.Intro);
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
            var reserve = SourceProgressionRules067.CreateOrdinaryWild(SpeciesId.Treecko, 70, ref seed);
            game.Party.Add(reserve);
        }
        var events = game.Events!;
        var battle = events.TrainerBattles!;
        Wait(game, () => events.Snapshot.Dialogue is not null, () => game.Tick(Facing.Up));
        Confirm(game);
        Wait(game, () => battle.Phase == TrainerCampaignPhase098.Intro);
        Confirm(game);
        string owner = events.Snapshot.ExecutionId!;
        Assert.NotNull(events.SubmitTrainerMove098(owner, MoveId.QuickAttack));
        Assert.True(game.Party.Slots[0]!.IsFainted);
        if (hasReserve)
        {
            Assert.Equal(TrainerBattlePhase.AwaitingForcedPlayerSwitch, battle.ActiveSession!.Phase);
            Assert.True(events.Snapshot.InputLocked);
            Assert.True(events.SwitchTrainerPlayer098(owner, 1, forced: true));
            Assert.Equal(1, game.Party.ActiveSlot);
            Assert.Equal(TrainerBattlePhase.Active, battle.ActiveSession.Phase);
            Assert.True(events.DiagnosticAbort(owner).Accepted);
        }
        else
        {
            Assert.Equal(TrainerCampaignPhase098.Lost, battle.Phase);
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
        var wild = new LandWildEncounter067(game.GameState);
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

    private static TraversalSession Start(NativeProject project, ushort x)
    {
        var content = NativeWorldAdapter.Adapt(project, new string('a', 64));
        var state = ApplicationGameState.Empty(1);
        var seed = new Sfc32Random(2);
        var lead = SourceProgressionRules067.CreateOrdinaryWild(SpeciesId.Treecko, 18, ref seed);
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
