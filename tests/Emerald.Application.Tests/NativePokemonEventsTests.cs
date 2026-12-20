using Emerald.Battle;
using Emerald.Content;
using Emerald.Core;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class NativePokemonEventsTests
{
    private const ushort Species = (ushort)SpeciesId.Treecko;
    private const string Receipt = "trail-gift";
    private static string Fixture => Path.Combine(AppContext.BaseDirectory, "ForgeCampaign");

    [Fact]
    public void GiftUsesTheActivePartyAndItsReceiptSurvivesReloadAndRemoval()
    {
        NativeAction[] actions =
        [
            new IfAction(new AllCondition([
                new PartyCountCondition(NativeComparison.Equal, 0),
                new NotCondition(new HasSpeciesCondition(Species)),
                new NotCondition(new HasReceivedPokemonCondition(Receipt))
            ]), [new SetFlagAction("empty-party")]),
            new GivePokemonAction(Species, 5, Receipt, [new SetFlagAction("already-received")]),
            new IfAction(new AllCondition([
                new PartyCountCondition(NativeComparison.Equal, 1),
                new HasSpeciesCondition(Species),
                new HasReceivedPokemonCondition(Receipt)
            ]), [new SetFlagAction("received")])
        ];
        var game = Prepare(actions);
        Interact(game);
        var given = Assert.IsType<PartyPokemon>(game.Party.Active);
        Assert.Equal(SpeciesId.Treecko, given.Pokemon.Species);
        Assert.Equal(5, given.Pokemon.Level);
        Assert.Equal(given.MaxHp, given.CurrentHp);
        Assert.Equal(SourceProgressionRules.InitialMoves(SpeciesId.Treecko, 5),
            given.Moves.Select(move => (MoveId)move.MoveId));
        Assert.Contains(Flag("empty-party"), game.WorldSnapshot.Flags);
        Assert.Contains(Flag("received"), game.WorldSnapshot.Flags);

        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var store = new GameSaveStore(directory.FullName);
            var saved = store.Save("gift.json", game);
            Assert.True(saved.Success, saved.Reason);
            var loaded = store.Load("gift.json", Prepare(actions));
            Assert.True(loaded.Success, loaded.Reason);
            game = loaded.Candidate!;
            Assert.Equal(given.Personality, game.Party.Active?.Personality);

            game.Party.RemoveAndCompact(game.Party.ActiveSlot);
            var random = game.GameState.RandomState;
            Interact(game);
            Assert.Equal(0, game.Party.Count);
            Assert.Equal(random, game.GameState.RandomState);
            Assert.Contains(Flag("already-received"), game.WorldSnapshot.Flags);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void FullPartyFollowsFailurePathAndCanRetryOnceSpaceBecomesAvailable()
    {
        var game = Prepare([
            new IfAction(new PartyCountCondition(NativeComparison.LessThan, PartyState.MaxPartySize),
                [new SetFlagAction("space")]),
            new GivePokemonAction(Species, 10, Receipt, [new SetFlagAction("full")]),
            new SetFlagAction("given")
        ]);
        var random = new Sfc32Random(7);
        for (int index = 0; index < PartyState.MaxPartySize; index++)
            game.Party.Add(SourceProgressionRules.CreateOrdinaryWild(SpeciesId.Zigzagoon, 3, ref random));
        game.Party.SelectActive(0);
        uint active = game.Party.Active!.Personality;
        var before = game.GameState.RandomState;
        Interact(game);
        Assert.Equal(PartyState.MaxPartySize, game.Party.Count);
        Assert.Equal(before, game.GameState.RandomState);
        Assert.Contains(Flag("full"), game.WorldSnapshot.Flags);
        Assert.DoesNotContain(Flag("space"), game.WorldSnapshot.Flags);
        Assert.DoesNotContain(Flag("given"), game.WorldSnapshot.Flags);

        game.Party.RemoveAndCompact(PartyState.MaxPartySize - 1);
        Interact(game);
        Assert.Equal(PartyState.MaxPartySize, game.Party.Count);
        Assert.Equal(active, game.Party.Active?.Personality);
        Assert.Contains(game.Party.Slots, member => member?.Pokemon.Species == SpeciesId.Treecko);
        Assert.Contains(Flag("space"), game.WorldSnapshot.Flags);
        Assert.Contains(Flag("given"), game.WorldSnapshot.Flags);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void NamingTargetsTheReceivedPokemonAfterReorderAndRestoresFieldInput(bool submit)
    {
        var game = Prepare([
            new GivePokemonAction(Species, 5, Receipt),
            new NicknamePokemonAction(Receipt, [new SetFlagAction("missing")]),
            new SetFlagAction("naming-finished")
        ]);
        var random = new Sfc32Random(7);
        game.Party.Add(SourceProgressionRules.CreateOrdinaryWild(SpeciesId.Zigzagoon, 3, ref random));
        game.Party.SelectActive(0);

        Assert.True(EventProductCommands.Activate(game).Accepted);
        var naming = Assert.IsType<NicknameRequest>(game.Events!.Nickname);
        Assert.Equal(1, naming.Slot);
        var given = game.Party.Slots[1]!;
        Assert.NotNull(game.SaveBlockedReason);

        game.Party.SwapSlots(0, 1);
        Assert.Equal(0, game.Events.Nickname!.Slot);
        Assert.False(game.Events.SubmitNickname("stale-owner", "BAD"));
        if (submit)
        {
            foreach (char character in "BUD")
                Assert.True(naming.Editor.Type(character));
            naming.Editor.Submit();
        }
        else
            naming.Editor.Abandon();

        Assert.True(game.Events.SubmitNickname(naming.ExecutionId, naming.Editor.Result));
        Assert.False(game.Events.SubmitNickname(naming.ExecutionId, "AGAIN"));
        game.Tick(null);
        Assert.Null(game.Events.Nickname);
        Assert.False(game.Events.Snapshot.InputLocked);
        Assert.Equal(given.Personality, game.Party.Slots[0]!.Personality);
        Assert.Equal(submit ? "BUD" : null, game.Party.Slots[0]!.Nickname);
        Assert.Null(game.Party.Slots[1]!.Nickname);
        Assert.Contains(Flag("naming-finished"), game.WorldSnapshot.Flags);
        Assert.DoesNotContain(Flag("missing"), game.WorldSnapshot.Flags);

        var restored = game.CreateGameSaveCandidate(game.CaptureGameSave());
        Assert.Equal(submit ? "BUD" : null, restored.Party.Slots[0]!.Nickname);
        game.Tick(null);
        Assert.False(game.Events.RequiresNeutralInput);
        for (int tick = 0; tick < 25 && game.Snapshot.X == 4; tick++)
            game.Tick(Facing.Left);
        Assert.Equal(3, game.Snapshot.X);
    }

    [Fact]
    public void MissingNicknameTargetRunsFailureBranchAndAbortingAnOpenEditorReleasesIt()
    {
        var missing = Prepare([
            new NicknamePokemonAction(Receipt, [new SetFlagAction("missing")]),
            new SetFlagAction("named")
        ]);
        Interact(missing);
        Assert.Null(missing.Events!.Nickname);
        Assert.Contains(Flag("missing"), missing.WorldSnapshot.Flags);
        Assert.DoesNotContain(Flag("named"), missing.WorldSnapshot.Flags);

        var aborted = Prepare([
            new GivePokemonAction(Species, 5, Receipt),
            new NicknamePokemonAction(Receipt),
            new SetFlagAction("named")
        ]);
        Assert.True(EventProductCommands.Activate(aborted).Accepted);
        var editor = Assert.IsType<NicknameRequest>(aborted.Events!.Nickname);
        Assert.True(aborted.Events.DiagnosticAbort(editor.ExecutionId).Accepted);
        aborted.Tick(null);
        Assert.Null(aborted.Events.Nickname);
        Assert.False(aborted.Events.Snapshot.InputLocked);
        Assert.False(aborted.Events.SubmitNickname(editor.ExecutionId, "LATE"));
        Assert.Single(aborted.Party.Slots.OfType<PartyPokemon>());
        Assert.DoesNotContain(Flag("named"), aborted.WorldSnapshot.Flags);
    }

    [Theory]
    [InlineData(SpeciesId.Treecko)]
    [InlineData(SpeciesId.Torchic)]
    [InlineData(SpeciesId.Mudkip)]
    public void CampaignAcquisitionPreservesOpeningGenerationAndLeavesEncounterToCaller(SpeciesId species)
    {
        var world = new WorldState("MAP_ROUTE101", 6, 13, Facing.Left, LegalNewGameTests.Content().Maps);
        world.SetPlayerIdentity("TEST", 1);
        world.MarkFreshNewGame();
        var state = ApplicationGameState.Empty(42);
        state.InitializeExplicitDiagnosticIdentity(0xAABBCCDD);
        state.CampaignServices = new(state.Party) { Acquisition = CampaignAcquisitionState.Fresh() };
        var party = new AuthoredPartyEvents(state, world, new(state.Party));

        var expectedRandom = state.Random;
        var expected = CampaignBattleRules.Create(species, 5, ref expectedRandom);
        Assert.True(party.TryGivePokemon((ushort)species, 5, Receipt));
        var member = Assert.IsType<PartyPokemon>(state.Party.Active);
        const string migrated = "forge:pokemon:old-project:partner";
        Assert.Null(party.ReceivedPokemon(migrated));
        party.BufferSpecies(new(migrated, true));
        Assert.Equal(member.Personality, party.ReceivedPokemon(migrated));
        Assert.Single(state.Party.Slots.OfType<PartyPokemon>());
        Assert.Equal(expected.Personality, member.Personality);
        Assert.Equal(expected.Pokemon, member.Pokemon);
        Assert.Equal(expected.Moves.ToArray(), member.Moves.ToArray());
        Assert.Equal(expected.CurrentHp, member.CurrentHp);
        Assert.Equal(0xAABBCCDD, member.OriginalTrainerId);
        Assert.Equal(new PokemonOrigin("TEST", 1, 5, 16, 3, 1, SpeciesCatalog.Get(species).Friendship,
            0, 0, false, false), member.Origin005);
        Assert.Equal((byte)0, member.Pokerus);
        Assert.Equal(member.Personality, party.ReceivedPokemon(Receipt));
        Assert.Contains(species, state.CampaignServices.Acquisition.Pokedex!.Caught);
        Assert.False(world.Vars.ContainsKey("VAR_STARTER_MON"));
        Assert.False(party.TryGivePokemon((ushort)species, 5, Receipt));
        Assert.Equal(1, state.Party.Count);
        Assert.Equal(expectedRandom.Capture(), state.RandomState);
    }

    [Fact]
    public void CampaignGiftUsesThePlayerTrainerIdentityAndRegistersAcquisition()
    {
        var game = Prepare([]);
        var world = new WorldState(game.Snapshot.Map, 4, 5, Facing.Up, game.Catalogue);
        world.SetPlayerIdentity("TEST", 1);
        world.MarkFreshNewGame();
        var state = game.GameState;
        state.InitializeExplicitDiagnosticIdentity(0xAABBCCDD);
        state.CampaignServices = new(state.Party) { Acquisition = CampaignAcquisitionState.Fresh() };
        var party = new AuthoredPartyEvents(state, world, new(state.Party));

        Assert.True(party.TryGivePokemon(Species, 5, Receipt));
        var member = Assert.IsType<PartyPokemon>(state.Party.Active);
        Assert.Equal(0xAABBCCDD, member.OriginalTrainerId);
        Assert.Equal(member.Personality, party.ReceivedPokemon(Receipt));
        var origin = Assert.IsType<PokemonOrigin>(member.Origin005);
        Assert.Equal("TEST", origin.TrainerName);
        Assert.Equal(1, origin.TrainerGender);
        Assert.Equal((byte)ItemId.PokeBall, origin.BallId);
        Assert.Contains(SpeciesId.Treecko, state.CampaignServices.Acquisition.Pokedex!.Caught);
    }

    [Fact]
    public void InvalidSpeciesPartySizeLevelAndReceiptAreRejectedInAuthoring()
    {
        var project = Project([
            new IfAction(new HasSpeciesCondition(0), []),
            new IfAction(new PartyCountCondition(NativeComparison.Equal, PartyState.MaxPartySize + 1), []),
            new IfAction(new HasReceivedPokemonCondition("bad receipt"), []),
            new GivePokemonAction(0, 0, "bad receipt")
        ]);
        var diagnostics = Validate(project);
        Assert.Equal(3, diagnostics.Count(diagnostic => diagnostic.Code == "condition"));
        Assert.Contains(diagnostics, diagnostic => diagnostic.Code == "give-pokemon");
        Assert.Contains(diagnostics, diagnostic => diagnostic.Code == "pokemon-receipt");
    }

    [Fact]
    public void NativeFanfareWaitsOnTheFieldClockAndRejectsUnknownTracks()
    {
        Assert.NotEmpty(Validate(Project([new FanfareAction("MUS_UNKNOWN")])));
        var game = Prepare([new FanfareAction("MUS_OBTAIN_ITEM"), new WaitFanfareAction(), new SetFlagAction("finished")]);
        Assert.True(EventProductCommands.Activate(game).Accepted);
        Assert.True(game.Events!.Fanfare!.Snapshot!.TaskActive);
        Assert.DoesNotContain(Flag("finished"), game.WorldSnapshot.Flags);
        for (int tick = 0; tick < 200 && game.Events.IsActive; tick++) game.Tick(null);
        Assert.False(game.Events.IsActive);
        Assert.Contains(Flag("finished"), game.WorldSnapshot.Flags);
    }

    [Fact]
    public void AnimatedHealRequiresAnAuthoredNurse()
    {
        var project = Project([new HealPartyAction { Nurse = "missing-nurse" }]);
        Assert.Contains(Validate(project), diagnostic => diagnostic.Code == "healing-nurse");
    }

    [Fact]
    public void NativeClinicHealsOnlyAfterTheHealingFanfare()
    {
        var game = Prepare([new FanfareAction("MUS_HEAL"), new WaitFanfareAction(), new HealPartyAction()]);
        var random = new Sfc32Random(7);
        var member = SourceProgressionRules.CreateOrdinaryWild(SpeciesId.Treecko, 5, ref random);
        game.Party.Add(member with { CurrentHp = 1 });
        game.Party.SelectActive(0);

        Assert.True(EventProductCommands.Activate(game).Accepted);
        var events = game.Events!;
        Assert.Equal("MUS_HEAL", events.Fanfare?.Snapshot?.Identity);
        Assert.Equal(1, game.Party.Active!.CurrentHp);
        Assert.NotNull(game.SaveBlockedReason);
        for (int tick = 0; tick < 240 && events.IsActive; tick++)
            game.Tick(null);

        Assert.False(events.IsActive);
        Assert.Equal(member.MaxHp, game.Party.Active!.CurrentHp);
        Assert.Null(game.SaveBlockedReason);
    }

    [Fact]
    public void NativeDexUnlockPreservesHistoryWithoutMapOrStoryPrerequisites()
    {
        var game = Prepare([new UnlockPokedexAction(), new UnlockPokedexAction()]);
        var state = game.GameState;
        state.CampaignServices = new(state.Party) { Acquisition = CampaignAcquisitionState.Fresh() };
        var dex = state.CampaignServices.Acquisition.Pokedex!;
        dex.RegisterCaught(SpeciesId.Treecko);
        dex.RegisterSeen(SpeciesId.Zigzagoon);
        var before = state.RandomState;
        Interact(game);
        Assert.True(dex.Obtained);
        Assert.Contains("FLAG_SYS_POKEDEX_GET", game.WorldSnapshot.Flags);
        Assert.Contains(SpeciesId.Treecko, dex.Caught);
        Assert.Contains(SpeciesId.Zigzagoon, dex.Seen);
        Assert.Equal(before, state.RandomState);
    }

    private static NativeProject Project(NativeAction[] actions)
    {
        var project = NativeContentFiles.Parse<NativeProject>(File.ReadAllBytes(Path.Combine(Fixture, "native-campaign.json")));
        var map = project.Maps[0];
        int notice = Array.FindIndex(map.Events, entry => entry.Id == "notice");
        map.Events[notice] = map.Events[notice] with { Actions = actions };
        return NativeContentFiles.Parse<NativeProject>(NativeContentFiles.Encode(project));
    }

    private static IReadOnlyList<ContentDiagnostic> Validate(NativeProject project) =>
        NativeContentValidation.Validate(project, image => NativeContentFiles.ReadImage(Fixture, image));

    private static TraversalSession Prepare(NativeAction[] actions)
    {
        var project = Project(actions);
        Assert.Empty(Validate(project));
        var content = NativeWorldAdapter.Adapt(project, new string('f', 64), scopeProgressToPackage: true);
        return new(content.Maps, project.Maps[0].Id, 4, 5, Facing.Up,
            eventContent: content.Events, gameState: ApplicationGameState.Empty(1));
    }

    private static void Interact(TraversalSession game)
    {
        var result = EventProductCommands.Activate(game);
        Assert.True(result.Accepted, result.Reason);
        game.Tick(null);
        Assert.False(game.Events!.Snapshot.InputLocked);
    }

    private static string Flag(string id) => NativeWorldAdapter.FlagKey("forge-native-campaign-lab:" + id);
}
