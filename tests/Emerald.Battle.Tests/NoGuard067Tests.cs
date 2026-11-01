using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle.Tests;
public sealed class NoGuard067Tests
{
    private static PartyPokemon Mon(uint id,MoveId move=MoveId.Withdraw,ushort ability=0,SpeciesId species=SpeciesId.Mudkip,ItemId? item=null)
        =>PartyPokemon.Create(id,new(species,30,ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,30),NatureId.Hardy,IndividualValues.Max,new(),ability),[new((int)move,MoveCatalog.Get(move).Pp,MoveCatalog.Get(move).Pp)],heldItem:item);
    private static BattleState Single(PartyPokemon a,PartyPokemon b)
    {var s=new BattleState(a.Pokemon,b.Pokemon,a.Moves.Select(m=>(MoveId)m.MoveId),b.Moves.Select(m=>(MoveId)m.MoveId));s.SwitchPlayer(a);s.SwitchOpponent(b);return s;}
    [Theory][InlineData(false)][InlineData(true)]
    public void EitherAbilityBypassesAccuracyStagesWithoutChangingDamageDraws(bool target)
    {
        var s=Single(Mon(1,MoveId.IcyWind,target?(ushort)0:(ushort)99),Mon(2,ability:target?(ushort)99:(ushort)0));s.PlayerAccuracyStages[AccuracyStat.Accuracy]=0;s.OpponentAccuracyStages[AccuracyStat.Evasion]=12;
        var control=Single(Mon(1,MoveId.IcyWind),Mon(2));control.PlayerAccuracyStages[AccuracyStat.Accuracy]=12;
        var actual=s.UseMove(MoveId.IcyWind,new Sfc32Random(0));var expected=control.UseMove(MoveId.IcyWind,new Sfc32Random(0));Assert.Equal(expected,actual);Assert.True(actual.Damage>0);Assert.Equal(control.OpponentHp,s.OpponentHp);
    }
    [Theory][InlineData(MoveId.ThunderWave,SpeciesId.Marshtomp,null)][InlineData(MoveId.SleepPowder,SpeciesId.Treecko,null)][InlineData(MoveId.PoisonPowder,SpeciesId.Mudkip,ItemId.SafetyGoggles)]
    public void NoGuardDoesNotOverrideEarlierTypeOrPowderFailures(MoveId move,SpeciesId species,ItemId? item)
    {
        var s=Single(Mon(1,move,99),Mon(2,species:species,item:item));var rng=new Sfc32Random(4);Assert.Equal(rng.State,s.UseMove(move,rng).RandomState);Assert.False(s.LastStatusEffect!.Value.Applied);Assert.Equal(PrimaryStatusCondition.None,s.OpponentStatus.Condition);Assert.Equal(MoveCatalog.Get(move).Pp-1,s.PlayerPp[move]);
    }
    [Fact] public void NoGuardCannotHitTypeImmuneGhostOrBypassSleepCancellation()
    {
        var immune=Single(Mon(1,MoveId.Tackle,99),Mon(2,species:SpeciesId.Duskull));var rng=new Sfc32Random(7);var hit=immune.UseMove(MoveId.Tackle,rng);Assert.Equal(0u,hit.Damage);Assert.Equal(rng.State,hit.RandomState);
        var sleeping=Mon(1,MoveId.IcyWind,99) with{Status=new(PrimaryStatusCondition.Sleep,0,2)};var s=Single(sleeping,Mon(2));Assert.Equal(rng.State,s.UseMove(MoveId.IcyWind,rng).RandomState);Assert.Equal(15,s.PlayerPp[MoveId.IcyWind]);Assert.Equal(1,s.PlayerStatus.SleepTurns);
    }
    [Theory][InlineData(1)][InlineData(3)]
    public void SpreadBypassIsPerTargetInNativeAccuracyOrder(int noGuard)
    {
        var s=new BattleState(Enumerable.Range(0,4).Select(i=>Mon((uint)i+1,i==0?MoveId.IcyWind:MoveId.Withdraw,i==noGuard?(ushort)99:(ushort)0)).ToArray());s.PlayerAccuracyStages[AccuracyStat.Accuracy]=0;var rng=new Sfc32Random(1);uint before=rng.Capture().Counter;
        var t=s.ResolveDoublesTurn([new(0,MoveId.IcyWind,1),new(1,MoveId.Withdraw,1),new(2,MoveId.Withdraw,2),new(3,MoveId.Withdraw,3)],ref rng);var hits=t.Actions.Single(a=>a.Actor==0).Result.SpreadTargets!;
        var left=hits.Single(h=>h.Target==1).Accuracy!.Value;var right=hits.Single(h=>h.Target==3).Accuracy!.Value;Assert.Equal(100,hits.Single(h=>h.Target==noGuard).Accuracy!.Value.EffectiveAccuracy);Assert.Equal(before+(noGuard==1?5u:6u),left.RandomState.Counter);Assert.Equal(before+6,right.RandomState.Counter);Assert.Equal(t.RandomState,rng.Capture());
    }
    [Theory][InlineData(1)][InlineData(3)]
    public void GroupStatBypassPreservesAbsoluteTargetAccuracyOrder(int noGuard)
    {
        var s=new BattleState(Enumerable.Range(0,4).Select(i=>Mon((uint)i+1,i==0?MoveId.TailWhip:MoveId.Withdraw,i==noGuard?(ushort)99:(ushort)0)).ToArray());s.PlayerAccuracyStages[AccuracyStat.Accuracy]=0;var rng=new Sfc32Random(1);uint before=rng.Capture().Counter;
        var t=s.ResolveDoublesTurn([new(0,MoveId.TailWhip,1),new(1,MoveId.Withdraw,1),new(2,MoveId.Withdraw,2),new(3,MoveId.Withdraw,3)],ref rng);var hits=t.Actions.Single(a=>a.Actor==0).Result.PrimaryStatTargets!;var left=hits.Single(h=>h.Target==1).Accuracy!.Value;var right=hits.Single(h=>h.Target==3).Accuracy!.Value;Assert.Equal(100,hits.Single(h=>h.Target==noGuard).Accuracy!.Value.EffectiveAccuracy);Assert.Equal(before+(noGuard==1?5u:6u),left.RandomState.Counter);Assert.Equal(before+6,right.RandomState.Counter);
    }
    [Fact] public void SuppressionRejectsBeforePpRngOrEntryMutation()
    {
        var s=new BattleState(new[]{Mon(1,MoveId.Tackle,99),Mon(2),Mon(3),Mon(4,ability:256)});var rng=new Sfc32Random(7);var before=rng.Capture();var json=JsonSerializer.Serialize(s.ParticipantSnapshots());Assert.Throws<NotSupportedException>(()=>s.ResolveDoublesTurn([new(0,MoveId.Tackle,1),new(1,MoveId.Withdraw,1),new(2,MoveId.Withdraw,2),new(3,MoveId.Withdraw,3)],ref rng));Assert.Equal(before,rng.Capture());Assert.Equal(json,JsonSerializer.Serialize(s.ParticipantSnapshots()));Assert.True(s.RequiresEntryEvents067);
    }
}
