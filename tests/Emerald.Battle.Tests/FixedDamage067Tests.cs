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
}
