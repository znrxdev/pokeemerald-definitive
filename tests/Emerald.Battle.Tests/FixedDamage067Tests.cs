using Emerald.Core;
namespace Emerald.Battle.Tests;

public sealed class FixedDamage067Tests
{
    private static PersistentPokemon Mon(SpeciesId species, byte level)
        =>new(species,level,ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,level),NatureId.Hardy,IndividualValues.Max,new(),0);
    [Fact]
    public void FixedDamageIgnoresCombatModifiersAndPreservesRandomState()
    {
        var move=MoveCatalog.Get(MoveId.SonicBoom);
        // Source DoFixedDamageMoveCalc returns 20 before critical, stat,
        // random damage, STAB, resistance and burn modifiers.
        foreach(ushort level in new ushort[]{1,50,100})
        foreach(double factor in new double[]{0.25,0.5,1,2,4})
        {
            var rng=new Sfc32Random(67);var before=rng.State;
            var result=DamageCalculator.CalculateRaw(level,1,999,move,true,true,factor,rng,burned:true);
            Assert.Equal(20u,result.Damage);Assert.False(result.IsCritical);
            Assert.Equal(1d,result.TypeMultiplier);Assert.Equal(before,result.RandomState);
        }
    }
    [Fact]
    public void ImmunityPrecedesFixedDamageWithoutConsumingDamageRandomness()
    {
        var rng=new Sfc32Random(67);
        double factor=TypeEffectiveness.Multiplier(PokemonType.Normal,[PokemonType.Ghost]);
        var result=DamageCalculator.CalculateRaw(50,100,100,MoveCatalog.Get(MoveId.SonicBoom),true,true,factor,rng);
        Assert.Equal(0u,result.Damage);Assert.False(result.IsCritical);Assert.Equal(rng.State,result.RandomState);
    }
    [Fact]
    public void ProductionMoveConsumesAccuracyButNoCriticalOrDamageRoll()
    {
        var battle=new BattleState(Mon(SpeciesId.Voltorb,50),Mon(SpeciesId.Nosepass,50),[MoveId.SonicBoom],deferVictoryRewards:true);
        var rng=new Sfc32Random(67);var expected=rng;expected.Next16();
        var damage=battle.UseMove(MoveId.SonicBoom,rng);
        Assert.Equal(20u,damage.Damage);Assert.Equal(expected.State,damage.RandomState);
        Assert.Equal(19,battle.PlayerPp[MoveId.SonicBoom]);
        Assert.Equal(battle.Opponent.CalculateStats().Hp-20,battle.OpponentHp);
    }
    [Fact]
    public void OpponentUsesTheSameFixedDamageHandler()
    {
        var battle=new BattleState(Mon(SpeciesId.Mudkip,50),Mon(SpeciesId.Voltorb,50),[MoveId.Growl],[MoveId.SonicBoom],deferVictoryRewards:true);
        var rng=new Sfc32Random(67);var result=battle.ResolveTurn(MoveId.Growl,ref rng,MoveId.SonicBoom);
        Assert.Equal(20u,result.Opponent.Damage!.Value.Damage);
        Assert.Null(result.Opponent.Critical);Assert.Equal(19,battle.OpponentPp[MoveId.SonicBoom]);
    }
    [Fact]
    public void MissSpendsPpAndAccuracyRollButDoesNotDamage()
    {
        for(uint seed=0;seed<100;seed++)
        {
            var battle=new BattleState(Mon(SpeciesId.Voltorb,50),Mon(SpeciesId.Nosepass,50),[MoveId.SonicBoom],deferVictoryRewards:true);
            var rng=new Sfc32Random(seed);var expected=rng;expected.Next16();
            var damage=battle.UseMove(MoveId.SonicBoom,rng);
            if(damage.Damage!=0)continue;
            Assert.Equal(battle.Opponent.CalculateStats().Hp,battle.OpponentHp);
            Assert.Equal(19,battle.PlayerPp[MoveId.SonicBoom]);return;
        }
        throw new Exception("No miss in the bounded seed range.");
    }

    [Theory]
    [InlineData(MoveId.DragonRage, SpeciesId.Nosepass, 40)]
    [InlineData(MoveId.NightShade, SpeciesId.Nosepass, 43)]
    [InlineData(MoveId.SeismicToss, SpeciesId.Nosepass, 43)]
    [InlineData(MoveId.NightShade, SpeciesId.Zigzagoon, 0)]
    [InlineData(MoveId.SeismicToss, SpeciesId.Duskull, 0)]
    public void ConstantAndLevelMovesOnlyUseTypeToDetermineImmunity(MoveId move, SpeciesId species, uint expected)
    {
        var battle = new BattleState(Mon(SpeciesId.Mudkip, 43), Mon(species, 55), [move], [MoveId.Harden]);
        battle.PlayerStages[Stat.Attack] = 0;
        battle.OpponentStages[Stat.Defense] = 12;
        battle.PlayerStatus.Restore(new(PrimaryStatusCondition.Burn));
        var random = new Sfc32Random(41);
        var hit = battle.UseMove(move, random);

        Assert.Equal(expected, hit.Damage);
        Assert.Equal(random.State, hit.RandomState);
        Assert.False(hit.IsCritical);
        Assert.Equal(expected == 0 ? 0d : 1d, hit.TypeMultiplier);
    }

    [Theory]
    [InlineData(MoveId.SuperFang, 53, 26)]
    [InlineData(MoveId.NaturesMadness, 53, 26)]
    [InlineData(MoveId.Ruination, 53, 26)]
    [InlineData(MoveId.SuperFang, 1, 1)]
    public void HalfHpMovesUseTheCurrentHpAndCanFinishAnOpponentAtOne(MoveId move, ushort hp, ushort expected)
    {
        var user = Mon(SpeciesId.Mudkip, 30) with { AbilityId = 99 };
        var target = Mon(SpeciesId.Nosepass, 55);
        var battle = new BattleState(user, target, [move], [MoveId.Harden], deferVictoryRewards: true);
        battle.SwitchOpponent(Member(2, target, MoveId.Harden) with { CurrentHp = hp });
        var random = new Sfc32Random(41);
        var hit = battle.UseMove(move, random);

        Assert.Equal((uint)expected, hit.Damage);
        Assert.Equal(hp - expected, battle.OpponentHp);
        if (hp == expected) random.Next16();
        Assert.Equal(random.State, hit.RandomState);
    }

    [Fact]
    public void PsywaveConsumesItsSingleSourceDrawInsteadOfCriticalOrNormalVariance()
    {
        var user = Mon(SpeciesId.Ralts, 42);
        var target = Mon(SpeciesId.Nosepass, 55);
        var battle = new BattleState(user, target, [MoveId.Psywave], [MoveId.Harden]);
        var random = new Sfc32Random(41);
        var expected = random;
        uint amount = (uint)(42 * (50 + expected.Next16() % 101) / 100);

        var hit = battle.UseMove(MoveId.Psywave, random);
        Assert.Equal(amount, hit.Damage);
        Assert.Equal(expected.State, hit.RandomState);
        Assert.False(hit.IsCritical);
        var preview = DamageCalculator.Calculate(new(user, target, MoveId.Psywave, Randomize: false), random);
        Assert.Equal(63u, preview.Damage);
        Assert.Equal(random.State, preview.RandomState);
    }

    [Theory]
    [InlineData(17, 55, 38)]
    [InlineData(55, 55, 0)]
    [InlineData(56, 55, 0)]
    public void EndeavorUsesHpDifferenceAndFailsBeforeAccuracyWhenTheTargetAlreadyHasLessHp(
        ushort userHp, ushort targetHp, uint expectedDamage)
    {
        var user = Mon(SpeciesId.Mudkip, 45);
        var target = Mon(SpeciesId.Nosepass, 50);
        var battle = new BattleState(user, target, [MoveId.Endeavor], [MoveId.Harden]);
        battle.SwitchPlayer(Member(1, user, MoveId.Endeavor) with { CurrentHp = userHp });
        battle.SwitchOpponent(Member(2, target, MoveId.Harden) with { CurrentHp = targetHp });
        if (expectedDamage == 0) battle.PlayerAccuracyStages[AccuracyStat.Accuracy] = 0;
        var random = new Sfc32Random(41);
        var expectedRandom = random;
        ActionOrderResolver.DrawTieIndex(ref expectedRandom);
        // Both turn-order ability checks draw even when neither can activate.
        expectedRandom.Next16();
        expectedRandom.Next16();
        ActionOrderResolver.DrawTieIndex(ref expectedRandom);
        var action = battle.ResolveTurn(MoveId.Endeavor, ref random, MoveId.Harden).Player;

        Assert.Equal(expectedDamage == 0, action.FailedHpRequirement);
        Assert.Equal(expectedDamage, action.Damage?.Damage ?? 0);
        Assert.Equal(targetHp - expectedDamage, (uint)battle.OpponentHp);
        Assert.Equal(expectedRandom.State, random.State);
        Assert.Equal(4, battle.PlayerPp[MoveId.Endeavor]);
    }

    [Fact]
    public void BasicTrainerRecognizesThatFixedDamageCanFaintAWeakenedTarget()
    {
        var target = Mon(SpeciesId.Nosepass, 55);
        var trainer = Mon(SpeciesId.Ralts, 42);
        var battle = new BattleState(target, trainer, [MoveId.Harden], [MoveId.Tackle, MoveId.SeismicToss]);
        battle.SwitchPlayer(Member(1, target, MoveId.Harden) with { CurrentHp = 35 });
        battle.OpponentStages[Stat.Attack] = 0;
        battle.OpponentStatus.Restore(new(PrimaryStatusCondition.Burn));

        var decision = new SourceBackedTrainerActionPolicy().Decide(battle);
        Assert.Equal(MoveId.SeismicToss, decision.Move);
        Assert.True(decision.CanFaint);
    }

    [Fact]
    public void DoublesFixedDamageUsesTheSelectedTargetAndSturdy()
    {
        var battle = new BattleState([
            Member(1, Mon(SpeciesId.Mudkip, 43), MoveId.SeismicToss),
            Member(2, Mon(SpeciesId.Nosepass, 45), MoveId.Harden),
            Member(3, Mon(SpeciesId.Ralts, 45), MoveId.Harden),
            Member(4, Mon(SpeciesId.Nosepass, 5) with { AbilityId = 5 }, MoveId.Harden),
        ]);
        var random = new Sfc32Random(41);
        var turn = battle.ResolveDoublesTurn([
            new(0, MoveId.SeismicToss, 3), new(1, MoveId.Harden, 1),
            new(2, MoveId.Harden, 2), new(3, MoveId.Harden, 3),
        ], ref random);
        var action = turn.Actions.Single(result => result.Actor == 0).Result;

        Assert.Null(action.Critical);
        Assert.False(action.Damage!.Value.IsCritical);
        Assert.NotNull(action.Survival);
        Assert.Equal(1, turn.Participants[3].Member.CurrentHp);
        Assert.Equal(battle.Opponent.CalculateStats().Hp, turn.Participants[1].Member.CurrentHp);
    }

    private static PartyPokemon Member(uint identity, PersistentPokemon species, MoveId move)
    {
        byte pp = MoveCatalog.Get(move).Pp;
        return PartyPokemon.Create(identity, species, [new((int)move, pp, pp)]);
    }
}
