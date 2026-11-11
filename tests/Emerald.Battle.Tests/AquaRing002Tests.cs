using Emerald.Core;

namespace Emerald.Battle.Tests;

public sealed class AquaRing002Tests
{
    private static PartyPokemon Mon(uint id, byte level, ushort? hp, MoveId move, ushort ability = 0,
        ItemId? item = null, PrimaryStatusCondition condition = PrimaryStatusCondition.None)
    {
        var pokemon = new PersistentPokemon(SpeciesId.Zigzagoon, level, ExperienceTables.MediumFast(level),
            NatureId.Hardy, new(29, 31, 31, 31, 31, 31), new(), ability);
        byte pp = MoveCatalog.Get(move).Pp;
        return PartyPokemon.Create(id, pokemon, [new((int)move, pp, pp)], currentHp: hp, heldItem: item)
            with { Status = new(condition, 0) };
    }

    private static BattleState Singles(PartyPokemon player, PartyPokemon foe)
    {
        var battle = new BattleState(player.Pokemon, foe.Pokemon,
            player.Moves.Select(m => (MoveId)m.MoveId), foe.Moves.Select(m => (MoveId)m.MoveId),
            deferVictoryRewards: true);
        battle.SwitchPlayer(player);
        battle.SwitchOpponent(foe);
        return battle;
    }

    [Theory]
    [InlineData(null, 0, 58)]
    [InlineData(ItemId.BigRoot, 0, 60)]
    [InlineData(ItemId.BigRoot, 103, 58)]
    public void SetupAndHealingShareTheNativeEndTurnBoundaryWithoutExtraRng(ItemId? item, ushort ability, ushort expected)
    {
        var actor = Mon(1, 58, 50, MoveId.AquaRing, ability, item);
        var foe = Mon(2, 58, null, MoveId.Withdraw, 46);
        Assert.Equal((ushort)128, actor.MaxHp);
        var battle = Singles(actor, foe);
        var control = Singles(Mon(1, 58, 50, MoveId.Withdraw, ability, item), foe);
        var random = new Sfc32Random(9);
        var controlRandom = random;

        var first = battle.ResolveTurn(MoveId.AquaRing, ref random, MoveId.Withdraw);
        control.ResolveTurn(MoveId.Withdraw, ref controlRandom, MoveId.Withdraw);

        Assert.True(first.Player.AquaRingStarted);
        Assert.Equal((byte)19, battle.PlayerPp[MoveId.AquaRing]); // self target, even against Pressure
        Assert.Equal(expected, first.PlayerHp);
        Assert.Equal(new MoveRecovery067(0, 50, expected, (ushort)(expected - 50),
            (ushort)(expected - 50), "AquaRing"), Assert.Single(first.AquaRingRecovery!));
        Assert.Equal(random.Capture(), controlRandom.Capture());
        Assert.Equal(item, battle.PlayerHeldItem);

        var duplicate = battle.ResolveTurn(MoveId.AquaRing, ref random, MoveId.Withdraw);
        control.ResolveTurn(MoveId.Withdraw, ref controlRandom, MoveId.Withdraw);
        Assert.False(duplicate.Player.AquaRingStarted);
        Assert.True(duplicate.Player.Executed);
        Assert.False(duplicate.Player.Hit);
        Assert.Equal((byte)18, battle.PlayerPp[MoveId.AquaRing]);
        Assert.Equal((ushort)(expected * 2 - 50), duplicate.PlayerHp);
        Assert.Equal(random.Capture(), controlRandom.Capture());
    }

    [Theory]
    [InlineData(1, 11, 12, 1, 1)]
    [InlineData(58, 127, 128, 8, 1)]
    [InlineData(58, 128, 128, 0, 0)]
    public void FullHpStillSetsTheRingAndRecoveryHonorsMinimumAndCap(
        byte level, ushort hp, ushort expected, ushort amount, ushort restored)
    {
        var battle = Singles(Mon(1, level, hp, MoveId.AquaRing), Mon(2, 58, null, MoveId.Withdraw));
        var random = new Sfc32Random(4);
        var turn = battle.ResolveTurn(MoveId.AquaRing, ref random, MoveId.Withdraw);

        Assert.True(turn.Player.AquaRingStarted);
        Assert.True(battle.PlayerVolatile.AquaRing);
        Assert.Equal(expected, turn.PlayerHp);
        if (restored == 0)
            Assert.Null(turn.AquaRingRecovery);
        else
            Assert.Equal(new MoveRecovery067(0, hp, expected, amount, restored, "AquaRing"), Assert.Single(turn.AquaRingRecovery!));
    }

    [Fact]
    public void HealingPrecedesPoisonAndTheRingClearsWhenItsOwnerSwitches()
    {
        var poisoned = Mon(1, 58, 12, MoveId.AquaRing, condition: PrimaryStatusCondition.Poison);
        var foe = Mon(2, 58, null, MoveId.Withdraw);
        var battle = Singles(poisoned, foe);
        var random = new Sfc32Random(7);
        var turn = battle.ResolveTurn(MoveId.AquaRing, ref random, MoveId.Withdraw);

        Assert.Equal((ushort)20, Assert.Single(turn.AquaRingRecovery!).HpAfter);
        Assert.Equal((ushort)4, turn.PlayerHp); // 12 + floor(128/16) - floor(128/8)
        Assert.Equal(BattleStatus.AwaitingAction, turn.Status);

        battle.SwitchPlayer(Mon(3, 58, 50, MoveId.Withdraw));
        Assert.False(battle.PlayerVolatile.AquaRing);
        var afterSwitch = battle.ResolveSwitchTurn(ref random);
        Assert.Null(afterSwitch.AquaRingRecovery);
        Assert.Equal((ushort)50, afterSwitch.PlayerHp);
    }

    [Fact]
    public void ADefeatedRingOwnerCannotHealAfterTheLastAction()
    {
        var battle = Singles(Mon(1, 58, 1, MoveId.AquaRing), Mon(2, 20, null, MoveId.Tackle));
        var random = new Sfc32Random(7);

        var result = battle.ResolveTurn(MoveId.AquaRing, ref random, MoveId.Tackle);

        Assert.True(result.Player.AquaRingStarted);
        Assert.Equal(BattleStatus.Lost, result.Status);
        Assert.Equal((ushort)0, result.PlayerHp);
        Assert.Null(result.AquaRingRecovery);
    }

    [Fact]
    public void BothSidesOfDoublesRecoverInEndTurnSpeedOrder()
    {
        var battle = new BattleState(new[]
        {
            Mon(1, 58, 50, MoveId.AquaRing),
            Mon(2, 50, 50, MoveId.AquaRing),
            Mon(3, 42, 50, MoveId.AquaRing),
            Mon(4, 34, 50, MoveId.AquaRing)
        });
        var random = new Sfc32Random(5);
        var choices = Enumerable.Range(0, 4).Select(i => new DoublesMoveChoice067(i, MoveId.AquaRing, i)).ToArray();

        var turn = battle.ResolveDoublesTurn(choices, ref random);

        Assert.All(turn.Actions, action => Assert.True(action.Result.AquaRingStarted));
        Assert.Equal(new[] { 0, 1, 2, 3 }, turn.AquaRingRecovery!.Select(recovery => recovery.Actor));
        Assert.Equal(new ushort[] { 58, 57, 56, 54 }, turn.Participants.Select(p => p.Member.CurrentHp));
        Assert.All(turn.Participants, p => Assert.Equal((byte)19, Assert.Single(p.Member.Moves).CurrentPp));
        Assert.Equal(23u, random.Capture().Counter); // tie, four preparation rolls, next tie
    }
}
