using Emerald.Core;
namespace Emerald.Battle.Tests;
public sealed class FocusEnergyBreakthroughTests
{
 private static PersistentPokemon Mon()=>new(SpeciesId.Mudkip,30,ExperienceTables.For(GrowthRate.MediumSlow,30),NatureId.Hardy,IndividualValues.Max,new(),0);
 [Fact]public void FocusEnergyConsumesPpWithoutAccuracyAndDuplicateDoesNotStack()
 {
  var b=new BattleState(Mon(),Mon(),[MoveId.FocusEnergy,MoveId.DoubleHit],[MoveId.Withdraw]);var r=new Sfc32Random(2);var before=r.State;
  var result=b.UseMove(MoveId.FocusEnergy,r);Assert.Equal(before,result.RandomState);Assert.True(b.PlayerVolatile.FocusEnergy);Assert.Equal((byte)29,b.PlayerPp[MoveId.FocusEnergy]);
  b.UseMove(MoveId.FocusEnergy,r);Assert.True(b.PlayerVolatile.FocusEnergy);Assert.Equal((byte)28,b.PlayerPp[MoveId.FocusEnergy]);
  Assert.Equal("Focus Energy failed",b.LastMessage);
 }
 [Theory][InlineData(0,false)][InlineData(32767,false)][InlineData(32768,true)][InlineData(65535,true)]
 public void FocusEnergyChangesConfiguredStageToTwoWithOneWeightedDraw(ushort sample,bool expected)
 {
  var r=new Sfc32Random(0);r.Restore(new Sfc32State((uint)sample<<16,0,0,0,1));
  var result=CriticalHitResolver.RollMove(MoveId.Tackle,Mon(),Mon(),false,new(),ref r,true);
  Assert.Equal(2,result.Stage);Assert.Equal(2,result.Denominator);Assert.Equal(expected,result.IsCritical);
  Assert.Equal(new Sfc32State(0,0,(uint)sample<<16,1,1),r.Capture());
 }
 [Fact]public void SharedStrikePathReceivesFocusForEveryHitAndSwitchResetsIt()
 {
  var b=new BattleState(Mon(),Mon(),[MoveId.FocusEnergy,MoveId.DoubleHit],[MoveId.Withdraw],deferVictoryRewards:true);
  b.UseMove(MoveId.FocusEnergy);var r=new Sfc32Random(12);var t=b.ResolveTurn(MoveId.DoubleHit,ref r,MoveId.Withdraw);
  Assert.All(t.Player.FixedStrikes!.Strikes,h=>Assert.Equal(2,h.Result.Critical!.Value.Stage));
  b.SwitchPlayer(PartyPokemon.Create(7,Mon(),[new((int)MoveId.FocusEnergy,30,30)]));Assert.False(b.PlayerVolatile.FocusEnergy);
 }
 [Fact]public void ArmorAndTutorialStillSuppressCriticalsWithoutDrawing()
 {
  foreach(var armor in new[]{false,true})
  {var r=new Sfc32Random(4);var before=r.Capture();var hit=CriticalHitResolver.Roll(new(FocusEnergy:true,Armor:armor,SuppressedByBattle:!armor),ref r);Assert.False(hit.IsCritical);Assert.Equal(before,r.Capture());}
 }
}
