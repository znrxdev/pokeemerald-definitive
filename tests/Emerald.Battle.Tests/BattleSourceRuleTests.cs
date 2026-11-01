using Emerald.Core;
using Emerald.Battle;
namespace Emerald.Battle.Tests;
public sealed class BattleSourceRuleTests
{
 [Theory][InlineData(PokemonType.Electric,PokemonType.Ground,0d)][InlineData(PokemonType.Normal,PokemonType.Ghost,0d)][InlineData(PokemonType.Water,PokemonType.Fire,2d)][InlineData(PokemonType.Fire,PokemonType.Water,.5d)]
 public void Contract042BaseFactors(PokemonType attack,PokemonType defender,double expected){Assert.Equal(expected,TypeEffectiveness.Multiplier(attack,defender));}
 [Fact] public void Contract042DualComposition(){Assert.Equal(4d,TypeEffectiveness.Multiplier(PokemonType.Fire,new[]{PokemonType.Grass,PokemonType.Steel}));Assert.Equal(.25d,TypeEffectiveness.Multiplier(PokemonType.Fire,new[]{PokemonType.Water,PokemonType.Dragon}));}
 [Fact] public void RepeatedMonotypeCountsOnce(){Assert.Equal(2d,TypeEffectiveness.Multiplier(PokemonType.Fire,new[]{PokemonType.Grass,PokemonType.Grass}));}
 [Fact] public void SourceNoneMysteryAndStellarArePresent(){Assert.Equal(1d,TypeEffectiveness.Multiplier(PokemonType.None,PokemonType.Stellar));Assert.Equal(1d,TypeEffectiveness.Multiplier(PokemonType.Mystery,PokemonType.Normal));}
 [Fact] public void CriticalUsesConfiguredGen9HalfDown(){Assert.Equal(28u,BattleSourceRules.ApplyConfiguredCritical(19,true));Assert.Equal(30u,BattleSourceRules.ApplyConfiguredCritical(20,true));Assert.Equal(19u,BattleSourceRules.ApplyConfiguredCritical(19,false));}
 [Fact] public void RawDamageHandlesFourQuarterAndImmunity(){var move=new MoveData(MoveId.Tackle,"Contract",40,100,35,PokemonType.Normal,MoveCategory.Physical);uint Neutral(double type,bool crit=false)=>DamageCalculator.CalculateRaw(50,100,100,move,crit,false,type,randomize:false).Damage;Assert.Equal(19u,Neutral(1));Assert.Equal(76u,Neutral(4));Assert.Equal(4u,Neutral(.25));Assert.Equal(0u,Neutral(0,true));Assert.Equal(28u,Neutral(1,true));}
 [Fact] public void InvalidFactorsAndTypesFailClosed(){var move=new MoveData(MoveId.Tackle,"Contract",40,100,35,PokemonType.Normal,MoveCategory.Physical);Assert.Throws<NotSupportedException>(()=>DamageCalculator.CalculateRaw(50,100,100,move,false,false,3,randomize:false));Assert.Throws<KeyNotFoundException>(()=>TypeEffectiveness.Multiplier((PokemonType)255,PokemonType.Normal));}
 [Fact] public void RandomDamageRollFollowsSourceSubtractionDirection(){var rng=new Sfc32Random(42);var expected=rng;byte roll=(byte)(100-((16u*expected.Next16())>>16));var result=DamageCalculator.CalculateRaw(50,100,100,new(MoveId.Tackle,"Contract",40,100,35,PokemonType.Normal,MoveCategory.Physical),false,false,1,rng);Assert.Equal(roll,result.RollPercent);Assert.Equal(expected.State,result.RandomState);}
 [Fact] public void CriticalIgnoresNegativeAttackAndPositiveDefenseStages(){var attacker=new PersistentPokemon(SpeciesId.Mudkip,30,ExperienceTables.MediumSlow(30),NatureId.Hardy,IndividualValues.Max,new(0,0,0,0,0,0),0);var defender=attacker with{Species=SpeciesId.Zigzagoon};var input=new DamageInput(attacker,defender,MoveId.Tackle,Critical:true,Randomize:false);Assert.Equal(DamageCalculator.Calculate(input,6,6).Damage,DamageCalculator.Calculate(input,0,12).Damage);Assert.True(DamageCalculator.Calculate(input,12,0).Damage>DamageCalculator.Calculate(input,6,6).Damage);}
 [Theory][InlineData(MoveId.QuickAttack,1)][InlineData(MoveId.Tackle,0)][InlineData(MoveId.Detect,4)][InlineData(MoveId.Bide,1)]
 public void PriorityIsReadFromOriginalConfiguredDefinitions(MoveId move,int expected){Assert.Equal(expected,BattleSourceRules.Priority(move));}
}
