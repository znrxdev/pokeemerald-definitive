using Emerald.Core;
namespace Emerald.Battle.Tests;
public sealed class WeightPower067Tests
{
    [Theory][InlineData(99,20)][InlineData(100,40)][InlineData(249,40)][InlineData(250,60)][InlineData(499,60)][InlineData(500,80)][InlineData(999,80)][InlineData(1000,100)][InlineData(1999,100)][InlineData(2000,120)]
    public void ThresholdsUseExclusiveUpperBoundInHectograms(uint weight,ushort power)
    {Assert.Equal(power,SourceWeightPower067.Power(MoveId.LowKick,50,weight));Assert.Equal(power,SourceWeightPower067.Power(MoveId.GrassKnot,50,weight));}
    [Theory][InlineData(199,100,40)][InlineData(200,100,60)][InlineData(300,100,80)][InlineData(400,100,100)][InlineData(500,100,120)][InlineData(600,100,120)][InlineData(1,0,40)]
    public void RatiosUseIntegerDivisionAndCap(uint attacker,uint target,ushort power)
    {Assert.Equal(power,SourceWeightPower067.Power(MoveId.HeavySlam,attacker,target));Assert.Equal(power,SourceWeightPower067.Power(MoveId.HeatCrash,attacker,target));}
    [Theory][InlineData(0,50)][InlineData(134,100)][InlineData(135,25)]
    public void SourceWeightsApplyReviewedAbilityBeforePowerThreshold(ushort ability,uint expected)
    {Assert.Equal(expected,SourceWeightPower067.EffectiveWeight(SpeciesId.Treecko,ability));}
    [Theory][InlineData(SpeciesId.Slugma,90)][InlineData(SpeciesId.Nosepass,80)]
    public void VariableIntrinsicPowerPrecedesTechnician(SpeciesId target,ushort expected)
    {var move=MoveCatalog.Get(MoveId.GrassKnot) with{Power=SourceWeightPower067.Power(MoveId.GrassKnot,50,SourceWeightPower067.EffectiveWeight(target,0))};Assert.Equal(expected,SourcePowerRules067.Apply(move,101).Power);}
    [Fact] public void UnsupportedWeightContextPreservesRandomAndPp()
    {PersistentPokemon Mon(SpeciesId s,ushort a)=>new(s,30,ExperienceTables.For(SpeciesCatalog.Get(s).GrowthRate,30),NatureId.Hardy,IndividualValues.Max,new(),a);var state=new BattleState(Mon(SpeciesId.Treecko,256),Mon(SpeciesId.Mudkip,0),[MoveId.LowKick],[MoveId.Withdraw]);var r=new Sfc32Random(1);var before=r.Capture();Assert.Throws<NotSupportedException>(()=>state.ResolveTurn(MoveId.LowKick,ref r,MoveId.Withdraw));Assert.Equal(before,r.Capture());Assert.Equal(20,state.PlayerPp[MoveId.LowKick]);}
}
