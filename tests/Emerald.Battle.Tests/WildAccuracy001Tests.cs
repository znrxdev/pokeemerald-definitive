using Emerald.Battle;using Emerald.Core;using Xunit;
namespace Emerald.Battle.Tests;
public sealed class WildAccuracy001Tests
{
 private static PersistentPokemon Mon(ushort ability=0)=>new(SpeciesId.Mudkip,30,ExperienceTables.For(GrowthRate.MediumSlow,30),NatureId.Hardy,IndividualValues.Max,new(),ability);
 private static PartyPokemon Member(uint id,ushort ability=0,ItemId? item=null,PersistentStatus status=default)=>PartyPokemon.Create(id,Mon(ability),[new((int)MoveId.Withdraw,40,40)],status,heldItem:item);
 [Theory][InlineData(PrimaryStatusCondition.Poison)][InlineData(PrimaryStatusCondition.ToxicPoison)]
 public void UnmodeledPechaEntryDoesNotCommitHpItemPpOrRng(PrimaryStatusCondition status)
 {
  var state=new BattleState(new[]{Member(1,item:ItemId.PechaBerry,status:new(status)),Member(2),Member(3),Member(4)});AssertAtomicEntryFailure(state);
 }
 [Fact]public void KlutzEvasionItemWithGasIsRejectedBeforeEntry()
 {
  var state=new BattleState(new[]{Member(1,103,ItemId.BrightPowder),Member(2,256),Member(3),Member(4)});AssertAtomicEntryFailure(state);
 }
 [Fact]public void PoisonSecondaryAgainstPechaIsRejectedBeforeTurnCommit()
 {
  var state=new BattleState(Mon(),Mon(),[MoveId.PoisonSting],[MoveId.Withdraw]);state.SwitchOpponent(Member(2,item:ItemId.PechaBerry));
  var rng=new Sfc32Random(12);var before=rng.Capture();string members=System.Text.Json.JsonSerializer.Serialize(state.ParticipantSnapshots());
  Assert.Throws<NotSupportedException>(()=>state.ResolveTurn(MoveId.PoisonSting,ref rng,MoveId.Withdraw));Assert.Equal(before,rng.Capture());Assert.Equal(members,System.Text.Json.JsonSerializer.Serialize(state.ParticipantSnapshots()));
 }
 private static void AssertAtomicEntryFailure(BattleState state)
 {
  var rng=new Sfc32Random(12);var before=rng.Capture();string members=System.Text.Json.JsonSerializer.Serialize(state.ParticipantSnapshots());
  Assert.Throws<NotSupportedException>(()=>state.ResolveEntryEvents067(ref rng));Assert.Equal(before,rng.Capture());Assert.Equal(members,System.Text.Json.JsonSerializer.Serialize(state.ParticipantSnapshots()));Assert.True(state.RequiresEntryEvents067);Assert.Null(state.LastEntryPhase067);
 }
 [Fact]public void SourceEvasionItemMultipliesAfterRawStageCalculationBeforeClamp()
 {
  Assert.Equal(90,AccuracyCalculator.Effective(100,targetAccuracyPercent:90));Assert.Equal(100,AccuracyCalculator.Effective(100,1,0,90));
  var r=new Sfc32Random(1);var before=r.Capture();var move=MoveCatalog.Get(MoveId.Tackle);var a=AccuracyCalculator.Roll(move,ref r,1,0,90);Assert.True(a.Hit);Assert.Equal(before,r.Capture());
  var b=AccuracyCalculator.Roll(move,ref r,0,0,90);Assert.Equal(90,b.EffectiveAccuracy);Assert.NotEqual(before,r.Capture());
 }
}
