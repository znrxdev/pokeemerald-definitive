using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle.Tests;
public sealed class PrimaryStatus067Tests
{
    private static PartyPokemon Mon(uint id,MoveId move=MoveId.Withdraw,ushort ability=0,SpeciesId species=SpeciesId.Mudkip,ItemId? item=null)
        =>PartyPokemon.Create(id,new(species,30,ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,30),NatureId.Hardy,IndividualValues.Max,new(),ability),[new((int)move,MoveCatalog.Get(move).Pp,MoveCatalog.Get(move).Pp)],heldItem:item);
    private static BattleState Single(PartyPokemon user,PartyPokemon target)
    {var s=new BattleState(user.Pokemon,target.Pokemon,user.Moves.Select(m=>(MoveId)m.MoveId),target.Moves.Select(m=>(MoveId)m.MoveId));s.SwitchPlayer(user);s.SwitchOpponent(target);return s;}
    [Theory]
    [InlineData(MoveId.PoisonPowder,SpeciesId.Treecko,0,null,StatusApplicationFailure.TypeImmune)]
    [InlineData(MoveId.SleepPowder,SpeciesId.Treecko,0,null,StatusApplicationFailure.TypeImmune)]
    [InlineData(MoveId.PoisonPowder,SpeciesId.Mudkip,142,null,StatusApplicationFailure.AbilityImmune)]
    [InlineData(MoveId.SleepPowder,SpeciesId.Mudkip,0,ItemId.SafetyGoggles,StatusApplicationFailure.ItemImmune)]
    [InlineData(MoveId.ThunderWave,SpeciesId.Marshtomp,46,null,StatusApplicationFailure.TypeImmune)]
    public void TargetFailureSpendsPpWithoutAccuracyOrSleepDraw(MoveId move,SpeciesId species,ushort ability,ItemId? item,StatusApplicationFailure failure)
    {
        var s=Single(Mon(1,move),Mon(2,ability:ability,species:species,item:item));var rng=new Sfc32Random(19);var before=rng.State;var result=s.UseMove(move,rng);
        Assert.Equal(before,result.RandomState);Assert.Equal(failure,s.LastStatusEffect!.Value.Failure);Assert.Equal(PrimaryStatusCondition.None,s.OpponentStatus.Condition);Assert.Equal(MoveCatalog.Get(move).Pp-(ability==46?2:1),s.PlayerPp[move]);Assert.Equal(item,s.OpponentHeldItem);
    }
    [Theory][InlineData(SpeciesId.Zubat)][InlineData(SpeciesId.Gulpin)]
    public void PoisonTypedToxicIgnoresAccuracyAndEvasionWithoutDrawing(SpeciesId species)
    {
        var s=Single(Mon(1,MoveId.Toxic,species:species),Mon(2));s.PlayerAccuracyStages[AccuracyStat.Accuracy]=0;s.OpponentAccuracyStages[AccuracyStat.Evasion]=12;var rng=new Sfc32Random(2);var before=rng.State;var result=s.UseMove(MoveId.Toxic,rng);
        Assert.Equal(before,result.RandomState);Assert.True(s.LastStatusEffect!.Value.Applied);Assert.Equal(PrimaryStatusCondition.ToxicPoison,s.OpponentStatus.Condition);Assert.Equal(9,s.PlayerPp[MoveId.Toxic]);
    }
    [Fact] public void OrdinaryToxicStillUsesConfiguredAccuracy()
    {
        var s=Single(Mon(1,MoveId.Toxic),Mon(2));var expected=new Sfc32Random(2);var accuracy=AccuracyCalculator.Roll(MoveCatalog.Get(MoveId.Toxic),ref expected);var actual=s.UseMove(MoveId.Toxic,new Sfc32Random(2));Assert.Equal(expected.State,actual.RandomState);Assert.Equal(accuracy.Hit,s.LastStatusEffect?.Applied==true);
    }
    [Fact] public void StatusEligibilityRemainsAfterAccuracy()
    {
        uint seed=Enumerable.Range(0,128).Select(i=>(uint)i).First(i=>{var r=new Sfc32Random(i);return AccuracyCalculator.Roll(MoveCatalog.Get(MoveId.PoisonPowder),ref r).Hit;});
        var s=Single(Mon(1,MoveId.PoisonPowder),Mon(2,ability:17));var expected=new Sfc32Random(seed);AccuracyCalculator.Roll(MoveCatalog.Get(MoveId.PoisonPowder),ref expected);var result=s.UseMove(MoveId.PoisonPowder,new Sfc32Random(seed));Assert.Equal(expected.State,result.RandomState);Assert.Equal(StatusApplicationFailure.AbilityImmune,s.LastStatusEffect!.Value.Failure);
    }
    [Fact] public void KlutzDisablesGogglesAndSleepUsesTheExistingDurationDraw()
    {
        for(uint seed=0;seed<128;seed++)
        {
            var s=Single(Mon(1,MoveId.SleepPowder),Mon(2,ability:103,item:ItemId.SafetyGoggles));var control=Single(Mon(1,MoveId.SleepPowder),Mon(2));var result=s.UseMove(MoveId.SleepPowder,new Sfc32Random(seed));var other=control.UseMove(MoveId.SleepPowder,new Sfc32Random(seed));Assert.Equal(other.RandomState,result.RandomState);Assert.Equal(control.LastStatusEffect,s.LastStatusEffect);Assert.Equal(ItemId.SafetyGoggles,s.OpponentHeldItem);if(s.LastStatusEffect?.Applied==true){Assert.InRange(s.OpponentStatus.SleepTurns,(byte)2,(byte)4);return;}
        }
        Assert.Fail("No seeded sleep success");
    }
    [Theory][InlineData(MoveId.Toxic,PrimaryStatusCondition.ToxicPoison)][InlineData(MoveId.ThunderWave,PrimaryStatusCondition.Paralysis)][InlineData(MoveId.PoisonPowder,PrimaryStatusCondition.Poison)][InlineData(MoveId.SleepPowder,PrimaryStatusCondition.Sleep)]
    public void DoublesUsesOneSharedPrimaryStatusOwner(MoveId move,PrimaryStatusCondition condition)
    {
        for(uint seed=0;seed<128;seed++)
        {
            var s=new BattleState(new[]{Mon(1,move,species:SpeciesId.Zubat),Mon(2),Mon(3),Mon(4)});var rng=new Sfc32Random(seed);var t=s.ResolveDoublesTurn([new(0,move,1),new(1,MoveId.Withdraw,1),new(2,MoveId.Withdraw,2),new(3,MoveId.Withdraw,3)],ref rng);var action=t.Actions.Single(a=>a.Actor==0).Result;if(action.StatusEffect?.Applied!=true)continue;
            Assert.Equal(condition,s.ParticipantSnapshots()[1].Member.Status.Condition);Assert.Equal(MoveCatalog.Get(move).Pp-1,s.ParticipantSnapshots()[0].Member.Moves[0].CurrentPp);Assert.Equal(t.RandomState,rng.Capture());Assert.Equal(4,t.Actions.Count);return;
        }
        Assert.Fail("No seeded primary success");
    }
    [Theory][InlineData(104)][InlineData(156)][InlineData(157)][InlineData(158)][InlineData(256)][InlineData(31)]
    public void UnreviewedAbilityContextRejectsBeforeAnyCommit(ushort ability)
    {
        var s=new BattleState(new[]{Mon(1,MoveId.ThunderWave),Mon(2),Mon(3),Mon(4,ability:ability)});var rng=new Sfc32Random(4);var before=rng.Capture();var state=JsonSerializer.Serialize(s.ParticipantSnapshots());Assert.Throws<NotSupportedException>(()=>s.ResolveDoublesTurn([new(0,MoveId.ThunderWave,1),new(1,MoveId.Withdraw,1),new(2,MoveId.Withdraw,2),new(3,MoveId.Withdraw,3)],ref rng));Assert.Equal(before,rng.Capture());Assert.Equal(state,JsonSerializer.Serialize(s.ParticipantSnapshots()));
    }
}
