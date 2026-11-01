using Emerald.Battle;
using Emerald.Core;

namespace Emerald.Battle.Tests;

public sealed class BattleStatusTests
{
    [Fact]
    public void ExpansionPrimaryStatusBitsMapToDistinctPersistentConditions()
    {
        Assert.Equal(PrimaryStatusCondition.Poison, (PrimaryStatusCondition)1);
        Assert.Equal(PrimaryStatusCondition.Burn, (PrimaryStatusCondition)2);
        Assert.Equal(PrimaryStatusCondition.Paralysis, (PrimaryStatusCondition)3);
        Assert.Equal(PrimaryStatusCondition.Sleep, (PrimaryStatusCondition)4);
        Assert.Equal(PrimaryStatusCondition.Freeze, (PrimaryStatusCondition)5);
        Assert.Equal(PrimaryStatusCondition.ToxicPoison, (PrimaryStatusCondition)6);
    }

    [Fact]
    public void PoisonAndBurnUseActiveExpansionResidualRules()
    {
        Assert.Equal((ushort)12, BattleStatusRules.ApplyResidualDamage(PrimaryStatusCondition.Poison, 100));
        Assert.Equal((ushort)6, BattleStatusRules.ApplyResidualDamage(PrimaryStatusCondition.Burn, 100));
        Assert.Equal((ushort)1, BattleStatusRules.ApplyResidualDamage(PrimaryStatusCondition.Poison, 1));
    }

    [Fact]
    public void StatusApplicationHonorsSourceTypeImmunitiesAndExclusivity()
    {
        var fire = new BattleStatusState();
        Assert.False(fire.TryApply(PrimaryStatusCondition.Burn, PokemonType.Fire).Applied);
        Assert.Equal(StatusApplicationFailure.TypeImmune, fire.TryApply(PrimaryStatusCondition.Burn, PokemonType.Fire).Failure);

        var normal = new BattleStatusState();
        Assert.True(normal.TryApply(PrimaryStatusCondition.Poison, PokemonType.Normal).Applied);
        Assert.Equal(StatusApplicationFailure.AlreadyAffected,
            normal.TryApply(PrimaryStatusCondition.Burn, PokemonType.Normal).Failure);
    }

    [Fact]
    public void SleepUsesDeterministicOneToThreeTurnWindowAndWakesOnZero()
    {
        var state = new BattleStatusState();
        var applied = state.TryApply(PrimaryStatusCondition.Sleep, PokemonType.Normal, random: new Sfc32Random(42));
        Assert.InRange(applied.SleepTurns, (byte)2, (byte)4);
        var turns = applied.SleepTurns;
        for (var i = 1; i < turns; i++)
            Assert.False(state.ResolveTurnStart(new Sfc32Random((uint)i)).CanAct);
        var wake = state.ResolveTurnStart(new Sfc32Random(99));
        Assert.True(wake.CanAct);
        Assert.True(wake.Recovered);
        Assert.Equal(PrimaryStatusCondition.None, state.Condition);
    }

    [Fact]
    public void ParalysisUsesVerifiedGen9OneInFourActionBlockAndFreezeCanThaw()
    {
        var paralysis = new BattleStatusState();
        Assert.True(paralysis.TryApply(PrimaryStatusCondition.Paralysis, PokemonType.Normal).Applied);
        var observed = Enumerable.Range(0, 64)
            .Select(i => paralysis.ResolveTurnStart(new Sfc32Random((uint)i)).CanAct)
            .ToArray();
        Assert.Contains(false, observed);
        Assert.Contains(true, observed);

        var freeze = new BattleStatusState();
        Assert.True(freeze.TryApply(PrimaryStatusCondition.Freeze, PokemonType.Normal).Applied);
        var thawed = Enumerable.Range(0, 64)
            .Select(i => freeze.ResolveTurnStart(new Sfc32Random((uint)i)))
            .FirstOrDefault(x => x.Recovered);
        Assert.True(thawed.Recovered);
    }

    [Fact]
    public void BurnAttackPenaltyMatchesActiveBattleRule()
    {
        Assert.Equal((ushort)50, BattleStatusState.ApplyBurnAttackPenalty(100));
        Assert.Equal((ushort)0, BattleStatusState.ApplyBurnAttackPenalty(1));
    }

    [Fact]
    public void ToxicDamageEscalatesAndCapsItsPersistentCounter()
    {
        var state = new BattleStatusState();
        Assert.True(state.TryApply(PrimaryStatusCondition.ToxicPoison, PokemonType.Normal).Applied);
        Assert.Equal((ushort)6, state.ProcessEndTurnAndAdvance(96));
        Assert.Equal((ushort)12, state.ProcessEndTurnAndAdvance(96));
        Assert.Equal((byte)2, state.ToxicCounter);
        state.Restore(new PersistentStatus(PrimaryStatusCondition.ToxicPoison, 15));
        Assert.Equal((ushort)90, state.ProcessEndTurnAndAdvance(96));
        Assert.Equal((byte)15, state.ToxicCounter);
    }

    [Fact]
    public void RestoreAndSwitchCounterResetPreservePersistentStatus()
    {
        var state = new BattleStatusState();
        state.Restore(new PersistentStatus(PrimaryStatusCondition.Sleep, SleepTurns: 2));
        Assert.Equal((byte)2, state.SleepTurns);
        state.ResetBattleCounters();
        Assert.Equal(PrimaryStatusCondition.Sleep, state.Persistent.Condition);
        state.Restore(PersistentStatus.Healthy);
        Assert.Equal(PrimaryStatusCondition.None, state.Condition);
        Assert.Equal((byte)0, state.SleepTurns);
    }

    [Fact]
    public void StatusMoveUsesBattleDispatchAndUpdatesOpponentState()
    {
        var player = new PersistentPokemon(SpeciesId.Mudkip, 10, ExperienceTables.MediumSlow(10), NatureId.Hardy, IndividualValues.Max, new(0, 0, 0, 0, 0, 0), 67);
        var opponent = new PersistentPokemon(SpeciesId.Zigzagoon, 10, ExperienceTables.MediumFast(10), NatureId.Hardy, IndividualValues.Max, new(0, 0, 0, 0, 0, 0), 53);
        var battle = new BattleState(player, opponent, [MoveId.PoisonPowder]);

        battle.UseMove(MoveId.PoisonPowder, new Sfc32Random(0x01020304));

        Assert.Equal(PrimaryStatusCondition.Poison, battle.OpponentStatus.Condition);
        Assert.True(battle.LastStatusEffect!.Value.Applied);
        Assert.Equal((byte)34, battle.PlayerPp[MoveId.PoisonPowder]);
    }

    [Fact]
    public void ToxicMoveDispatchesThroughBattleStateAndAppliesFirstResidualTick()
    {
        var player = new PersistentPokemon(SpeciesId.Mudkip, 10, ExperienceTables.MediumSlow(10), NatureId.Hardy, IndividualValues.Max, new(0, 0, 0, 0, 0, 0), 67);
        var opponent = new PersistentPokemon(SpeciesId.Zigzagoon, 10, ExperienceTables.MediumFast(10), NatureId.Hardy, IndividualValues.Max, new(0, 0, 0, 0, 0, 0), 53);
        var battle = new BattleState(player, opponent, [MoveId.Toxic], [MoveId.Growl]);
        battle.UseMove(MoveId.Toxic, new Sfc32Random(0x01020304));
        Assert.Equal(PrimaryStatusCondition.ToxicPoison, battle.OpponentStatus.Condition);
        Assert.Equal((ushort)(opponent.CalculateStats().Hp - Math.Max(1, opponent.CalculateStats().Hp / 16)), battle.OpponentHp);
    }

    [Fact]
    public void EndTurnToxicResidualCanReachZeroAndFinalizeVictory()
    {
        var player = new PersistentPokemon(SpeciesId.Mudkip, 10, ExperienceTables.MediumSlow(10), NatureId.Hardy, IndividualValues.Max, new(0, 0, 0, 0, 0, 0), 67);
        var opponent = new PersistentPokemon(SpeciesId.Zigzagoon, 1, ExperienceTables.MediumFast(1), NatureId.Hardy, IndividualValues.Max, new(0, 0, 0, 0, 0, 0), 53);
        var battle = new BattleState(player, opponent, [MoveId.Growl]);
        Assert.True(battle.OpponentStatus.TryApply(PrimaryStatusCondition.ToxicPoison, PokemonType.Normal).Applied);

        for (var i = 0; i < 20 && battle.Status == BattleStatus.AwaitingAction; i++)
            battle.UseMove(MoveId.Growl, new Sfc32Random((uint)i));

        Assert.Equal(BattleStatus.Won, battle.Status);
        Assert.Equal((ushort)0, battle.OpponentHp);
        Assert.True(battle.ExperienceGained > 0);
    }

    [Fact]
    public void SecondaryStatStageUsesReusableDispatchForLeer()
    {
        var player = new PersistentPokemon(SpeciesId.Mudkip, 10, ExperienceTables.MediumSlow(10), NatureId.Hardy, IndividualValues.Max, new(0, 0, 0, 0, 0, 0), 67);
        var opponent = new PersistentPokemon(SpeciesId.Zigzagoon, 20, ExperienceTables.MediumFast(20), NatureId.Hardy, IndividualValues.Max, new(0, 0, 0, 0, 0, 0), 53);
        var battle = new BattleState(player, opponent, [MoveId.Leer]);

        battle.UseMove(MoveId.Leer, new Sfc32Random(0x10203040));

        Assert.Equal((byte)5, battle.OpponentStages[Stat.Defense]);
        var effect = Assert.Single(battle.LastSecondaryEffects);
        Assert.True(effect.Applied);
        Assert.Equal(SecondaryEffectKind.StatGroup, effect.Kind);
        var change=Assert.Single(effect.Changes!);
        Assert.Equal(Stat.Defense, change.Stat);
        Assert.Equal((sbyte)-1, change.Delta);
    }

    [Fact]
    public void SecondaryBurnChanceConsumesWeightedRollAndCanPassOrMiss()
    {
        var player = new PersistentPokemon(SpeciesId.Mudkip, 10, ExperienceTables.MediumSlow(10), NatureId.Hardy, IndividualValues.Max, new(0, 0, 0, 0, 0, 0), 67);
        var opponent = new PersistentPokemon(SpeciesId.Zigzagoon, 50, ExperienceTables.MediumFast(50), NatureId.Hardy, IndividualValues.Max, new(0, 0, 0, 0, 0, 0), 53);
        var passed = false;
        var missed = false;

        for (uint seed = 0; seed < 256 && (!passed || !missed); seed++)
        {
            var battle = new BattleState(player, opponent, [MoveId.Ember]);
            battle.UseMove(MoveId.Ember, new Sfc32Random(seed));
            var effect = Assert.Single(battle.LastSecondaryEffects);
            passed |= effect.Applied;
            missed |= effect.Failure == SecondaryEffectFailure.ChanceMiss;
        }

        Assert.True(passed);
        Assert.True(missed);
    }

    [Fact]
    public void SecondaryEffectIsReportedByCompleteTurnResolutionAfterDamage()
    {
        var player = new PersistentPokemon(SpeciesId.Mudkip, 50, ExperienceTables.MediumSlow(50), NatureId.Hardy, IndividualValues.Max, new(0, 0, 0, 0, 0, 0), 67);
        var opponent = new PersistentPokemon(SpeciesId.Zigzagoon, 50, ExperienceTables.MediumFast(50), NatureId.Hardy, IndividualValues.Max, new(0, 0, 0, 0, 0, 0), 53);
        var battle = new BattleState(player, opponent, [MoveId.Ember], [MoveId.Tackle]);

        var turn = battle.ResolveTurn(MoveId.Ember, new Sfc32Random(0x55667788));

        Assert.True(turn.Player.Executed);
        Assert.True(turn.Player.Hit);
        Assert.NotNull(turn.Player.Damage);
        Assert.NotNull(turn.Player.SecondaryEffects);
        Assert.Single(turn.Player.SecondaryEffects!);
        Assert.Equal((byte)24, battle.PlayerPp[MoveId.Ember]);
        Assert.True(turn.OpponentHp < opponent.CalculateStats().Hp);
    }

    [Fact]
    public void OpponentSecondaryEffectTargetsPlayerThroughTheSameTurnPath()
    {
        var player = new PersistentPokemon(SpeciesId.Mudkip, 50, ExperienceTables.MediumSlow(50), NatureId.Hardy, IndividualValues.Max, new(0, 0, 0, 0, 0, 0), 67);
        var opponent = new PersistentPokemon(SpeciesId.Zigzagoon, 50, ExperienceTables.MediumFast(50), NatureId.Hardy, IndividualValues.Max, new(0, 0, 0, 0, 0, 0), 53);
        var applied = false;

        for (uint seed = 0; seed < 256 && !applied; seed++)
        {
            var battle = new BattleState(player, opponent, [MoveId.Tackle], [MoveId.ThunderPunch]);
            var turn = battle.ResolveTurn(MoveId.Tackle, new Sfc32Random(seed));
            applied = turn.Opponent.SecondaryEffects?.Any(x => x.Applied) == true;
            if (applied)
                Assert.Equal(PrimaryStatusCondition.Paralysis, battle.PlayerStatus.Condition);
        }

        Assert.True(applied);
    }

    [Fact]
    public void SecondaryChanceRollMatchesSourceWeightedPercentageContract()
    {
        var random = new Sfc32Random(0);
        Assert.Equal((byte)22, SecondaryEffectRules.RollPercent(ref random));
        Assert.Equal((byte)58, SecondaryEffectRules.RollPercent(ref random));
        Assert.Equal((byte)92, SecondaryEffectRules.RollPercent(ref random));
        Assert.True(SecondaryEffectRules.ChancePasses(0, ref random, out var guaranteedRoll));
        Assert.Equal((byte)0, guaranteedRoll);
    }
}
