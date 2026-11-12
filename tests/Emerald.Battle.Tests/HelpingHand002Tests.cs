using Emerald.Core;

namespace Emerald.Battle.Tests;

public sealed class HelpingHand002Tests
{
    private static PartyPokemon Member(uint pid, byte level, ushort ability, MoveId move) =>
        PartyPokemon.Create(pid, new(SpeciesId.Zigzagoon, level, ExperienceTables.MediumFast(level),
            NatureId.Hardy, default, default, ability), [new((int)move, MoveCatalog.Get(move).Pp, MoveCatalog.Get(move).Pp)]);

    [Fact]
    public void SinglesFailureUsesOnePpWithoutCallingAccuracyDamageOrOpposingPressure()
    {
        var user = Member(1, 8, 0, MoveId.HelpingHand);
        var foe = Member(2, 24, 46, MoveId.Withdraw);
        var battle = new BattleState(user.Pokemon, foe.Pokemon, [MoveId.HelpingHand], [MoveId.Withdraw]);
        var random = new Sfc32Random(1);
        var result = battle.ResolveTurn(MoveId.HelpingHand, ref random, MoveId.Withdraw);

        Assert.Equal(new[] { true, false }, result.PlayerActionOrder003);
        Assert.True(result.Player.Executed);
        Assert.False(result.Player.Hit);
        Assert.Null(result.Player.Accuracy);
        Assert.Null(result.Player.Damage);
        Assert.Null(result.Player.Critical);
        Assert.Equal(user.CurrentHp, result.PlayerHp);
        Assert.Equal(foe.CurrentHp, result.OpponentHp);
        Assert.Equal(19, battle.PlayerPp[MoveId.HelpingHand]);
        Assert.Equal(5, BattleSourceRules.Priority(MoveId.HelpingHand));
        Assert.Equal("TARGET_ALLY", BattleSourceRules.Target(MoveId.HelpingHand));
        // Independent source SFC32: initial speed tie, two order probes, next tie.
        Assert.Equal(10, battle.CurrentTurnTieIndex);
        Assert.Equal(18, battle.NextTurnTieIndex);
        Assert.Equal(new Sfc32State(3061017998, 3969809759, 1186023843, 21, 1), random.Capture());
    }

    [Fact]
    public void SleepCancelsBeforeHelpingHandCanSpendPp()
    {
        var user = Member(1, 8, 0, MoveId.HelpingHand) with
        {
            Status = new(PrimaryStatusCondition.Sleep, SleepTurns: 3)
        };
        var foe = Member(2, 24, 0, MoveId.HelpingHand);
        var battle = new BattleState(user.Pokemon, foe.Pokemon, [MoveId.HelpingHand], [MoveId.HelpingHand]);
        battle.SwitchPlayer(user);
        var random = new Sfc32Random(1);
        var result = battle.ResolveTurn(MoveId.HelpingHand, ref random, MoveId.HelpingHand);
        Assert.False(result.Player.Executed);
        Assert.Equal(20, battle.PlayerPp[MoveId.HelpingHand]);
        Assert.True(result.Opponent.Executed);
        Assert.False(result.Opponent.Hit);
        Assert.Equal(19, battle.OpponentPp[MoveId.HelpingHand]);
        Assert.Equal(new Sfc32State(3061017998, 3969809759, 1186023843, 21, 1), random.Capture());
    }

    [Fact]
    public void DoublesRejectsTheUnimplementedAllyBoostBeforeStartingABattle()
    {
        var four = Enumerable.Range(1, 4).Select(pid =>
            Member((uint)pid, 8, 0, pid == 1 ? MoveId.HelpingHand : MoveId.Tackle)).ToArray();
        var failure = Assert.Throws<NotSupportedException>(() => new BattleState(four));
        Assert.Contains("partner target and base-power", failure.Message);
        Assert.Equal(20, four[0].Moves.Single().CurrentPp);
    }
}
