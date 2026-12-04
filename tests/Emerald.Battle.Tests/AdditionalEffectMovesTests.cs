using Emerald.Core;

namespace Emerald.Battle.Tests;

public sealed class AdditionalEffectMovesTests
{
    [Fact]
    public void RechargeUsesTheNextActionEvenAtZeroPpAndConsumesNoMoveRandom()
    {
        var player = Pokemon(SpeciesId.Zigzagoon) with { AbilityId = 99 };
        var foe = Pokemon(SpeciesId.Mudkip, 70);
        var battle = new BattleState(player, foe, [MoveId.HyperBeam, MoveId.Harden], [MoveId.Harden]);
        battle.SwitchPlayer(PartyPokemon.Create(1, player,
            [new((int)MoveId.HyperBeam, 1, 5), Move(MoveId.Harden)]));
        var random = new Sfc32Random(41);

        var shot = battle.ResolveTurn(MoveId.HyperBeam, ref random, MoveId.Harden);
        Assert.True(shot.Player.Hit);
        Assert.Equal(MoveId.HyperBeam, battle.RequiredMove(true));
        Assert.Equal(0, battle.PlayerPp[MoveId.HyperBeam]);
        Assert.Equal(new[] { MoveId.HyperBeam }, battle.PlayerActionMoves);
        Assert.False(battle.CanSelectMove(MoveId.Harden, true));
        Assert.Throws<InvalidOperationException>(() => battle.SwitchPlayer(Member(5, SpeciesId.Treecko, MoveId.Harden)));

        var expected = random;
        // Both actors still participate in the turn-order ability preparations.
        expected.Next16();
        expected.Next16();
        ActionOrderResolver.DrawTieIndex(ref expected);
        var recharge = battle.ResolveTurn(MoveId.HyperBeam, ref random, MoveId.Harden);
        Assert.True(recharge.Player.Recharged);
        Assert.False(recharge.Player.Executed);
        Assert.Null(recharge.Player.Damage);
        Assert.Null(battle.RequiredMove(true));
        Assert.Equal(0, battle.PlayerPp[MoveId.HyperBeam]);
        Assert.Equal(expected.Capture(), random.Capture());
        Assert.True(battle.CanSelectMove(MoveId.Harden, true));
    }

    [Theory]
    [InlineData(MoveId.HyperBeam, SpeciesId.Duskull, 0, MoveId.Harden)]
    [InlineData(MoveId.HyperBeam, SpeciesId.Mudkip, 0, MoveId.Protect)]
    [InlineData(MoveId.RockWrecker, SpeciesId.Mudkip, 171, MoveId.Harden)]
    public void ImmunityOrProtectionDoesNotRequireRecharge(MoveId move, SpeciesId foeSpecies, ushort foeAbility, MoveId foeMove)
    {
        var player = Pokemon(SpeciesId.Treecko) with { AbilityId = 99 };
        var battle = new BattleState(player, Pokemon(foeSpecies) with { AbilityId = foeAbility }, [move], [foeMove]);
        var random = new Sfc32Random(41);
        var turn = battle.ResolveTurn(move, ref random, foeMove);

        Assert.Null(battle.RequiredMove(true));
        Assert.True(turn.Player.Executed);
        Assert.Null(turn.Player.Accuracy);
        Assert.Equal(MoveCatalog.Get(move).Pp - 1, battle.PlayerPp[move]);
        if (foeAbility == 171) Assert.Equal(foeAbility, Assert.Single(turn.Player.TargetAbilities!).Ability);
    }

    [Fact]
    public void ARechargeStillAppliesWhenTheKnockedOutFoeHasAReserve()
    {
        var player = Pokemon(SpeciesId.Zigzagoon, 50) with { AbilityId = 99 };
        var foe = Pokemon(SpeciesId.Mudkip, 1);
        var battle = new BattleState(player, foe, [MoveId.HyperBeam], [MoveId.Harden], deferVictoryRewards: true);
        var random = new Sfc32Random(29);
        Assert.Equal(BattleStatus.Won, battle.ResolveTurn(MoveId.HyperBeam, ref random, MoveId.Harden).Status);
        battle.SwitchOpponent(Member(2, SpeciesId.Mudkip, MoveId.Harden), forced: true);
        ushort incomingHp = battle.OpponentHp;

        var recharge = battle.ResolveTurn(MoveId.HyperBeam, ref random, MoveId.Harden);
        Assert.True(recharge.Player.Recharged);
        Assert.Equal(incomingHp, battle.OpponentHp);
    }

    [Fact]
    public void CoachingTargetsOnlyThePartnerAndWorksThroughProtect()
    {
        var battle = new BattleState([
            Member(1, SpeciesId.Treecko, MoveId.Coaching), Member(2, SpeciesId.Zigzagoon, MoveId.Harden),
            Member(3, SpeciesId.Mudkip, MoveId.Protect), Member(4, SpeciesId.Wingull, MoveId.Harden),
        ]);
        Assert.Equal(new[] { 2 }, battle.LegalDoublesTargets(0, MoveId.Coaching));
        var random = new Sfc32Random(1);
        var turn = battle.ResolveDoublesTurn([
            new(0, MoveId.Coaching, 2), new(1, MoveId.Harden, 1),
            new(2, MoveId.Protect, 2), new(3, MoveId.Harden, 3),
        ], ref random);

        var change = Assert.Single(turn.Actions.Single(action => action.Actor == 0).Result.SecondaryEffects!);
        Assert.True(change.Applied);
        Assert.Equal(7, turn.Participants[2].Stages[Stat.Attack]);
        Assert.Equal(7, turn.Participants[2].Stages[Stat.Defense]);
        Assert.All(turn.Participants.Where(p => p.Id != 2), p => Assert.Equal(6, p.Stages[Stat.Attack]));
    }

    [Fact]
    public void FangsUseTwoIndependentSecondaryDraws()
    {
        var player = Pokemon(SpeciesId.Treecko, 50) with { AbilityId = 99 };
        var battle = new BattleState(player, Pokemon(SpeciesId.Duskull, 1), [MoveId.FireFang], [MoveId.Harden], deferVictoryRewards: true);
        var random = new Sfc32Random(0);
        var shot = battle.ResolveTurn(MoveId.FireFang, ref random, MoveId.Harden);
        var effects = Assert.IsAssignableFrom<IReadOnlyList<SecondaryEffectResult>>(shot.Player.SecondaryEffects);
        Assert.Equal(new[] { SecondaryEffectKind.Burn, SecondaryEffectKind.Flinch }, effects.Select(effect => effect.Kind));

        var expected = new Sfc32Random(0);
        expected.Restore(shot.Player.Damage!.Value.RandomState);
        Assert.Equal(SecondaryEffectRules.RollPercent(ref expected), effects[0].Roll);
        Assert.Equal(SecondaryEffectRules.RollPercent(ref expected), effects[1].Roll);
        Assert.Equal(expected.State, shot.RandomState);
    }

    [Fact]
    public void SheerForceBoostsPowerWithoutRollingOrApplyingTheImportedSecondaryEffects()
    {
        var player = Pokemon(SpeciesId.Treecko, 50) with { AbilityId = 125 };
        var battle = new BattleState(player, Pokemon(SpeciesId.Duskull, 1), [MoveId.FireFang], [MoveId.Harden], deferVictoryRewards: true);
        var random = new Sfc32Random(0);
        var shot = battle.ResolveTurn(MoveId.FireFang, ref random, MoveId.Harden);

        Assert.Equal(85, SourcePowerRules067.Apply(MoveCatalog.Get(MoveId.FireFang), player.AbilityId).Power);
        Assert.Equal(97, SourcePowerRules067.Apply(MoveCatalog.Get(MoveId.FireFang), 173).Power);
        Assert.Empty(shot.Player.SecondaryEffects!);
        Assert.Equal(shot.Player.Damage!.Value.RandomState, shot.RandomState);
    }

    [Fact]
    public void WhirlpoolUsesTheBindingDurationAndResidualOfTheSharedResolver()
    {
        var player = Pokemon(SpeciesId.Treecko) with { AbilityId = 99 };
        var foe = Pokemon(SpeciesId.Mudkip);
        var battle = new BattleState(player, foe, [MoveId.Whirlpool], [MoveId.Harden]);
        var random = new Sfc32Random(11);
        var turn = battle.ResolveTurn(MoveId.Whirlpool, ref random, MoveId.Harden);
        var binding = Assert.Single(turn.Player.SecondaryEffects!);
        Assert.Equal(SecondaryEffectKind.Binding, binding.Kind);
        Assert.True(binding.Applied);
        var expected = new Sfc32Random(0);
        expected.Restore(turn.Player.Damage!.Value.RandomState);
        Assert.Equal(4 + (expected.Next16() >> 15), binding.ResultingStage);
        ActionOrderResolver.DrawTieIndex(ref expected);
        Assert.Equal(expected.State, turn.RandomState);
        var tick = Assert.Single(turn.BindingResiduals!);
        Assert.Equal(MoveId.Whirlpool, tick.Move);
        Assert.Equal(foe.CalculateStats().Hp / 8, tick.HpBefore - tick.HpAfter);
    }

    private static PersistentPokemon Pokemon(SpeciesId species, byte level = 25) =>
        new(species, level, ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate, level),
            NatureId.Hardy, IndividualValues.Max, default, 0);

    private static PartyPokemon Member(uint identity, SpeciesId species, MoveId move) =>
        PartyPokemon.Create(identity, Pokemon(species), [Move(move)]);

    private static MoveState Move(MoveId move)
    {
        byte pp = MoveCatalog.Get(move).Pp;
        return new((int)move, pp, pp);
    }
}
