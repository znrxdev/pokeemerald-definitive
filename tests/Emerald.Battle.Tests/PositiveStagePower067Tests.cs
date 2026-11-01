using Emerald.Core;
namespace Emerald.Battle.Tests;
public sealed class PositiveStagePower067Tests
{
    private static PersistentPokemon Mon()=>new(SpeciesId.Treecko,30,ExperienceTables.For(GrowthRate.MediumSlow,30),NatureId.Hardy,IndividualValues.Max,new(),0);
    private static DamageInput Input(MoveId move,byte user,byte target)=>new(Mon(),Mon(),move,Randomize:false,AttackerPositiveStages:user,DefenderPositiveCombatStages:target);
    [Theory][InlineData(0,20)][InlineData(1,40)][InlineData(2,60)][InlineData(3,80)][InlineData(42,860)]
    public void BothStoredRowsUseUserPositiveStages(byte count,ushort expected)
    {foreach(var move in new[]{MoveId.StoredPower,MoveId.PowerTrip})Assert.Equal(expected,SourceConditionalPower067.Intrinsic(MoveCatalog.Get(move),Input(move,count,42)).Power);}
    [Theory][InlineData(0,60)][InlineData(1,80)][InlineData(6,180)][InlineData(7,200)][InlineData(42,200)]
    public void PunishmentUsesTargetPositiveStagesAndCaps(byte count,ushort expected)
    {Assert.Equal(expected,SourceConditionalPower067.Intrinsic(MoveCatalog.Get(MoveId.Punishment),Input(MoveId.Punishment,42,count)).Power);}
    [Theory][InlineData(0,30)][InlineData(1,60)][InlineData(2,90)][InlineData(3,80)]
    public void CurrentIntrinsicPowerControlsTechnician(byte count,ushort expected)
    {foreach(var move in new[]{MoveId.StoredPower,MoveId.PowerTrip})Assert.Equal(expected,SourcePowerRules067.Apply(SourceConditionalPower067.Intrinsic(MoveCatalog.Get(move),Input(move,count,0)),101).Power);}
    [Fact]public void PositiveCountNeverCancelsGainsAgainstNegativeStages()
    {Assert.Equal(8,BattleStages.CountPositive([6,4,8,12]));Assert.Equal(11,BattleStages.CountPositive([6,4,8,12],[9,0]));}
    [Fact]public void PowerResolutionLeavesCatalogAndRngUntouched()
    {var random=new Sfc32Random(7);var before=random.Capture();_ = SourceConditionalPower067.Intrinsic(MoveCatalog.Get(MoveId.StoredPower),Input(MoveId.StoredPower,42,0));Assert.Equal(before,random.Capture());Assert.Equal(20,MoveCatalog.Get(MoveId.StoredPower).Power);Assert.Equal(60,MoveCatalog.Get(MoveId.Punishment).Power);}
    [Fact]public void UnreviewedAbilityRejectsBeforeCommit()
    {var state=new BattleState(Mon() with{AbilityId=109},Mon(),[MoveId.PowerTrip],[MoveId.Withdraw]);var random=new Sfc32Random(1);var before=random.Capture();Assert.Throws<NotSupportedException>(()=>state.ResolveTurn(MoveId.PowerTrip,ref random,MoveId.Withdraw));Assert.Equal(before,random.Capture());Assert.Equal(10,state.PlayerPp[MoveId.PowerTrip]);}
}
