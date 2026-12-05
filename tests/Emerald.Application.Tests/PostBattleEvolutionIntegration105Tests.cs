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

    private static PartyPokemon UnknownIntermediate107()
    {
        var species = (SpeciesId)266;
        var data = SpeciesCatalog.Get(species);
        var pokemon = new PersistentPokemon(species, 9, ExperienceTables.For(data.GrowthRate, 10) - 1,
            NatureId.Hardy, IndividualValues.Max, new(6, 252, 0, 252, 0, 0), 61);
        return PartyPokemon.Create(0x00090000, pokemon, [new(33, 35, 35)]) with { Pokerus = 0 };
    }

    private static TraversalSession Wild(bool second = false, PartyPokemon? active = null)
    {
        var source = LegalNewGameTests.Content();
        var bootstrap = new TraversalSession(source.Maps, "MAP_ROUTE101", 14, 12, Facing.Right,
            eventContent: source.Events, warpResources: _ => new(true, "source map fixture"),
            gameState: ApplicationGameState.Empty(1), doors: source.Doors, options: new(TextSpeed.Instant),
            clockState: new WorldClock(() => 10_000));
        var scene = new WorldScenePersistentState(true, null,
            "HEAL_LOCATION_LITTLEROOT_TOWN_BRENDANS_HOUSE_2F", [], [], null, null, []);
        var campaign = new CampaignStateV1(NewGameSessionFactory.RngContract, scene, new(true, 720), [],
            new uint?[PartyState.MaxPartySize]);
        var session = bootstrap.CreateGameSaveCandidate(bootstrap.CaptureGameSave(), new(1234), campaign);
        session.Party.Add(active ?? Wurmple(0x00050000));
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

    private static void FinishWild(TraversalSession session, bool expectScene = true)
    {
        for (int command = 0; command < 96 && session.WildMenu is not null; command++)
        {
            var menu = session.WildMenu.Snapshot;
            Assert.True(session.SubmitWildCommand(menu.ExecutionId, menu.Revision, CampaignBattleCommand.Confirm));
        }
        Assert.Null(session.WildMenu);
        if (expectScene)
        {
            Assert.NotNull(session.WildBattle);
            Assert.Equal(EncounterOutcome.Won, session.WildBattle.Outcome);
            Assert.True(session.EvolutionOwnsInput105);
            Assert.True(session.BattleEvolutionOwnsInput105);
            var result = Assert.IsType<CampaignBattleSnapshot>(session.WildEvolutionResult105);
            Assert.Equal(session.WildBattle.Id, result.ExecutionId);
            Assert.Equal("Won", result.Outcome);
        }
        else
        {
            Assert.Null(session.WildBattle);
            Assert.False(session.EvolutionOwnsInput105);
            Assert.Null(session.WildEvolutionResult105);
            Assert.Equal(EncounterOutcome.Won.ToString(),
                Assert.Single(session.Signals, signal => signal.Kind == "WildBattleReturned").Detail);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AmbiguousMemberKeepsItsStateAndCannotBlockTheNextMemberOrSaving(bool second)
    {
        var session = Wild(second, UnknownIntermediate107());
        FinishWild(session, expectScene: second);
        var deferred = Assert.Single(session.EvolutionDeferred107);
        Assert.Equal(0, deferred.Slot);
        Assert.Equal(0x00090000u, deferred.Personality);
        var member = session.Party.Slots[0]!;
        Assert.True(member.Pokemon.Level >= 10);
        Assert.Equal((SpeciesId)266, member.Pokemon.Species);
        Assert.Null(member.AbilitySlot105);
        Assert.Null(member.AbilitySlotMask107);
        var random = session.GameState.Random;
        if (second)
        {
            for (int draw = 0; draw < 160; draw++) random.Next16();
            Assert.Equal(1, Assert.Single(CompleteEvolution(session)).Proposal.Slot);
            Assert.Equal((SpeciesId)268, session.Party.Slots[1]!.Pokemon.Species);
        }
        Assert.Equal(random.Capture(), session.GameState.RandomState);
        Assert.Same(member, session.Party.Slots[0]);
        Assert.Equal(deferred, Assert.Single(session.EvolutionDeferred107));
        Assert.Null(session.Evolution105);
        Assert.Single(session.Signals, signal => signal.Kind == "WildBattleReturned");
        session.Tick(null);
        Assert.Null(session.SaveBlockedReason);
        var restored = session.CreateGameSaveCandidate(GameSaveIdentityCodec001.Decode(GameSaveIdentityCodec001.Encode(session)),
            advanceBerryTime002: false);
        Assert.Equal(JsonSerializer.Serialize(member), JsonSerializer.Serialize(restored.Party.Slots[0]));
        Assert.Equal(random.Capture(), restored.GameState.RandomState);
        Assert.True(session.TryCommand(session.Snapshot.Facing == Facing.Down ? Facing.Up : Facing.Down));
    }

    private static IReadOnlyList<EvolutionScene105> CompleteEvolution(TraversalSession session, bool cancel = false,
        int? replacement = null)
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
            else if (current.Phase == EvolutionPhase105.YesNo)
                Assert.True(current.Handle(replacement.HasValue ? CampaignMenuCommand001.Confirm : CampaignMenuCommand001.Cancel));
            else if (current.Phase == EvolutionPhase105.Summary)
                Assert.True(current.Handle(current.SelectedMove == replacement
                    ? CampaignMenuCommand001.Confirm : CampaignMenuCommand001.Down));
        }
        Assert.False(session.EvolutionOwnsInput105, session.EvolutionFailure105);
        Assert.Null(session.Evolution105);
        return scenes;
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, false)]
    [InlineData(true, true, false)]
    [InlineData(false, false, true)]
    public void MudkipUsesSharedBattleResourcesAndSettlesMudShotLearning(bool full, bool replace, bool cancel)
    {
        var moves = full
            ? new MoveState[] { new(33, 18, 35), new(45, 31, 40), new(55, 19, 25), new(249, 12, 15) }
            : [new MoveState(33, 18, 35)];
        var session = Wild(active: NearEvolution(SpeciesId.Mudkip, 15, 67, 0, moves));
        FinishWild(session);
        var leveled = session.Party.Active!;
        var random = session.GameState.Random;
        var scene = Assert.Single(CompleteEvolution(session, cancel, replace ? 1 : null));
        Assert.Equal(SpeciesId.Marshtomp, scene.Proposal.After.Pokemon.Species);
        var art = Assert.IsType<EvolutionSpeciesArt105>(scene.AfterArt);
        Assert.Equal(SourceCryBoundary001.Resource(SpeciesId.Marshtomp), art.CryResource);
        Assert.Equal("ANIM_V_STRETCH", art.FrontAnimId);
        Assert.Contains(art.FrontAnimFrames, frame => frame.Frame == 1);

        var member = session.Party.Active!;
        Assert.Equal(leveled.Personality, member.Personality);
        Assert.Equal(leveled.Pokemon.Experience, member.Pokemon.Experience);
        Assert.Equal(leveled.Pokemon.IVs, member.Pokemon.IVs);
        Assert.Equal(leveled.Pokemon.EVs, member.Pokemon.EVs);
        Assert.Equal(leveled.AbilitySlot105, member.AbilitySlot105);
        Assert.Equal(cancel ? SpeciesId.Mudkip : SpeciesId.Marshtomp, member.Pokemon.Species);
        Assert.Equal(leveled.Moves[0], member.Moves[0]);
        if (full) Assert.Equal(leveled.Moves[^1], member.Moves[^1]);
        if (!cancel && (!full || replace))
        {
            var learned = member.Moves[1];
            Assert.Equal((int)MoveId.MudShot, learned.MoveId);
            Assert.Equal(MoveCatalog.Get(MoveId.MudShot).Pp, learned.CurrentPp);
        }
        else Assert.Equal(leveled.Moves, member.Moves);
        Assert.Equal(cancel ? 0 : 160, scene.ExplicitDraws);
        for (int i = 0; i < scene.ExplicitDraws; i++) random.Next16();
        Assert.Equal(random.Capture(), session.GameState.RandomState);

        session.Tick(null);
        var loaded = session.CreateGameSaveCandidate(GameSaveIdentityCodec001.Decode(GameSaveIdentityCodec001.Encode(session)),
            advanceBerryTime002: false);
        Assert.Equal(JsonSerializer.Serialize(member), JsonSerializer.Serialize(loaded.Party.Active));
        Assert.Equal(random.Capture(), loaded.GameState.RandomState);
    }

    [Theory]
    [InlineData(51, 0, 51)]
    [InlineData(93, 1, 2)]
    [InlineData(44, 2, 44)]
    public void WingullEvolvesWithTheAbilityFromItsOwnSlot(byte ability, byte slot, byte nextAbility)
    {
        var session = Wild(active: NearEvolution(SpeciesId.Wingull, 24, ability, slot, [new(55, 25, 25)]));
        FinishWild(session);
        var scene = Assert.Single(CompleteEvolution(session));
        var member = session.Party.Active!;
        Assert.Empty(scene.Proposal.EligibleMoves);
        Assert.Equal((SpeciesId)279, member.Pokemon.Species);
        Assert.Equal(nextAbility, member.Pokemon.AbilityId);
        Assert.Equal(slot, member.AbilitySlot105);
        var art = Assert.IsType<EvolutionSpeciesArt105>(scene.AfterArt);
        Assert.Equal(SourceCryBoundary001.Resource((SpeciesId)279), art.CryResource);
        Assert.Contains(art.FrontAnimFrames, frame => frame.Frame == 1);

        // The evolved member can lead the next ordinary encounter, including
        // the slot that changes from Hydration to Drizzle.
        session.Tick(null);
        for (int tick = 0; tick < 4000 && session.WildMenu is null; tick++)
            session.Tick(session.Snapshot.X == 14 ? Facing.Right : Facing.Left);
        Assert.Null(session.WildFailure);
        var battle = Assert.IsType<EncounterBattleSession067>(session.WildBattle);
        Assert.Equal(nextAbility == 2 ? (byte)5 : (byte)0, battle.Battle.RainTurns);
    }

    private static PartyPokemon NearEvolution(SpeciesId species, byte level, ushort ability, byte slot,
        IReadOnlyList<MoveState> moves)
    {
        var pokemon = new PersistentPokemon(species, level,
            ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate, (byte)(level + 1)) - 1,
            NatureId.Hardy, IndividualValues.Max, new(6, 252, 0, 252, 0, 0), ability);
        return PartyPokemon.Create(0x12345678, pokemon, moves) with { AbilitySlot105 = slot, Pokerus = 0 };
    }

    [Theory]
    [InlineData(266, 267, 3, 68)]
    [InlineData(266, 267, 4, 79)]
    [InlineData(268, 269, 3, 19)]
    [InlineData(268, 269, 4, 14)]
    public void AdultEvolutionLearnsUsableGustAndRestoresWithoutInventingItsSlot(
        ushort cocoon, ushort evolved, byte mask, ushort ability)
    {
        var member = NearEvolution((SpeciesId)cocoon, 9, 61, 0, [new(33, 18, 35), new(106, 30, 30)]) with
        {
            AbilitySlot105 = null,
            AbilitySlotMask107 = mask
        };
        var session = Wild(active: member);
        FinishWild(session);
        var scene = Assert.Single(CompleteEvolution(session));
        Assert.Equal((SpeciesId)evolved, scene.Proposal.After.Pokemon.Species);
        Assert.Equal(ability, session.Party.Active!.Pokemon.AbilityId);
        Assert.Equal(mask, session.Party.Active.AbilitySlotMask107);
        Assert.Null(session.Party.Active.AbilitySlot105);
        Assert.Equal(new MoveState((int)MoveId.Gust, 35, 35), session.Party.Active.Moves[2]);
        Assert.True(SourceSendOut002.Supports((SpeciesId)evolved));
        Assert.NotNull(SourceBattleSpecies002.Find((SpeciesId)evolved)!.FemaleBackResource);
        Assert.Contains("EvolutionAdults107", SourceEvolutionResources105.CryResource((SpeciesId)evolved, "Faint"));

        session.Tick(null);
        var saved = GameSaveIdentityCodec001.Encode(session);
        var loaded = session.CreateGameSaveCandidate(GameSaveIdentityCodec001.Decode(saved), advanceBerryTime002: false);
        Assert.Equal(saved, GameSaveIdentityCodec001.Encode(loaded));
        Assert.Equal(session.GameState.RandomState, loaded.GameState.RandomState);
        Assert.Equal(member.Personality, loaded.Party.Active!.Personality);
        for (int tick = 0; tick < 4000 && loaded.WildMenu is null; tick++)
            loaded.Tick(loaded.Snapshot.X == 14 ? Facing.Right : Facing.Left);
        Assert.Null(loaded.WildFailure);
        var menu = Assert.IsType<EncounterBattleMenu067>(loaded.WildMenu);
        var view = menu.Snapshot;
        Assert.Equal((SpeciesId)evolved, view.Player);
        foreach (var command in new[] { CampaignBattleCommand.Confirm, CampaignBattleCommand.Down, CampaignBattleCommand.Confirm })
        {
            view = menu.Snapshot;
            Assert.True(loaded.SubmitWildCommand(view.ExecutionId, view.Revision, command));
        }
        var use = Assert.Single(menu.Results);
        Assert.True(use.Accepted);
        var turn = Assert.IsType<TurnResult>(use.Turn);
        Assert.Equal(MoveId.Gust, turn.Player.Move);
        Assert.True(turn.Player.Damage!.Value.Damage > 0);
        Assert.Equal((byte)34, loaded.WildBattle!.Battle.PlayerPp[MoveId.Gust]);
    }

    [Theory]
    [InlineData(261, 262, 18, 0, 50, 22, MoveId.Snarl)]
    [InlineData(261, 262, 18, 1, 95, 95, MoveId.Snarl)]
    [InlineData(261, 262, 18, 2, 155, 153, MoveId.Snarl)]
    [InlineData(263, 264, 20, 0, 53, 53, MoveId.Slash)]
    [InlineData(263, 264, 20, 1, 82, 82, MoveId.Slash)]
    [InlineData(263, 264, 20, 2, 95, 95, MoveId.Slash)]
    public void FamilyEvolutionProposalRetainsAbilityIdentityAndOffersTheSourceMove(ushort before, ushort after,
        byte level, byte slot, ushort ability, ushort evolvedAbility, MoveId move)
    {
        var state = ApplicationGameState.Empty(91);
        var member = NearEvolution((SpeciesId)before, level, ability, slot, [new(33, 29, 35)])
            with { AbilitySlotMask107 = (byte)(1 << slot) };
        state.Party.Add(member);
        var batch = new BattleEvolutionBatch105(state, [new(0, member.Personality, (SpeciesId)before, (byte)(level - 1))]);
        var proposal = Assert.IsType<EvolutionProposal105>(batch.Current);
        Assert.Equal((SpeciesId)after, proposal.After.Pokemon.Species);
        Assert.Equal(evolvedAbility, proposal.After.Pokemon.AbilityId);
        Assert.Equal(slot, proposal.After.AbilitySlot105);
        Assert.Equal(member.AbilitySlotMask107, proposal.After.AbilitySlotMask107);
        Assert.Equal(member.Personality, proposal.After.Personality);
        Assert.Equal(member.Moves, proposal.After.Moves);
        Assert.Equal(move, Assert.Single(proposal.EligibleMoves));
    }

    [Theory]
    [InlineData(261, 262, 17, 50, 22, MoveId.Snarl)]
    [InlineData(263, 264, 19, 53, 53, MoveId.Slash)]
    public void MissingBattleAnimationDoesNotDeferAnEligibleEvolutionOrItsMove(
        ushort before, ushort after, byte level, ushort ability, ushort afterAbility, MoveId move)
    {
        var member = NearEvolution((SpeciesId)before, level, ability, 0, [new(33, 35, 35)])
            with { AbilitySlotMask107 = 1 };
        var session = Wild(active: member);
        FinishWild(session);
        var scene = Assert.Single(CompleteEvolution(session));

        Assert.Null(session.WildBattle);
        Assert.Empty(session.EvolutionDeferred107);
        Assert.Null(scene.AfterArt);
        Assert.False(SourceSendOut002.Supports((SpeciesId)after));
        var current = session.Party.Active!;
        Assert.Equal((SpeciesId)after, current.Pokemon.Species);
        Assert.Equal(afterAbility, current.Pokemon.AbilityId);
        Assert.Equal(level + 1, current.Pokemon.Level);
        Assert.Equal(member.Personality, current.Personality);
        Assert.Equal(member.AbilitySlotMask107, current.AbilitySlotMask107);
        Assert.Contains(current.Moves, m => m.MoveId == (int)move);

        session.Tick(null);
        var saved = GameSaveIdentityCodec001.Encode(session);
        using var data = JsonDocument.Parse(saved);
        Assert.Equal(16, data.RootElement.GetProperty("schemaVersion").GetInt32());
        var loaded = session.CreateGameSaveCandidate(GameSaveIdentityCodec001.Decode(saved), advanceBerryTime002: false);
        Assert.Equal(saved, GameSaveIdentityCodec001.Encode(loaded));
        Assert.Equal(session.GameState.RandomState, loaded.GameState.RandomState);
        Assert.Equal(member.Personality, loaded.Party.Active!.Personality);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TreeckoAtLevelSixteenCanEvolveOrCancelAndUsePursuitAfterReload(bool cancel)
    {
        var member = NearEvolution(SpeciesId.Treecko, 15, 65, 0, [new(33, 22, 35)])
            with { Nickname = "LEAF", OriginalTrainerId = 0x1234, AbilitySlotMask107 = 1 };
        var session = Wild(active: member);
        var followerArt = FollowerArtCatalogTests.EvolutionCatalog();
        session.ConfigureFollowerMenu(pokemon => followerArt.Find(pokemon) is not null);
        session.SetFollower(member.Personality);
        Assert.Equal("before", followerArt.Find(member)!.Actor.GraphicsId);
        FinishWild(session);
        var leveled = Assert.IsType<PartyPokemon>(session.Party.Active);
        Assert.Equal((byte)16, leveled.Pokemon.Level);
        Assert.Contains(leveled.Moves, move => move.MoveId == (int)MoveId.Pursuit);
        var rng = session.GameState.Random;

        var scene = Assert.Single(CompleteEvolution(session, cancel));
        Assert.Null(scene.AfterArt);
        Assert.Empty(session.EvolutionDeferred107);
        Assert.Equal(SpeciesId.Grovyle, scene.Proposal.After.Pokemon.Species);
        var current = Assert.IsType<PartyPokemon>(session.Party.Active);
        var expected = cancel ? SpeciesId.Treecko : SpeciesId.Grovyle;
        Assert.Equal(leveled.Pokemon with { Species = expected }, current.Pokemon);
        Assert.Equal(leveled.Personality, current.Personality);
        Assert.Equal(leveled.Personality, session.FollowerPersonality);
        Assert.Equal(cancel ? "before" : "after", followerArt.Find(current)!.Actor.GraphicsId);
        Assert.Equal(leveled.OriginalTrainerId, current.OriginalTrainerId);
        Assert.Equal(leveled.Nickname, current.Nickname);
        Assert.Equal(leveled.AbilitySlot105, current.AbilitySlot105);
        Assert.Equal(leveled.AbilitySlotMask107, current.AbilitySlotMask107);
        Assert.Equal(leveled.Moves, current.Moves);
        Assert.Equal(!cancel, current.MaxHp > leveled.MaxHp);
        Assert.Equal(!cancel, current.Pokemon.CalculateStats().Speed > leveled.Pokemon.CalculateStats().Speed);
        var dex = session.GameState.CampaignServices005!.Acquisition006!.Pokedex!;
        Assert.Equal(!cancel, dex.Caught.Contains(SpeciesId.Grovyle));
        Assert.Equal(cancel ? 0 : 160, scene.ExplicitDraws);
        for (int draw = 0; draw < scene.ExplicitDraws; draw++) rng.Next16();
        Assert.Equal(rng.Capture(), session.GameState.RandomState);

        session.Tick(null);
        byte[] bytes = GameSaveIdentityCodec001.Encode(session);
        var restored = session.CreateGameSaveCandidate(GameSaveIdentityCodec001.Decode(bytes), advanceBerryTime002: false);
        Assert.Equal(bytes, GameSaveIdentityCodec001.Encode(restored));
        Assert.Equal(current.Personality, restored.FollowerPersonality);
        Assert.Equal(cancel ? "before" : "after", followerArt.Find(restored.Party.Active!)!.Actor.GraphicsId);
        for (int tick = 0; tick < 4000 && restored.WildMenu is null; tick++)
            restored.Tick(restored.Snapshot.X == 14 ? Facing.Right : Facing.Left);
        var menu = Assert.IsType<EncounterBattleMenu067>(restored.WildMenu);
        var before = menu.Snapshot;
        Assert.Equal(expected, before.Player);
        var presentation = new BattleVisualPlayback003();
        presentation.Observe(before, trainer: false);
        presentation.CompleteForTest();

        int pursuit = before.Moves.ToList().FindIndex(move => move.Id == MoveId.Pursuit);
        Assert.True(pursuit >= 0);
        void Submit(CampaignBattleCommand command)
        {
            var view = menu.Snapshot;
            Assert.True(restored.SubmitWildCommand(view.ExecutionId, view.Revision, command));
        }
        Submit(CampaignBattleCommand.Confirm);
        if (pursuit >= 2) Submit(CampaignBattleCommand.Down);
        if (pursuit % 2 == 1) Submit(CampaignBattleCommand.Right);
        Assert.Equal(pursuit, menu.Snapshot.MoveSelection);
        Submit(CampaignBattleCommand.Confirm);
        var turn = Assert.IsType<TurnResult>(Assert.Single(menu.Results).Turn);
        Assert.Equal(MoveId.Pursuit, turn.Player.Move);
        Assert.True(turn.Player.Damage?.Damage > 0);
        Assert.Equal(before.Moves[pursuit].Pp - 1, restored.WildBattle!.Battle.PlayerPp[MoveId.Pursuit]);
        presentation.Commit(before, menu.Snapshot, turn);
        Assert.Contains(presentation.Pending, clip => clip.AnimatesPursuit);
        presentation.CompleteForTest();
    }

    [Fact]
    public void GustUsesTheSourcePaletteImpactAndReturnBoundaries()
    {
        Assert.Equal(124, SourceGustPresentation110.Duration);
        Assert.Equal(new SourceGustPresentation110.Frame(true, -32, 0, 0, false, 0), SourceGustPresentation110.At(3));
        Assert.Equal(new SourceGustPresentation110.Frame(true, 17, 6, 34, false, 0), SourceGustPresentation110.At(71));
        Assert.Equal(new SourceGustPresentation110.Frame(false, 0, 0, 35, true, -1), SourceGustPresentation110.At(73));
        Assert.True(SourceGustPresentation110.At(82).ImpactVisible);
        Assert.False(SourceGustPresentation110.At(83).ImpactVisible);
        Assert.Equal(0, SourceGustPresentation110.At(85).TargetX);
        Assert.Equal(new SourceGustPresentation110.Frame(false, 0, 0, 35, false, 0), SourceGustPresentation110.At(123));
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

    private static TraversalSession Trainer(bool ambiguous = false)
    {
        var corpus = Path.Combine(AppContext.BaseDirectory, "Corpus");
        var start = TrainerDevelopmentStart.Read(File.ReadAllText(Path.Combine(corpus, "win.json")));
        var map = ImportedWorldAdapter.Adapt(JsonSerializer.Deserialize<ImportedMap>(
            File.ReadAllText(Path.Combine(corpus, "route102.json")))!);
        var content = new EventContentCatalog(JsonSerializer.Deserialize<SourceEventBundle>(
            File.ReadAllText(Path.Combine(corpus, "trainer-events.json")), EventContentCatalog.JsonOptions)!,
            trainerBattlesEnabled: true);
        var state = start.CreateState();
        state.Party.SetSlot(0, ambiguous ? UnknownIntermediate107() : Wurmple(0x00040000));
        if (!ambiguous) state.Party.Add(Wurmple(0x00050000, shared: true));
        return new(new([map]), start.Map, start.X, start.Y, start.Facing,
            eventContent: content, gameState: state, trainers: start.Configuration(), options: new(TextSpeed.Instant));
    }

    private static void ConfirmTrainer(TraversalSession session)
    {
        var dialogue = Assert.IsType<DialogueSnapshot>(session.Events!.Snapshot.Dialogue);
        Assert.True(session.Events.Confirm(dialogue.ExecutionId, dialogue.Revision).Accepted);
    }

    private static TrainerCampaignSession098 ReachTrainerResult(TraversalSession session)
    {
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
        return trainer;
    }

    [Fact]
    public void AmbiguousTrainerResultResumesTheEventAndAwardsThePayoutOnlyOnce()
    {
        var session = Trainer(ambiguous: true);
        var trainer = ReachTrainerResult(session);
        var member = session.Party.Slots[0]!;
        Assert.True(member.Pokemon.Level >= 10);
        var random = session.GameState.RandomState;
        ConfirmTrainer(session);
        session.Tick(null);
        Assert.False(session.EvolutionOwnsInput105);
        Assert.Equal(member.Personality, Assert.Single(session.EvolutionDeferred107).Personality);
        for (int tick = 0; tick < 32 && session.Events!.IsActive; tick++)
        {
            if (session.Events.Snapshot.Dialogue is not null) ConfirmTrainer(session);
            session.Tick(null);
        }
        session.Tick(null);
        Assert.Equal(TrainerCampaignPhase098.Completed, trainer.Phase);
        Assert.Empty(trainer.Evolutions105!.Results);
        Assert.Single(session.EvolutionDeferred107);
        Assert.Same(member, session.Party.Slots[0]);
        Assert.Equal(64u, session.GameState.Wallet.Money);
        Assert.Equal(random, session.GameState.RandomState);
        Assert.Null(session.SaveBlockedReason);
    }

    [Fact]
    public void TrainerWinCommitsOnePayoutThenEvolvesBothSlotsBeforeResumingItsSourceContinuation()
    {
        var session = Trainer();
        var trainer = ReachTrainerResult(session);
        var menu = new TrainerBattleMenu098(session.Events!);
        var result = Assert.IsType<CampaignBattleSnapshot>(menu.Snapshot);
        Assert.Equal(trainer.Request!.ExecutionId, result.ExecutionId);
        Assert.Equal("Won", result.Outcome);
        Assert.False(menu.Handle(result.ExecutionId, result.Revision, CampaignBattleCommand.Confirm));
        Assert.All(session.Party.Slots.OfType<PartyPokemon>(), member => Assert.True(member.Pokemon.Level >= 7));
        Assert.Equal(0u, session.GameState.Wallet.Money);
        ConfirmTrainer(session);
        Assert.Equal(TrainerCampaignPhase098.Evolving105, trainer.Phase);
        Assert.Equal(64u, session.GameState.Wallet.Money);
        Assert.Contains("FLAG_NATIVE_BIT_1895", session.WorldSnapshot.Flags);
        session.Tick(null);
        Assert.True(session.EvolutionOwnsInput105);
        Assert.True(session.BattleEvolutionOwnsInput105);
        Assert.Equal(result.ExecutionId, menu.Snapshot?.ExecutionId);
        var random = session.GameState.Random;
        for (int draw = 0; draw < 320; draw++) random.Next16();
        Assert.Equal(2, CompleteEvolution(session).Count);
        Assert.False(session.BattleEvolutionOwnsInput105);
        Assert.Null(menu.Snapshot);
        for (int tick = 0; tick < 32 && session.Events!.IsActive; tick++)
        {
            if (session.Events.Snapshot.Dialogue is not null) ConfirmTrainer(session);
            session.Tick(null);
        }
        Assert.False(session.Events!.IsActive);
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
    public void TrainerLossAfterOneKnockoutEvolvesOnceAndReturnsThroughRecovery()
    {
        var session = TrainerRecovery107();
        Assert.True(session.Interact().Accepted);
        var events = session.Events!;
        var trainer = events.TrainerBattles!;
        for (int page = 0; page < 12 && trainer.Phase == TrainerCampaignPhase098.Intro; page++)
            ConfirmTrainer(session);
        Assert.Equal(TrainerCampaignPhase098.Active, trainer.Phase);
        string execution = trainer.Request!.ExecutionId;
        Assert.True(events.SubmitTrainerMove098(execution, MoveId.Flamethrower).HasValue, events.Snapshot.LastResult);
        Assert.Single(trainer.ActiveSession!.TrainerParty.UsableSlots());
        Assert.True(session.Party.Slots[0]!.Pokemon.Level >= 7);
        for (int turn = 0; turn < 12 && trainer.Phase == TrainerCampaignPhase098.Active; turn++)
            Assert.True(events.SubmitTrainerMove098(execution, MoveId.Growl).HasValue, events.Snapshot.LastResult);
        Assert.Equal(TrainerCampaignPhase098.Lost, trainer.Phase);
        Assert.True(session.Party.Slots[0]!.IsFainted);
        uint money = session.GameState.Wallet.Money;
        var random = session.GameState.Random;

        session.Tick(null);
        Assert.True(session.EvolutionOwnsInput105);
        Assert.Null(session.Whiteout);
        Assert.False(session.ReturnFromTrainerLoss098(execution));
        Assert.Equal(money, session.GameState.Wallet.Money);
        Assert.Single(CompleteEvolution(session));
        Assert.Equal((SpeciesId)266, session.Party.Slots[0]!.Pokemon.Species);
        Assert.Equal((byte)3, session.Party.Slots[0]!.AbilitySlotMask107);
        Assert.Equal(session.Party.Slots[0]!.MaxHp, session.Party.Slots[0]!.CurrentHp);
        Assert.False(session.ReturnFromTrainerLoss098(execution));
        var recovery = Assert.IsType<WhiteoutSnapshot067>(session.Whiteout);
        Assert.True(recovery.MoneyLost > 0);
        Assert.Equal(money - recovery.MoneyLost, session.GameState.Wallet.Money);
        for (int draw = 0; draw < 160; draw++) random.Next16();
        Assert.Equal(random.Capture(), session.GameState.RandomState);

        for (int tick = 0; tick < 4000 && session.SaveBlockedReason is not null; tick++)
        {
            if (events.Snapshot.Dialogue is { } dialogue)
                events.Confirm(dialogue.ExecutionId, dialogue.Revision);
            session.Tick(null);
        }
        Assert.Equal("Completed", session.Whiteout!.Phase);
        Assert.Equal("MAP_OLDALE_TOWN_POKEMON_CENTER_1F", session.Snapshot.Map);
        Assert.Null(session.SaveBlockedReason);
        Assert.DoesNotContain("FLAG_NATIVE_BIT_1895", session.WorldSnapshot.Flags);
        Assert.Single(session.Signals, signal => signal.Kind == "WhiteoutPrepared");
        Assert.Single(session.Signals, signal => signal.Kind == "WhiteoutControlReleased");
        var save = GameSaveIdentityCodec001.Decode(GameSaveIdentityCodec001.Encode(session));
        Assert.Equal(16, save.SchemaVersion);
        var restored = session.CreateGameSaveCandidate(save, advanceBerryTime002: false);
        Assert.Equal((byte)3, restored.Party.Slots[0]!.AbilitySlotMask107);
        Assert.Equal(session.GameState.RandomState, restored.GameState.RandomState);
    }

    private static TraversalSession TrainerRecovery107()
    {
        var source = LegalNewGameTests.Content();
        string corpus = Path.Combine(AppContext.BaseDirectory, "Corpus");
        var start = TrainerDevelopmentStart.Read(File.ReadAllText(Path.Combine(corpus, "win.json")));
        var files = new[] { Path.Combine(corpus, "trainer-events.json") }
            .Concat(new[] { "whiteout-events-067.json", "oldale-healing-005.json" }
                .Select(file => Path.Combine(LegalNewGameTests.Root, "Events", file)));
        var bundles = files.Select(file => JsonSerializer.Deserialize<SourceEventBundle>(File.ReadAllText(file),
            EventContentCatalog.JsonOptions)!).ToArray();
        var content = new EventContentCatalog(new(1,
            bundles.SelectMany(bundle => bundle.Events).GroupBy(entry => entry.Id).Select(group => group.Last()).ToArray(),
            bundles.SelectMany(bundle => bundle.Dialogues).GroupBy(entry => entry.Id).Select(group => group.Last()).ToArray(),
            bundles[0].MacroSourceSha256), movementEnabled: true, trainerBattlesEnabled: true,
            sourceObjectsEnabled: true, sceneServicesEnabled: true);
        var bootstrap = new TraversalSession(source.Maps, start.Map, start.X, start.Y, start.Facing,
            eventContent: content, warpResources: _ => WarpResourceStatus.Available,
            gameState: start.CreateState(), options: new(TextSpeed.Instant));
        var scene = new WorldScenePersistentState(true, null, "HEAL_LOCATION_OLDALE_TOWN", [], [], null, null, []);
        var campaign = new CampaignStateV1(NewGameSessionFactory.RngContract, scene, new(true, 720), [],
            new uint?[PartyState.MaxPartySize]);
        var session = bootstrap.CreateGameSaveCandidate(bootstrap.CaptureGameSave() with { Money = 3000 }, new(1234), campaign);
        // A prepared near-level member may take one knockout before the opposing team wins.
        session.Party.SetSlot(0, Wurmple(0x00050000) with
        {
            AbilitySlot105 = null,
            CurrentHp = 1,
            Moves = [new((int)MoveId.Flamethrower, 15, 15), new((int)MoveId.Growl, 40, 40)]
        });
        return session;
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
