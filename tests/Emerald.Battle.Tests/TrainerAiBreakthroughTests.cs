using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle.Tests;
public sealed class TrainerAiBreakthroughTests
{
 private static PersistentPokemon Mon(ushort ability=0)=>new(SpeciesId.Mudkip,30,ExperienceTables.For(GrowthRate.MediumSlow,30),NatureId.Hardy,IndividualValues.Max,new(),ability);
 [Theory][InlineData(0,MoveId.ConfuseRay)][InlineData(20,MoveId.Withdraw)]
 public void OwnTempoChangesChoiceWithoutMutatingLiveState(ushort ability,MoveId expected)
 {
  var b=new BattleState(Mon(ability),Mon(),[MoveId.Tackle],[MoveId.ConfuseRay,MoveId.Withdraw]);var before=JsonSerializer.Serialize(b.ParticipantSnapshots());
  var d=new SourceBackedTrainerActionPolicy(TrainerAiFlags.CheckBadMove).Decide(b);Assert.Equal(expected,d.Move);
  Assert.Equal(ability==20?-10:0,d.CandidateScores[MoveId.ConfuseRay]);Assert.Equal(before,JsonSerializer.Serialize(b.ParticipantSnapshots()));
 }
 [Fact]public void UsedFocusAndStatCapsLoseToAnAvailableStatusOption()
 {
  var b=new BattleState(Mon(),Mon(),[MoveId.Tackle],[MoveId.FocusEnergy,MoveId.Withdraw,MoveId.Growl]);
  b.OpponentVolatile.TryApplyFocusEnergy();b.OpponentStages[Stat.Defense]=12;
  var d=new SourceBackedTrainerActionPolicy(TrainerAiFlags.CheckBadMove).Decide(b);
  Assert.Equal(MoveId.Growl,d.Move);Assert.Equal(-10,d.CandidateScores[MoveId.FocusEnergy]);Assert.Equal(-10,d.CandidateScores[MoveId.Withdraw]);
 }
 [Fact]public void PoisonAndFullHpRecoveryFailureAreScoredWithoutDrawing()
 {
  var b=new BattleState(Mon(),Mon(),[MoveId.Tackle],[MoveId.Toxic,MoveId.Recover,MoveId.Withdraw]);b.PlayerStatus.Restore(new(PrimaryStatusCondition.Poison));
  var d=new SourceBackedTrainerActionPolicy(TrainerAiFlags.CheckBadMove).Decide(b);Assert.Equal(MoveId.Withdraw,d.Move);
  Assert.Equal(-10,d.CandidateScores[MoveId.Toxic]);Assert.Equal(-10,d.CandidateScores[MoveId.Recover]);
 }
 [Theory][InlineData(0,MoveId.Withdraw)][InlineData(32767,MoveId.Withdraw)][InlineData(32768,MoveId.Harden)][InlineData(65535,MoveId.Harden)]
 public void EditionBestTieUsesUniformHighHalfAndExactlyOneDraw(ushort sample,MoveId expected)
 {
  var b=new BattleState(Mon(),Mon(),[MoveId.Tackle],[MoveId.Withdraw,MoveId.Harden]);var r=new Sfc32Random(0);r.Restore(new Sfc32State((uint)sample<<16,0,0,0,1));
  var d=new SourceBackedTrainerActionPolicy(TrainerAiFlags.CheckBadMove,true).SelectWithOwnedRandom(b,ref r);
  Assert.Equal(expected,d.Move);Assert.Equal(new Sfc32State(0,0,(uint)sample<<16,1,1),r.Capture());
 }
 [Fact]public void SingleBestStillDrawsAndLegacyPreviewDoesNotChangeItsContract()
 {
  var b=new BattleState(Mon(),Mon(),[MoveId.Tackle],[MoveId.Tackle]);var policy=new SourceBackedTrainerActionPolicy(TrainerAiFlags.CheckBadMove,true);var r=new Sfc32Random(0);var before=r.Capture();
  Assert.Equal(MoveId.Tackle,policy.Decide(b).Move);Assert.Equal(before,r.Capture());policy.SelectWithOwnedRandom(b,ref r);Assert.Equal(before.Counter+1,r.Capture().Counter);
 }
 [Fact]public void InvalidPlayerCommandDoesNotSpendTheTentativeAiChoiceDraw()
 {
  var party=new PartyState([PartyPokemon.Create(1,Mon(),[new((int)MoveId.Tackle,35,35)])]);party.SelectActive(0);
  var team=SourceTrainerRick067.GenerateFromVerifiedLocalState(new Sfc32Random(1).Capture());var session=new TrainerBattleSession(party,team,new SourceBackedTrainerActionPolicy(TrainerAiFlags.CheckBadMove,true));
  var r=new Sfc32Random(4);session.PrepareEntryEvents109(ref r);var before=r.Capture();
  Assert.Throws<InvalidOperationException>(()=>session.ResolveTurn(MoveId.Ember,ref r));Assert.Equal(before,r.Capture());Assert.Null(session.LastTrainerDecision);
 }
}
