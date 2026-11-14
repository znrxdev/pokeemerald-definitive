using System.Text.Json;
using Emerald.Battle;
using Emerald.Core;
using Emerald.MapImport;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

/// <summary>Controlled fixtures through product battle/World boundaries, without story-traversal claims.</summary>
public sealed class PostBattleEvolutionIntegration105Tests
{
    private static PartyPokemon Wurmple(uint personality, byte level = 6, bool shared = false)
    {
        var data = SpeciesCatalog.Get(SpeciesId.Wurmple);
        uint experience = ExperienceTables.For(data.GrowthRate, (byte)(level + 1)) - 1;
        var pokemon = new PersistentPokemon(SpeciesId.Wurmple, level, experience, NatureId.Hardy,
            IndividualValues.Max, new(6, 252, 0, 252, 0, 0), 19);
        return PartyPokemon.Create(personality, pokemon, [new(33, 35, 35)],
            heldItem: shared ? ItemId.ExpShare : null) with { AbilitySlot105 = 0, Pokerus = 0 };
    }

    private static TraversalSession Wild(bool second = false)
    {
        var source = LegalNewGameTests.Content();
        var bootstrap = new TraversalSession(source.Maps, "MAP_ROUTE101", 14, 12, Facing.Right,
            eventContent: source.Events, warpResources: _ => new(true, "source map fixture"),
            gameState: ApplicationGameState.Empty(1), doors: source.Doors, options: new(TextSpeed.Instant));
        var scene = new WorldScenePersistentState(true, null,
            "HEAL_LOCATION_LITTLEROOT_TOWN_BRENDANS_HOUSE_2F", [], [], null, null, []);
        var campaign = new CampaignStateV1(NewGameSessionFactory.RngContract, scene, new(true, 720), [],
            new uint?[PartyState.MaxPartySize]);
        var session = bootstrap.CreateGameSaveCandidate(bootstrap.CaptureGameSave(), new(1234), campaign);
        session.Party.Add(Wurmple(0x00050000));
        if (second) session.Party.Add(Wurmple(0x00040000, shared: true));
        session.Party.SelectActive(0);
        session.GameState.CampaignServices005 = new(session.Party)
            { Acquisition006 = CampaignAcquisitionState006.Fresh() };
        for (int tick = 0; tick < 4000 && session.WildMenu is null; tick++)
            session.Tick(session.Snapshot.X == 14 ? Facing.Right : Facing.Left);
        Assert.Null(session.WildFailure);
        Assert.NotNull(session.WildMenu);
        return session;
    }

    private static void FinishWild(TraversalSession session)
    {
        for (int command = 0; command < 96 && session.WildMenu is not null; command++)
        {
            var menu = session.WildMenu.Snapshot;
            Assert.True(session.SubmitWildCommand(menu.ExecutionId, menu.Revision, CampaignBattleCommand.Confirm));
        }
        Assert.Null(session.WildMenu);
        Assert.NotNull(session.WildBattle);
        Assert.Equal(EncounterOutcome.Won, session.WildBattle.Outcome);
        Assert.True(session.EvolutionOwnsInput105);
    }

    private static IReadOnlyList<EvolutionScene105> CompleteEvolution(TraversalSession session, bool cancel = false)
    {
        var scenes = new List<EvolutionScene105>();
        var position = session.WorldSnapshot.Position;
        session.StartEvolutionScene105();
        for (int tick = 0; tick < 9000 && session.EvolutionOwnsInput105; tick++)
        {
            var current = Assert.IsType<EvolutionScene105>(session.Evolution105);
            if (!scenes.Contains(current)) scenes.Add(current);
            Assert.NotNull(session.SaveBlockedReason);
            Assert.Throws<InvalidOperationException>(() => session.CaptureGameSave());
            Assert.False(session.TryCommand(Facing.Down));
            session.Tick(Facing.Down);
            Assert.Equal(position, session.WorldSnapshot.Position);
            bool effect = current.Phase == EvolutionPhase105.Transformation &&
                current.AnimationTick == SourceEvolutionPresentation105.ExpSoundTick;
            bool cancellation = cancel && current.AnimationTick + 1 == 263;
            session.TickEvolution105(new(current.Cues.Count, effect, false), cancellation);
            if (session.Evolution105 is { WaitingForConfirmation: true } waiting)
                Assert.True(waiting.Handle(CampaignMenuCommand001.Confirm));
        }
        Assert.False(session.EvolutionOwnsInput105, session.EvolutionFailure105);
        Assert.Null(session.Evolution105);
        return scenes;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OrdinaryWildReturnQueuesAllLeveledSlotsLearnsHardenAndReleasesWorldOnce(bool twoSlots)
    {
        var session = Wild(twoSlots);
        var party = session.Party;
        uint money = session.GameState.Wallet.Money;
        var flags = session.WorldSnapshot.Flags.Order().ToArray();
        FinishWild(session);
        Assert.All(session.Party.Slots.OfType<PartyPokemon>(), member => Assert.True(member.Pokemon.Level >= 7));
        Assert.All(session.Party.Slots.OfType<PartyPokemon>(), member => Assert.Equal(SpeciesId.Wurmple, member.Pokemon.Species));
        var random = session.GameState.Random;
        for (int draw = 0; draw < (twoSlots ? 320 : 160); draw++) random.Next16();
        var scenes = CompleteEvolution(session);
        Assert.Equal(twoSlots ? 2 : 1, scenes.Count);
        Assert.Equal((SpeciesId)266, session.Party.Slots[0]!.Pokemon.Species);
        if (twoSlots) Assert.Equal((SpeciesId)268, session.Party.Slots[1]!.Pokemon.Species);
        Assert.All(session.Party.Slots.OfType<PartyPokemon>(), member =>
        {
            Assert.Equal(61, member.Pokemon.AbilityId);
            Assert.Equal((byte)0, member.AbilitySlot105);
            Assert.Contains(member.Moves, move => move == new MoveState(106, 30, 30));
        });
        Assert.Same(party, session.Party);
        Assert.Equal(random.Capture(), session.GameState.RandomState);
        Assert.Equal(money, session.GameState.Wallet.Money);
        Assert.Equal(flags, session.WorldSnapshot.Flags.Order());
        Assert.Null(session.WildBattle);
        Assert.Single(session.Signals, signal => signal.Kind == "WildBattleReturned");
        session.Tick(null);
        Assert.Null(session.SaveBlockedReason);
        Assert.False(session.EvolutionOwnsInput105);
    }

    [Fact]
    public void CancelingTheWorldOwnedScenePreservesRealBattleExperienceAndReturnsWithoutAnotherAttempt()
    {
        var session = Wild();
        FinishWild(session);
        var leveled = session.Party.Active!;
        var random = session.GameState.RandomState;
        var scenes = CompleteEvolution(session, cancel: true);
        Assert.Single(scenes);
        Assert.Equal(0, scenes[0].ExplicitDraws);
        Assert.Same(leveled, session.Party.Active);
        Assert.True(leveled.Pokemon.Level >= 7);
        Assert.Equal(random, session.GameState.RandomState);
        session.Tick(null);
        Assert.Null(session.SaveBlockedReason);
        Assert.Null(session.Evolution105);
        Assert.Single(session.Signals, signal => signal.Kind == "WildBattleReturned");
    }

    private static TraversalSession Trainer()
    {
        var corpus = Path.Combine(AppContext.BaseDirectory, "Corpus");
        var start = TrainerDevelopmentStart.Read(File.ReadAllText(Path.Combine(corpus, "win.json")));
        var map = ImportedWorldAdapter.Adapt(JsonSerializer.Deserialize<ImportedMap>(
            File.ReadAllText(Path.Combine(corpus, "route102.json")))!);
        var content = new EventContentCatalog(JsonSerializer.Deserialize<SourceEventBundle>(
            File.ReadAllText(Path.Combine(corpus, "trainer-events.json")), EventContentCatalog.JsonOptions)!,
            trainerBattlesEnabled: true);
        var state = start.CreateState();
        state.Party.SetSlot(0, Wurmple(0x00040000));
        state.Party.Add(Wurmple(0x00050000, shared: true));
        return new(new([map]), start.Map, start.X, start.Y, start.Facing,
            eventContent: content, gameState: state, trainers: start.Configuration(), options: new(TextSpeed.Instant));
    }

    private static void ConfirmTrainer(TraversalSession session)
    {
        var dialogue = Assert.IsType<DialogueSnapshot>(session.Events!.Snapshot.Dialogue);
        Assert.True(session.Events.Confirm(dialogue.ExecutionId, dialogue.Revision).Accepted);
    }

    [Fact]
    public void TrainerWinCommitsOnePayoutThenEvolvesBothSlotsBeforeResumingItsSourceContinuation()
    {
        var session = Trainer();
        Assert.True(session.Interact().Accepted);
        ConfirmTrainer(session);
        var trainer = session.Events!.TrainerBattles!;
        var menu = new TrainerBattleMenu098(session.Events);
        for (int command = 0; command < 96 && trainer.Phase == TrainerCampaignPhase098.Active; command++)
        {
            var view = Assert.IsType<CampaignBattleSnapshot>(menu.Snapshot);
            Assert.True(menu.Handle(view.ExecutionId, view.Revision, CampaignBattleCommand.Confirm));
        }
        Assert.Equal(TrainerCampaignPhase098.DefeatText, trainer.Phase);
        Assert.All(session.Party.Slots.OfType<PartyPokemon>(), member => Assert.True(member.Pokemon.Level >= 7));
        Assert.Equal(0u, session.GameState.Wallet.Money);
        ConfirmTrainer(session);
        Assert.Equal(TrainerCampaignPhase098.Evolving105, trainer.Phase);
        Assert.Equal(64u, session.GameState.Wallet.Money);
        Assert.Contains("FLAG_NATIVE_BIT_1895", session.WorldSnapshot.Flags);
        session.Tick(null);
        Assert.True(session.EvolutionOwnsInput105);
        var random = session.GameState.Random;
        for (int draw = 0; draw < 320; draw++) random.Next16();
        Assert.Equal(2, CompleteEvolution(session).Count);
        for (int tick = 0; tick < 32 && session.Events.IsActive; tick++)
        {
            if (session.Events.Snapshot.Dialogue is not null) ConfirmTrainer(session);
            session.Tick(null);
        }
        Assert.False(session.Events.IsActive);
        Assert.Equal(TrainerCampaignPhase098.Completed, trainer.Phase);
        Assert.Equal(64u, session.GameState.Wallet.Money);
        Assert.Equal(random.Capture(), session.GameState.RandomState);
        Assert.All(session.Party.Slots.OfType<PartyPokemon>(), member => Assert.Contains(member.Moves, move => move.MoveId == 106));
        session.Tick(null);
        var before = JsonSerializer.Serialize(session.Party.Snapshot());
        Assert.True(session.Interact().Accepted);
        while (session.Events.Snapshot.Dialogue is not null) ConfirmTrainer(session);
        Assert.False(session.Events.IsActive);
        Assert.False(session.EvolutionOwnsInput105);
        Assert.Equal(64u, session.GameState.Wallet.Money);
        Assert.Equal(random.Capture(), session.GameState.RandomState);
        Assert.Equal(before, JsonSerializer.Serialize(session.Party.Snapshot()));
    }

    [Fact]
    public void MultipleRealLevelsInOneEncounterProduceOnlyOneEvolutionForThatSlot()
    {
        var member = Wurmple(0x00050000, 3);
        var state = new ApplicationGameState(new([member]), new Sfc32Random(7).Capture());
        state.Party.SelectActive(0);
        var target = new PersistentPokemon(SpeciesId.Mudkip, 20,
            ExperienceTables.For(SpeciesCatalog.Get(SpeciesId.Mudkip).GrowthRate, 20), NatureId.Hardy,
            IndividualValues.Max, new(), 67);
        var opponent = PartyPokemon.Create(800, target, [new((int)MoveId.Growl, 40, 40)], currentHp: 1);
        var encounter = new EncounterBattleSession067("multi-level-fixture", state, opponent, new(0, 0));
        var result = encounter.Submit(new(encounter.Id, encounter.Revision, EncounterActionKind.Move, MoveId.Tackle));
        Assert.True(result.Accepted, result.Reason);
        Assert.Equal(EncounterOutcome.Won, encounter.Outcome);
        Assert.True(state.Party.Active!.Pokemon.Level >= member.Pokemon.Level + 2);
        Assert.True(state.Party.Active.Pokemon.Level >= 7);
        var batch = new BattleEvolutionBatch105(state, encounter.EvolutionEntry105);
        Assert.Equal((SpeciesId)266, batch.Current!.After.Pokemon.Species);
        batch.Commit();
        while (batch.BeginNextMove() is not null) batch.ResolveMove();
        batch.Finish();
        Assert.True(batch.Complete);
        Assert.Single(batch.Results);
        Assert.Equal((SpeciesId)266, state.Party.Active.Pokemon.Species);
    }
}
