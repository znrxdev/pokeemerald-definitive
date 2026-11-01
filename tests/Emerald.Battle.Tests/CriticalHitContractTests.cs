using Emerald.Core;
namespace Emerald.Battle.Tests;
public sealed class CriticalHitContractTests
{
 private static PersistentPokemon Mon(SpeciesId species,byte ability=0)=>new(species,30,ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,30),NatureId.Hardy,IndividualValues.Max,new(),ability);
 private static Sfc32Random Sample(ushort sample){Sfc32Random rng=default;rng.Restore(new Sfc32State((uint)sample<<16,0,0,0,7));return rng;}
 [Theory][InlineData(0,62806)][InlineData(1,57344)][InlineData(2,32768)][InlineData(3,0)][InlineData(4,0)]
 public void SourceWeightedBucketsUseUpperEndOfRandomRange(int stage,int firstCriticalSample)
 {
  if(firstCriticalSample>0){var low=Sample((ushort)(firstCriticalSample-1));Assert.False(CriticalHitResolver.Roll(new(MoveStage:stage),ref low).IsCritical);}
  var rng=Sample((ushort)firstCriticalSample);var expected=rng;expected.Next16();var result=CriticalHitResolver.Roll(new(MoveStage:stage),ref rng);
  Assert.True(result.IsCritical);Assert.Equal((ushort)firstCriticalSample,result.Sample);Assert.Equal(expected.Capture(),rng.Capture());Assert.Equal(rng.Capture(),result.After);
 }
 [Theory][InlineData(0,24)][InlineData(1,8)][InlineData(2,2)][InlineData(3,1)][InlineData(4,1)]
 public void Gen9OddsAreSourceSelected(int stage,int denominator)=>Assert.Equal(denominator,SourceCriticalRules.Denominator(stage));
 [Fact] public void AlwaysCriticalDoesNotDrawButStageThreeDoes()
 {var rng=new Sfc32Random(2,7);var before=rng.Capture();Assert.True(CriticalHitResolver.Roll(new(Always:true),ref rng).IsCritical);Assert.Equal(before,rng.Capture());var stage=CriticalHitResolver.Roll(new(MoveStage:3),ref rng);Assert.True(stage.IsCritical);Assert.NotEqual(before,rng.Capture());}
 [Theory][InlineData("armor")][InlineData("side")][InlineData("battle")][InlineData("self")]
 public void SuppressionOverridesAlwaysCriticalWithoutDrawing(string kind)
 {var rng=new Sfc32Random(2);var before=rng.Capture();var result=CriticalHitResolver.Roll(new(Always:true,Armor:kind=="armor",LuckyChant:kind=="side",SuppressedByBattle:kind=="battle",SelfInflicted:kind=="self"),ref rng);Assert.False(result.IsCritical);Assert.Equal(before,rng.Capture());Assert.Null(result.Sample);}
 [Fact] public void ConfiguredStageBonusesClampAtFour()
 {var rng=Sample(0);var result=CriticalHitResolver.Roll(new(MoveStage:1,FocusEnergy:true,SuperLuck:true,DragonCheer:true),ref rng);Assert.Equal(4,result.Stage);Assert.True(result.IsCritical);}
 [Fact] public void UnknownMoveOrNegativeStageCannotConsumeRandom()
 {var rng=new Sfc32Random(1);var before=rng.Capture();Assert.Throws<NotSupportedException>(()=>SourceCriticalRules.Move((MoveId)65535));Assert.Throws<ArgumentOutOfRangeException>(()=>CriticalHitResolver.Roll(new(BonusStages:-1),ref rng));Assert.Equal(before,rng.Capture());}
 [Fact] public void ActualTurnDrawsCriticalBeforeDamageOnCallerStream()
 {
  var battle=new BattleState(Mon(SpeciesId.Mudkip),Mon(SpeciesId.Zigzagoon),[MoveId.Tackle],[MoveId.Growl],deferVictoryRewards:true);var rng=new Sfc32Random(9,7);
  var turn=battle.ResolveTurn(MoveId.Tackle,ref rng,MoveId.Growl);var crit=Assert.IsType<CriticalHitResult>(turn.Player.Critical);var expected=default(Sfc32Random);expected.Restore(crit.After);expected.Next16();
  Assert.Equal(expected.State,turn.Player.Damage!.Value.RandomState);Assert.Equal(crit.IsCritical,turn.Player.Damage.Value.IsCritical);Assert.Equal((uint)7,crit.After.Stream);Assert.Equal(rng.State,turn.RandomState);Assert.Null(turn.Opponent.Critical);
 }
 [Fact] public void ActualTurnCanLandAutomaticCritical()
 {bool found=false;for(uint seed=0;seed<500&&!found;seed++){var battle=new BattleState(Mon(SpeciesId.Mudkip),Mon(SpeciesId.Zigzagoon),[MoveId.Tackle],[MoveId.Growl],deferVictoryRewards:true);var rng=new Sfc32Random(seed);var turn=battle.ResolveTurn(MoveId.Tackle,ref rng,MoveId.Growl);found=turn.Player.Damage?.IsCritical==true;}Assert.True(found);}
 [Fact] public void FirstBattleExplicitlySuppressesCriticalDraw()
 {var battle=new BattleState(Mon(SpeciesId.Mudkip),Mon(SpeciesId.Zigzagoon),[MoveId.WaterGun],[MoveId.Growl],criticalOptions:new(FirstBattle:true));var turn=battle.ResolveTurn(MoveId.WaterGun,new Sfc32Random(2),MoveId.Growl);var result=turn.Player.Critical!.Value;Assert.False(result.IsCritical);Assert.Null(result.Sample);Assert.Equal(result.Before,result.After);}
 [Fact] public void ImmunityReturnsBeforeCriticalDamageAndSecondaryEffects()
 {var battle=new BattleState(Mon(SpeciesId.Mudkip),Mon(SpeciesId.Wingull),[MoveId.MudSlap]);var rng=new Sfc32Random(1,7);var expected=rng;var result=battle.UseMove(MoveId.MudSlap,rng);Assert.Equal(0u,result.Damage);Assert.False(result.IsCritical);Assert.Equal(expected.State,result.RandomState);Assert.Equal((byte)6,battle.OpponentAccuracyStages[AccuracyStat.Accuracy]);}
 [Fact] public void ArmorAbilitySourceIdPreventsAutomaticCritical()
 {var rng=Sample(65535);var before=rng.Capture();var result=CriticalHitResolver.RollMove(MoveId.Tackle,Mon(SpeciesId.Mudkip),Mon(SpeciesId.Zigzagoon,4),false,new(),ref rng);Assert.False(result.IsCritical);Assert.Equal(before,rng.Capture());}
 [Fact] public void MercilessAgainstPoisonedTargetAlwaysCritsWithoutRandomDraw()
 {var rng=Sample(0);var before=rng.Capture();var result=CriticalHitResolver.RollMove(MoveId.Tackle,Mon(SpeciesId.Mudkip,196),Mon(SpeciesId.Zigzagoon),true,new(),ref rng);Assert.True(result.IsCritical);Assert.Equal(before,rng.Capture());}
 [Fact] public void EveryBoundedMoveHasExplicitSourceCriticalFields()
 {Assert.NotEmpty(Enum.GetValues<MoveId>());foreach(var move in Enum.GetValues<MoveId>())Assert.Equal((ushort)move,SourceCriticalRules.Move(move).Id);}
}
