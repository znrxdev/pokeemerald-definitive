using Emerald.Battle;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class BattleEvolutionBatch105Tests
{
    [Fact]
    public void CommitsAfterTheSceneBoundaryAndLearnsOnlyTheDestinationsEvolutionMove()
    {
        var session = LegalNewGameTests.New();
        LegalNewGameTests.SettleTruck(session);
        var state = session.GameState;
        state.Party.SetSlot(0, Member(0x00050000, 6));
        var before = BattleEvolutionBatch105.Capture(state.Party);
        var leveled = Member(0x00050000, 7) with { Nickname = "SPARK", Pokerus = 0 };
        state.Party.SetSlot(0, leveled);
        var rng = state.RandomState;
        var batch = new BattleEvolutionBatch105(state, before);
        Assert.Same(leveled, state.Party.Slots[0]);
        Assert.False(batch.Committed);
        Assert.Throws<InvalidOperationException>(() => batch.BeginNextMove());
        batch.Commit();
        var evolved = state.Party.Slots[0]!;
        Assert.Equal((SpeciesId)266, evolved.Pokemon.Species);
        Assert.Equal(61, evolved.Pokemon.AbilityId);
        Assert.Equal("SPARK", evolved.Nickname);
        Assert.Equal(leveled.Moves, evolved.Moves);
        Assert.Contains((SpeciesId)266, state.CampaignServices005!.Acquisition006!.Pokedex!.Caught);
        batch.Commit();
        Assert.Same(evolved, state.Party.Slots[0]);
        Assert.Equal(MoveId.Harden, batch.BeginNextMove());
        batch.ResolveMove();
        Assert.Equal(leveled.Moves, state.Party.Slots[0]!.Moves.Take(leveled.Moves.Count));
        Assert.Equal(new MoveState(106, 30, 30), state.Party.Slots[0]!.Moves[^1]);
        Assert.Null(batch.BeginNextMove());
        batch.Finish();
        Assert.True(batch.Complete);
        Assert.Single(batch.Results);
        Assert.Equal(rng, state.RandomState);
    }

    [Fact]
    public void CancellationPreservesGainedExperienceAndPermitsALaterBattleToRetry()
    {
        var member = Member(0x00040000, 7);
        var state = new ApplicationGameState(new([member]), new Sfc32Random(23).Capture());
        var entry = new EvolutionEntry105(0, member.Personality, SpeciesId.Wurmple, 6);
        var batch = new BattleEvolutionBatch105(state, [entry]);
        batch.Finish(canceled: true);
        Assert.True(batch.Complete);
        Assert.Same(member, state.Party.Slots[0]);
        Assert.True(Assert.Single(batch.Results).Canceled);
        Assert.True(new BattleEvolutionBatch105(state, BattleEvolutionBatch105.Capture(state.Party)).Complete);
        var later = BattleEvolutionBatch105.Capture(state.Party);
        state.Party.SetSlot(0, Member(member.Personality, 8));
        var retry = new BattleEvolutionBatch105(state, later);
        Assert.Equal((SpeciesId)268, retry.Current!.After.Pokemon.Species);
    }

    [Fact]
    public void FullMovesUseTheExistingHmRestrictionAndPpReplacementRules()
    {
        var member = Member(0x00050000, 7) with
        {
            Moves = [new(33, 13, 56), new(81, 9, 40), new(40, 2, 35), new(57, 4, 15)]
        };
        var state = new ApplicationGameState(new([member]), new Sfc32Random(3).Capture());
        var batch = new BattleEvolutionBatch105(state, [new(0, member.Personality, SpeciesId.Wurmple, 6)]);
        batch.Commit();
        batch.BeginNextMove();
        batch.ResolveMove();
        Assert.Equal(MoveId.Harden, batch.PendingMove);
        Assert.Throws<InvalidOperationException>(() => batch.ResolveMove(3));
        batch.ResolveMove(1);
        Assert.Equal(new MoveState(33, 13, 56), state.Party.Slots[0]!.Moves[0]);
        Assert.Equal(new MoveState(106, 30, 30), state.Party.Slots[0]!.Moves[1]);
        Assert.Equal(member.Moves[3], state.Party.Slots[0]!.Moves[3]);
    }

    [Fact]
    public void NewlyCaughtIdentityAndAlreadyProcessedSlotDoNotEvolveAgain()
    {
        var original = Member(0x00040000, 7);
        var state = new ApplicationGameState(new([original]), new Sfc32Random(9).Capture());
        var batch = new BattleEvolutionBatch105(state, [new(0, original.Personality, SpeciesId.Wurmple, 6)]);
        batch.Commit();
        batch.BeginNextMove();
        batch.ResolveMove(decline: true);
        Assert.Null(batch.BeginNextMove());
        batch.Finish();
        Assert.True(batch.Complete);
        Assert.Equal(268, (ushort)state.Party.Slots[0]!.Pokemon.Species);
        Assert.DoesNotContain(state.Party.Slots[0]!.Moves, move => move.MoveId == 106);
        state.Party.SetSlot(0, Member(1234, 10));
        Assert.True(new BattleEvolutionBatch105(state, [new(0, original.Personality, SpeciesId.Wurmple, 6)]).Complete);
    }

    [Fact]
    public void RejectsExternalPartyMutationAndRetainsUnknownLegacyAbility()
    {
        var member = Member(0x00050000, 7);
        var state = new ApplicationGameState(new([member]), new Sfc32Random(3).Capture());
        var entry = new EvolutionEntry105(0, member.Personality, SpeciesId.Wurmple, 6);
        var batch = new BattleEvolutionBatch105(state, [entry]);
        state.Party.SetSlot(0, member with { Nickname = "CHANGED" });
        Assert.Throws<InvalidOperationException>(() => batch.Commit());
        var legacy = member with { Pokemon = member.Pokemon with { AbilityId = 0 } };
        state.Party.SetSlot(0, legacy);
        var blocked = new BattleEvolutionBatch105(state, [entry]);
        Assert.NotNull(blocked.Failure);
        Assert.True(blocked.Complete);
        Assert.Single(blocked.Deferred107);
        Assert.Empty(blocked.Results);
        Assert.Same(legacy, state.Party.Slots[0]);
    }

    private static PartyPokemon Member(uint pid, byte level)
    {
        var p = new PersistentPokemon(SpeciesId.Wurmple, level, ExperienceTables.MediumFast(level),
            NatureId.Hardy, new(0, 1, 2, 3, 4, 5), new(), 19);
        return PartyPokemon.Create(pid, p, [new(33, 15, 40), new(81, 22, 40)]);
    }
}
