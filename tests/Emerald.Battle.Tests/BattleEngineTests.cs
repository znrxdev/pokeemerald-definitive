using Emerald.Battle;
using Emerald.Core;

namespace Emerald.Battle.Tests;

public sealed class BattleEngineTests
{
    private static PersistentPokemon Torchic(byte level = 10) => new(SpeciesId.Torchic, level, ExperienceTables.MediumSlow(level), NatureId.Hardy, IndividualValues.Max, new(0, 0, 0, 0, 0, 0), 66);
    private static PersistentPokemon Mudkip(byte level = 5) => new(SpeciesId.Mudkip, level, ExperienceTables.MediumSlow(level), NatureId.Hardy, IndividualValues.Max, new(0, 0, 0, 0, 0, 0), 67);

    [Fact]
    public void WaterGunUsesSpecialAttackAndConsumesPp()
    {
        var battle = new BattleState(Mudkip(), new(SpeciesId.Treecko, 5, ExperienceTables.MediumSlow(5), NatureId.Hardy, IndividualValues.Max, new(0,0,0,0,0,0), 65), [MoveId.WaterGun]);
        var before = battle.OpponentHp; var result = battle.UseMove(MoveId.WaterGun, new Sfc32Random(0x12345678));
        Assert.True(result.Damage > 0); Assert.True(battle.OpponentHp < before); Assert.Equal((byte)24, battle.PlayerPp[MoveId.WaterGun]);
    }

    [Fact]
    public void UnavailableMoveIsRejected()
    {
        var attacker = new PersistentPokemon(SpeciesId.Mudkip, 20, ExperienceTables.MediumSlow(20), NatureId.Hardy, IndividualValues.Max, new(0,0,0,0,0,0), 67);
        var defender = new PersistentPokemon(SpeciesId.Torchic, 5, ExperienceTables.MediumSlow(5), NatureId.Hardy, IndividualValues.Max, new(0,0,0,0,0,0), 66);
        var battle = new BattleState(attacker, defender, [MoveId.WaterGun]);
        Assert.Throws<InvalidOperationException>(() => battle.UseMove(MoveId.ShadowBall));
    }

    [Fact]
    public void BattleTransitionsToWonWhenHpReachesZero()
    {
        var battle = new BattleState(Torchic(100), new(SpeciesId.Treecko, 1, ExperienceTables.MediumSlow(1), NatureId.Hardy, new(0,0,0,0,0,0), new(0,0,0,0,0,0), 65), [MoveId.Scratch]);
        battle.UseMove(MoveId.Scratch, new Sfc32Random(1));
        Assert.Equal(BattleStatus.Won, battle.Status);
    }

    [Fact]
    public void DeferredVictoryRewardIsIdempotentForTheCurrentOpponent()
    {
        var battle = new BattleState(Torchic(100),
            new(SpeciesId.Treecko, 1, ExperienceTables.MediumSlow(1), NatureId.Hardy,
                new(0, 0, 0, 0, 0, 0), new(0, 0, 0, 0, 0, 0), 65),
            [MoveId.Scratch], deferVictoryRewards: true);

        battle.UseMove(MoveId.Scratch, new Sfc32Random(1));
        Assert.Equal(BattleStatus.Won, battle.Status);
        battle.FinalizeDeferredVictory();
        var experience = battle.ExperienceGained;
        battle.FinalizeDeferredVictory();

        Assert.True(battle.CurrentOpponentRewarded);
        Assert.Equal(experience, battle.ExperienceGained);
        Assert.Throws<InvalidOperationException>(() => battle.AwardExperience(1));
    }

    [Fact]
    public void ShadowBallUsesSpecialDefenseAndTypeSetMultipliesInOrder()
    {
        var ghost = new PersistentPokemon(SpeciesId.Treecko, 20, ExperienceTables.MediumSlow(20), NatureId.Hardy, IndividualValues.Max, new(0,0,0,0,0,0), 65);
        var target = new PersistentPokemon(SpeciesId.Mudkip, 20, ExperienceTables.MediumSlow(20), NatureId.Hardy, IndividualValues.Max, new(0,0,0,0,0,0), 67);
        var result = DamageCalculator.Calculate(new(ghost, target, MoveId.ShadowBall, Randomize: false));
        Assert.Equal(1.0, result.TypeMultiplier);
        Assert.True(result.Damage > 0);
        Assert.Equal(1.0, TypeEffectiveness.Multiplier(PokemonType.Water, new TypeEffectiveness.TypeSet(PokemonType.Fire, PokemonType.Grass)));
    }

    [Fact]
    public void AccuracyStagesAndWildTurnConsumeDeterministicRandomAndPp()
    {
        Assert.Equal((byte)100, AccuracyCalculator.Effective(100));
        Assert.Equal((byte)75, AccuracyCalculator.Effective(100, evasionStage: 1));
        var player = new PersistentPokemon(SpeciesId.Mudkip, 5, ExperienceTables.MediumSlow(5), NatureId.Hardy, IndividualValues.Max, new(0,0,0,0,0,0), 67);
        var wild = new PersistentPokemon(SpeciesId.Zigzagoon, 5, ExperienceTables.MediumFast(5), NatureId.Hardy, IndividualValues.Max, new(0,0,0,0,0,0), 53);
        var battle = new BattleState(player, wild, [MoveId.WaterGun], [MoveId.Tackle]);
        var result = battle.ResolveTurn(MoveId.WaterGun, new Sfc32Random(0x12345678));
        Assert.Equal(MoveId.WaterGun, result.Player.Move);
        Assert.Equal(MoveId.Tackle, result.Opponent.Move);
        Assert.Equal((byte)24, battle.PlayerPp[MoveId.WaterGun]);
        Assert.Equal((byte)34, battle.OpponentPp[MoveId.Tackle]);
        Assert.True(result.OpponentHp < wild.CalculateStats().Hp);
    }

    [Fact]
    public void MudSlapAppliesSourceAccuracyStageEffectAfterRealDamage()
    {
        var player = new PersistentPokemon(SpeciesId.Mudkip, 10, ExperienceTables.MediumSlow(10), NatureId.Hardy, IndividualValues.Max, new(0, 0, 0, 0, 0, 0), 67);
        var opponent = new PersistentPokemon(SpeciesId.Zigzagoon, 50, ExperienceTables.MediumFast(50), NatureId.Hardy, IndividualValues.Max, new(0, 0, 0, 0, 0, 0), 53);
        var battle = new BattleState(player, opponent, [MoveId.MudSlap]);
        var before = battle.OpponentHp;

        var damage = battle.UseMove(MoveId.MudSlap, new Sfc32Random(0xCAFEBABEu));

        Assert.True(damage.Damage > 0);
        Assert.True(battle.OpponentHp < before);
        Assert.Equal(MoveCategory.Special, MoveCatalog.Get(MoveId.MudSlap).Category);
        Assert.Equal((byte)5, battle.OpponentAccuracyStages[AccuracyStat.Accuracy]);
        var effect = Assert.Single(battle.LastSecondaryEffects);
        Assert.Equal(SecondaryEffectKind.StatGroup, effect.Kind);
        Assert.True(effect.Applied);
        var change=Assert.Single(effect.Changes!);Assert.Equal(AccuracyStat.Accuracy,change.Accuracy);
        Assert.Equal((sbyte)-1, change.Delta);
        Assert.Equal((byte)5, change.After);
        Assert.Equal((byte)9, battle.PlayerPp[MoveId.MudSlap]);
    }

    [Fact]
    public void WaterfallFlinchPreventsLaterActionAndExpiresAtTurnEnd()
    {
        var player = new PersistentPokemon(SpeciesId.Treecko, 50, ExperienceTables.MediumSlow(50), NatureId.Hardy, IndividualValues.Max, new(0, 0, 0, 0, 0, 0), 65);
        var opponent = new PersistentPokemon(SpeciesId.Treecko, 50, ExperienceTables.MediumSlow(50), NatureId.Hardy, IndividualValues.Max, new(0, 0, 0, 0, 0, 0), 65);
        var foundPass = false;
        var foundMiss = false;

        for (uint seed = 0; seed < 512 && (!foundPass || !foundMiss); seed++)
        {
            var battle = new BattleState(player, opponent, [MoveId.Waterfall], [MoveId.Tackle]);
            var turn = battle.ResolveTurn(MoveId.Waterfall, new Sfc32Random(seed));
            var effect = Assert.Single(turn.Player.SecondaryEffects!);
            foundPass |= effect.Applied;
            foundMiss |= effect.Failure == SecondaryEffectFailure.ChanceMiss;
            if (effect.Applied)
            {
                Assert.True(turn.Player.Executed);
                Assert.False(turn.Opponent.Executed);
                Assert.True(turn.Opponent.PreventedByFlinch);
                Assert.Equal(SecondaryEffectKind.Flinch, effect.Kind);
                Assert.Equal((byte)20, effect.Chance);
                Assert.False(battle.OpponentVolatile.Flinched);
            }
        }

        Assert.True(foundPass);
        Assert.True(foundMiss);
    }

    [Fact]
    public void MudSlapChangesIntegratedOpponentAccuracyStageForFollowingTurn()
    {
        var player = new PersistentPokemon(SpeciesId.Treecko, 50, ExperienceTables.MediumSlow(50), NatureId.Hardy, IndividualValues.Max, new(0, 0, 0, 0, 0, 0), 65);
        var opponent = new PersistentPokemon(SpeciesId.Zigzagoon, 20, ExperienceTables.MediumFast(20), NatureId.Hardy, IndividualValues.Max, new(0, 0, 0, 0, 0, 0), 53);
        var battle = new BattleState(player, opponent, [MoveId.MudSlap], [MoveId.Tackle]);
        var turn = battle.ResolveTurn(MoveId.MudSlap, new Sfc32Random(0x1234u));

        Assert.True(turn.Player.Executed);
        Assert.Equal((byte)5, battle.OpponentAccuracyStages[AccuracyStat.Accuracy]);
        Assert.Equal((byte)75, turn.Opponent.Accuracy!.Value.EffectiveAccuracy);
    }

    [Fact]
    public void ExpansionStatStageRatiosMatchSourceTable()
    {
        Assert.Equal((ushort)40, BattleStages.Apply(100, BattleStages.Clamp(3)));
        Assert.Equal((ushort)66, BattleStages.Apply(100, BattleStages.Clamp(5)));
        Assert.Equal((ushort)150, BattleStages.Apply(100, BattleStages.Clamp(7)));
        Assert.Equal((byte)0, BattleStages.Change(1, -2));
        Assert.Equal((byte)12, BattleStages.Change(11, 4));
    }

    [Fact]
    public void GrowlIsNonDamagingAndLowersOpponentAttackStage()
    {
        var battle = new BattleState(Mudkip(), new(SpeciesId.Zigzagoon, 5, ExperienceTables.MediumFast(5), NatureId.Hardy, IndividualValues.Max, new(0,0,0,0,0,0), 53), [MoveId.Growl], [MoveId.Tackle]);
        var result = battle.ResolveTurn(MoveId.Growl, new Sfc32Random(0x44));
        Assert.True(result.Player.Executed);
        Assert.Null(result.Player.Damage);
        Assert.Equal((byte)5, battle.OpponentStages[Stat.Attack]);
        Assert.Equal((byte)39, battle.PlayerPp[MoveId.Growl]);
    }

    [Fact]
    public void VictoryAwardsExpansionWildExperienceAndRecalculatesLevel()
    {
        var player = new PersistentPokemon(SpeciesId.Mudkip, 1, ExperienceTables.MediumSlow(1), NatureId.Hardy, IndividualValues.Max, new(0,0,0,0,0,0), 67);
        var battle = new BattleState(player, new(SpeciesId.Zigzagoon, 1, ExperienceTables.MediumFast(1), NatureId.Hardy, IndividualValues.Max, new(0,0,0,0,0,0), 53), [MoveId.Waterfall]);
        for (var i = 0; i < 5 && battle.Status == BattleStatus.AwaitingAction; i++) battle.UseMove(MoveId.Waterfall, new Sfc32Random((uint)i));
        Assert.Equal(BattleStatus.Won, battle.Status);
        Assert.Equal(8u, battle.ExperienceGained);
        Assert.Equal((byte)2, battle.Player.Level);
        Assert.True(battle.LevelUpOccurred);
        Assert.Equal(9u, battle.Player.Experience);
    }

    [Fact]
    public void LevelUpLearningAddsEligibleMovesInSourceOrder()
    {
        var session = new MoveLearningSession(5, 10, [MoveId.Tackle, MoveId.Growl],
            [new(6, MoveId.MudSlap), new(10, MoveId.WaterGun)]);
        Assert.Equal(MoveId.MudSlap, session.PendingMove);
        Assert.Equal(MoveLearningStatus.Pending, session.Resolve());
        Assert.Equal(MoveId.WaterGun, session.PendingMove);
        Assert.Equal(MoveLearningStatus.Completed, session.Resolve());
        Assert.Equal([MoveId.Tackle, MoveId.Growl, MoveId.MudSlap, MoveId.WaterGun], session.Moves);
    }

    [Fact]
    public void LevelUpLearningRequiresReplacementAndPreventsDuplicates()
    {
        var session = new MoveLearningSession(9, 10, [MoveId.Tackle, MoveId.Growl, MoveId.MudSlap, MoveId.WaterGun],
            [new(10, MoveId.WaterGun), new(10, MoveId.ShadowBall)]);
        Assert.Equal(MoveId.ShadowBall, session.PendingMove);
        Assert.Equal(MoveLearningStatus.NeedsReplacement, session.Resolve());
        Assert.Equal(MoveLearningStatus.Completed, session.Resolve(1));
        Assert.Equal(MoveId.ShadowBall, session.Moves[1]);
    }

    [Fact]
    public void LevelUpLearningCancellationContinuesToNextMove()
    {
        var session = new MoveLearningSession(5, 10, [MoveId.Tackle, MoveId.Growl], [new(6, MoveId.MudSlap), new(10, MoveId.WaterGun)]);
        Assert.Equal(MoveLearningStatus.Pending, session.CancelPendingMove());
        Assert.Equal(MoveId.WaterGun, session.PendingMove);
        Assert.Equal(MoveLearningStatus.Completed, session.Resolve());
        Assert.Equal(MoveLearningStatus.Completed, session.Status);
    }

    [Fact]
    public void VictoryConnectsExperienceLevelUpAndFreeSlotMoveLearning()
    {
        var player = new PersistentPokemon(SpeciesId.Mudkip, 5, ExperienceTables.MediumSlow(6) - 1, NatureId.Hardy, IndividualValues.Max, new(0,0,0,0,0,0), 67);
        var battle = new BattleState(player, new(SpeciesId.Zigzagoon, 1, ExperienceTables.MediumFast(1), NatureId.Hardy, IndividualValues.Max, new(0,0,0,0,0,0), 53), [MoveId.Tackle, MoveId.Growl, MoveId.Waterfall], [MoveId.Tackle],
            [new(6, MoveId.MudSlap), new(10, MoveId.WaterGun)]);
        battle.UseMove(MoveId.Waterfall, new Sfc32Random(1));
        Assert.Equal(BattleStatus.Won, battle.Status);
        Assert.True(battle.LevelUpOccurred);
        Assert.Equal(MoveLearningStatus.Completed, battle.MoveLearning!.Status);
        Assert.Contains(MoveId.MudSlap, battle.PlayerMoves);
        Assert.Equal((byte)10, battle.PlayerPp[MoveId.MudSlap]);
    }
}
