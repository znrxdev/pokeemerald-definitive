using Emerald.Core;
namespace Emerald.Battle.Tests;
public sealed class Taunt067Tests
{
    private static PersistentPokemon Mon(byte level,byte ability=0)=>new(SpeciesId.Mudkip,level,ExperienceTables.For(GrowthRate.MediumSlow,level),NatureId.Hardy,IndividualValues.Max,new(),ability);
    [Fact]
    public void FasterTauntCancelsAlreadySelectedStatusWithoutSpendingTargetPp()
    {
        var battle=new BattleState(Mon(50),Mon(10),[MoveId.Taunt],[MoveId.Growl],deferVictoryRewards:true);
        var rng=new Sfc32Random(67);var result=battle.ResolveTurn(MoveId.Taunt,ref rng,MoveId.Growl);
        Assert.True(result.Player.TauntApplied);Assert.True(result.Opponent.PreventedByTaunt);
        Assert.False(result.Opponent.Executed);Assert.Equal(40,battle.OpponentPp[MoveId.Growl]);
        Assert.Equal(2,battle.OpponentVolatile.TauntTurns);Assert.True(battle.RequiresStruggle(false));
        Assert.Equal(MoveId.Struggle,new FirstAvailableDamagingMovePolicy().SelectMove(battle));
        Assert.Equal(MoveId.Struggle,new SourceBackedTrainerActionPolicy().SelectMove(battle));
    }
    [Fact]
    public void TargetThatAlreadyActedGetsTheLongerSourceTimer()
    {
        var battle=new BattleState(Mon(50),Mon(10),[MoveId.Taunt],[MoveId.QuickAttack],deferVictoryRewards:true);
        var rng=new Sfc32Random(67);var result=battle.ResolveTurn(MoveId.Taunt,ref rng,MoveId.QuickAttack);
        Assert.True(result.Opponent.Executed);Assert.True(result.Player.TauntApplied);
        Assert.Equal(3,battle.OpponentVolatile.TauntTurns);
    }
    [Fact]
    public void LimitedSelectionRejectsBeforeRandomnessOrPpMutation()
    {
        var battle=new BattleState(Mon(50),Mon(10),[MoveId.Growl,MoveId.Tackle],deferVictoryRewards:true);
        battle.PlayerVolatile.TryApplyTaunt(false);var rng=new Sfc32Random(67);var before=rng.Capture();
        Assert.Throws<InvalidOperationException>(()=>battle.ResolveTurn(MoveId.Growl,ref rng));
        Assert.Equal(before,rng.Capture());Assert.Equal(40,battle.PlayerPp[MoveId.Growl]);
        Assert.True(battle.CanSelectMove(MoveId.Tackle,true));Assert.False(battle.RequiresStruggle(true));
    }
    [Fact]
    public void TimerExpiresAndSwitchRemovesTauntEntirely()
    {
        var battle=new BattleState(Mon(50),Mon(50),[MoveId.Growl],deferVictoryRewards:true);
        battle.PlayerVolatile.TryApplyTaunt(false);Assert.Equal(new[]{MoveId.Struggle},battle.PlayerActionMoves);
        var rng=new Sfc32Random(67);battle.UseMove(MoveId.Struggle,rng);battle.UseMove(MoveId.Struggle,rng);battle.UseMove(MoveId.Struggle,rng);
        Assert.Equal(0,battle.PlayerVolatile.TauntTurns);Assert.False(battle.RequiresStruggle(true));
        battle.PlayerVolatile.TryApplyTaunt(true);
        battle.SwitchPlayer(PartyPokemon.Create(1,Mon(50),[new MoveState(45,40,40)]));
        Assert.Equal(0,battle.PlayerVolatile.TauntTurns);Assert.True(battle.CanSelectMove(MoveId.Growl,true));
    }
    [Fact]
    public void ObliviousAndExistingTauntDoNotRestartTheTimer()
    {
        var battle=new BattleState(Mon(50),Mon(10,12),[MoveId.Taunt],[MoveId.Growl],deferVictoryRewards:true);
        var rng=new Sfc32Random(67);var result=battle.ResolveTurn(MoveId.Taunt,ref rng,MoveId.Growl);
        Assert.False(result.Player.TauntApplied);Assert.Equal(0,battle.OpponentVolatile.TauntTurns);
        var state=new BattleVolatileState();Assert.True(state.TryApplyTaunt(false));
        Assert.False(state.TryApplyTaunt(true));Assert.Equal(3,state.TauntTurns);
    }
    [Fact]
    public void SameTurnTauntPreventsParalysisRandomDraw()
    {
        var battle=new BattleState(Mon(50),Mon(10),[MoveId.Taunt],[MoveId.Growl],deferVictoryRewards:true);
        battle.OpponentStatus.Restore(new(PrimaryStatusCondition.Paralysis,0,0));
        var rng=new Sfc32Random(67);var expected=rng;
        expected.Next16(); // action-order tie index
        expected.Next16();expected.Next16(); // unconditional QuickDraw preparation for both move actions
        // 100% accuracy consumes no draw in RandomPercentage.
        expected.Next16(); // next-turn tie index
        var result=battle.ResolveTurn(MoveId.Taunt,ref rng,MoveId.Growl);
        Assert.True(result.Opponent.PreventedByTaunt);Assert.Equal(expected.Capture(),rng.Capture());
    }
    [Fact]
    public void EarlierCancelledActionStillCountsAsHavingActed()
    {
        var battle=new BattleState(Mon(50),Mon(10),[MoveId.Growl],[MoveId.Taunt],deferVictoryRewards:true);
        battle.PlayerStatus.Restore(new(PrimaryStatusCondition.Sleep,0,3));
        var rng=new Sfc32Random(67);var result=battle.ResolveTurn(MoveId.Growl,ref rng,MoveId.Taunt);
        Assert.False(result.Player.Executed);Assert.True(result.Opponent.TauntApplied);
        Assert.Equal(3,battle.PlayerVolatile.TauntTurns);
    }
    [Fact]
    public void OpponentResponseAfterNonMoveActionUsesLongerTimer()
    {
        var battle=new BattleState(Mon(50),Mon(10),[MoveId.Growl],[MoveId.Taunt],deferVictoryRewards:true);
        var rng=new Sfc32Random(67);var result=battle.ResolveOpponentResponse(MoveId.Taunt,ref rng);
        Assert.True(result.Opponent.TauntApplied);Assert.Equal(3,battle.PlayerVolatile.TauntTurns);
    }
}
