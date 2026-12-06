using Emerald.Battle;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class EncounterRewardContinuationTests
{
    [Fact]
    public void VictoryAwardsExpAndEvsWhenANewMoveHasNoBattleHandler()
    {
        var lead = BeforeLevel(SpeciesId.Ralts, 36, MoveId.Psybeam);
        var (party, battle, menu) = Encounter(lead);
        var before = party.Active!;
        uint expectedExperience = SourceProgressionRules067.Experience(battle.Battle.Opponent, before.Pokemon);
        var expectedEffort = SourceProgressionRules067.YieldFor(battle.Battle.Opponent.Species, before);

        Press(menu);
        Press(menu);

        Assert.Equal(EncounterOutcome.Won, battle.Outcome);
        Assert.Null(battle.ProgressionGap);
        Assert.False(battle.RewardsPending);
        Assert.Equal(new UnavailableEncounterMove("Ralts", (MoveId)138), Assert.Single(battle.UnavailableLevelUpMoves));
        Assert.Equal(36, party.Active!.Pokemon.Level);
        Assert.Equal(before.Pokemon.Experience + expectedExperience, party.Active.Pokemon.Experience);
        Assert.Equal(expectedEffort, party.Active.Pokemon.EVs);
        Assert.Equal(before.Personality, party.Active.Personality);
        var move = Assert.Single(party.Active.Moves);
        Assert.Equal((int)MoveId.Psybeam, move.MoveId);
        Assert.Equal(before.Moves[0].CurrentPp - 1, move.CurrentPp);

        Press(menu);
        Assert.Contains("Dream Eater", menu.Snapshot.Message);
        Press(menu);
        Assert.Equal("Result", menu.Phase);
        Press(menu);
        Assert.True(menu.ReturnRequested);
        Assert.Equal(before.Pokemon.Experience + expectedExperience, party.Active.Pokemon.Experience);
    }

    [Fact]
    public void UnavailableMoveNoticeDoesNotDismissASupportedSharedExpLearningChoice()
    {
        var reserve = BeforeLevel(SpeciesId.Treecko, 16, MoveId.Leafage, MoveId.Pound, MoveId.Growl, MoveId.Absorb)
            with { Personality = 2, HeldItem = ItemId.ExpShare };
        var (party, battle, menu) = Encounter(BeforeLevel(SpeciesId.Ralts, 36, MoveId.Psybeam), reserve);

        Press(menu);
        Press(menu);
        Assert.Equal(EncounterOutcome.AwaitingMoveLearning, battle.Outcome);
        Assert.Equal(MoveId.Pursuit, battle.PendingLearnedMove);
        Assert.Equal(16, party.Slots[1]!.Pokemon.Level);

        Press(menu);
        Assert.Contains("Dream Eater", menu.Snapshot.Message);
        Press(menu);
        Assert.Equal("Learn", menu.Phase);
        Press(menu);
        Assert.Equal("Replace", menu.Phase);
        Press(menu);
        Assert.Equal((int)MoveId.Pursuit, party.Slots[1]!.Moves[0].MoveId);
        Assert.False(battle.RewardsPending);
        Press(menu);
        Assert.Equal("Result", menu.Phase);
        Press(menu);
        Assert.True(menu.ReturnRequested);
    }

    [Fact]
    public void RaltsLearnsHealPulseInAnOpenSlotAndReturnsFromVictory()
    {
        var (party, battle, menu) = Encounter(BeforeLevel(SpeciesId.Ralts, 33, MoveId.Psybeam));

        Press(menu);
        Press(menu);
        var pulse = Assert.Single(party.Active!.Moves, move => move.MoveId == (int)MoveId.HealPulse);
        Assert.Equal(10, pulse.CurrentPp);
        Assert.Equal(33, party.Active.Pokemon.Level);
        Assert.Empty(battle.UnavailableLevelUpMoves);

        for (int i = 0; i < 5 && !menu.ReturnRequested; i++) Press(menu);
        Assert.True(menu.ReturnRequested);
    }

    [Fact]
    public void MissingRewardRulesReportTheUnawardedRewardAndReleaseTheResult()
    {
        const SpeciesId whismur = (SpeciesId)293;
        Assert.Throws<KeyNotFoundException>(() => SourceProgressionRules067.Learnset(whismur));
        var lead = Member(1, whismur, 32, [MoveId.Psybeam]);
        var (party, battle, menu) = Encounter(lead);

        Press(menu);
        Press(menu);
        Assert.Equal(EncounterOutcome.Won, battle.Outcome);
        Assert.NotNull(battle.ProgressionGap);
        Assert.False(battle.RewardsPending);
        Assert.Equal(lead.Pokemon, party.Active!.Pokemon);

        Press(menu);
        Assert.Contains("could not be awarded", menu.Snapshot.Message);
        Assert.NotNull(menu.Diagnostic);
        Press(menu);
        Assert.Equal("Result", menu.Phase);
        Press(menu);
        Assert.True(menu.ReturnRequested);
    }

    private static (PartyState Party, EncounterBattleSession067 Battle, EncounterBattleMenu067 Menu) Encounter(params PartyPokemon[] members)
    {
        var party = new PartyState(members);
        party.SelectActive(0);
        var state = new ApplicationGameState(party, new Sfc32Random(41).Capture());
        var enemy = Member(9, SpeciesId.Zigzagoon, 6, [MoveId.Tackle]);
        var battle = new EncounterBattleSession067("victory", state, enemy, new(0, 0));
        return (party, battle, new EncounterBattleMenu067(battle));
    }

    private static PartyPokemon BeforeLevel(SpeciesId species, byte threshold, params MoveId[] moves)
    {
        var member = Member(1, species, (byte)(threshold - 1), moves);
        var growth = SpeciesCatalog.Get(species).GrowthRate;
        return member with { Pokemon = member.Pokemon with { Experience = ExperienceTables.For(growth, threshold) - 1 } };
    }

    private static PartyPokemon Member(uint id, SpeciesId species, byte level, MoveId[] moves)
    {
        var growth = SpeciesCatalog.Get(species).GrowthRate;
        var pokemon = new PersistentPokemon(species, level, ExperienceTables.For(growth, level), NatureId.Hardy,
            IndividualValues.Max, default, 0);
        return PartyPokemon.Create(id, pokemon, moves.Select(move =>
        {
            byte pp = MoveCatalog.Get(move).Pp;
            return new MoveState((int)move, pp, pp);
        }));
    }

    private static void Press(EncounterBattleMenu067 menu)
    {
        var snapshot = menu.Snapshot;
        Assert.True(menu.Handle(snapshot.ExecutionId, snapshot.Revision, CampaignBattleCommand.Confirm));
    }
}
