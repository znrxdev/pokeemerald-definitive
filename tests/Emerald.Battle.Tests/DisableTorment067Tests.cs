using Emerald.Core;
namespace Emerald.Battle.Tests;
public sealed class DisableTorment067Tests
{
    private static PersistentPokemon Mon(byte level)=>new(SpeciesId.Mudkip,level,ExperienceTables.For(GrowthRate.MediumSlow,level),NatureId.Hardy,IndividualValues.Max,new(),0);
    [Fact]
    public void DisableFailsWithoutHistoryAndThenCancelsTheRecordedMoveBeforePp()
    {
        var battle=new BattleState(Mon(50),Mon(10),[MoveId.Disable,MoveId.Growl],[MoveId.Growl],deferVictoryRewards:true);
        var rng=new Sfc32Random(67);var first=battle.ResolveTurn(MoveId.Disable,ref rng,MoveId.Growl);
        Assert.False(first.Player.DisableApplied);Assert.Equal(MoveId.Growl,battle.OpponentVolatile.LastMove);
        var second=battle.ResolveTurn(MoveId.Disable,ref rng,MoveId.Growl);
        Assert.True(second.Player.DisableApplied);Assert.True(second.Opponent.PreventedByDisable);
        Assert.False(second.Opponent.Executed);Assert.Equal(39,battle.OpponentPp[MoveId.Growl]);
        Assert.Equal(3,battle.OpponentVolatile.DisableTurns);Assert.True(battle.RequiresStruggle(false));
    }
    [Fact]
    public void DisableRequiresALearnedMoveWithRemainingPpAndCannotRefresh()
    {
        var state=new BattleVolatileState();state.RecordMove(MoveId.Tackle);
        Assert.False(state.TryApplyDisable(new Dictionary<MoveId,byte>{{MoveId.Tackle,0}}));
        Assert.False(state.TryApplyDisable(new Dictionary<MoveId,byte>{{MoveId.Growl,10}}));
        Assert.True(state.TryApplyDisable(new Dictionary<MoveId,byte>{{MoveId.Tackle,1}}));
        state.ClearTurnEnd();Assert.False(state.TryApplyDisable(new Dictionary<MoveId,byte>{{MoveId.Tackle,1}}));
        Assert.Equal(3,state.DisableTurns);
    }
    [Fact]
    public void DisableExpiresAfterFourEndTurnPassesOrLossOfTheMove()
    {
        var state=new BattleVolatileState();state.RecordMove(MoveId.Tackle);
        state.TryApplyDisable(new Dictionary<MoveId,byte>{{MoveId.Tackle,5}});
        for(int i=0;i<4;i++)state.ClearTurnEnd([MoveId.Tackle]);
        Assert.Null(state.DisabledMove);Assert.Equal(0,state.DisableTurns);
        state.TryApplyDisable(new Dictionary<MoveId,byte>{{MoveId.Tackle,5}});
        state.ClearTurnEnd([MoveId.Growl]);Assert.Null(state.DisabledMove);Assert.Equal(0,state.DisableTurns);
    }
    [Fact]
    public void MissRecordsAttemptButSleepDoesNotReplaceHistory()
    {
        bool found=false;
        for(uint seed=0;seed<50;seed++)
        {
            var battle=new BattleState(Mon(50),Mon(50),[MoveId.Tackle,MoveId.Growl],deferVictoryRewards:true);
            battle.PlayerAccuracyStages[AccuracyStat.Accuracy]=0;
            var damage=battle.UseMove(MoveId.Tackle,new Sfc32Random(seed));
            if(damage.Damage!=0)continue;
            Assert.Equal(MoveId.Tackle,battle.PlayerVolatile.LastMove);
            battle.PlayerStatus.Restore(new(PrimaryStatusCondition.Sleep,0,3));
            battle.UseMove(MoveId.Growl,new Sfc32Random(seed));
            Assert.Equal(MoveId.Tackle,battle.PlayerVolatile.LastMove);found=true;break;
        }
        Assert.True(found);
    }
    [Fact]
    public void NewlyAppliedTormentDoesNotCancelSelectedMoveAndStruggleBreaksRepetition()
    {
        var battle=new BattleState(Mon(50),Mon(10),[MoveId.Growl,MoveId.Torment],[MoveId.Tackle],deferVictoryRewards:true);
        var rng=new Sfc32Random(67);battle.ResolveTurn(MoveId.Growl,ref rng,MoveId.Tackle);
        var result=battle.ResolveTurn(MoveId.Torment,ref rng,MoveId.Tackle);
        Assert.True(result.Player.TormentApplied);Assert.True(result.Opponent.Executed);
        Assert.True(battle.RequiresStruggle(false));Assert.False(battle.CanSelectMove(MoveId.Tackle,false));
        var fallback=battle.ResolveTurn(MoveId.Growl,ref rng);
        Assert.Equal(MoveId.Struggle,fallback.Opponent.Move);Assert.Equal(MoveId.Struggle,battle.OpponentVolatile.LastMove);
        Assert.True(battle.CanSelectMove(MoveId.Tackle,false));Assert.False(battle.RequiresStruggle(false));
    }
    [Fact]
    public void DisabledSelectionRejectsWithoutRandomOrPpChanges()
    {
        var battle=new BattleState(Mon(50),Mon(10),[MoveId.Tackle,MoveId.Growl],deferVictoryRewards:true);
        battle.PlayerVolatile.RecordMove(MoveId.Tackle);battle.PlayerVolatile.TryApplyDisable(battle.PlayerPp);
        var rng=new Sfc32Random(67);var before=rng.Capture();
        Assert.Throws<InvalidOperationException>(()=>battle.ResolveTurn(MoveId.Tackle,ref rng));
        Assert.Equal(before,rng.Capture());Assert.Equal(35,battle.PlayerPp[MoveId.Tackle]);
        Assert.True(battle.CanSelectMove(MoveId.Growl,true));
    }
    [Fact]
    public void SwitchClearsHistoryDisableAndTorment()
    {
        var battle=new BattleState(Mon(50),Mon(10),[MoveId.Tackle],deferVictoryRewards:true);
        battle.PlayerVolatile.RecordMove(MoveId.Tackle);battle.PlayerVolatile.TryApplyDisable(battle.PlayerPp);battle.PlayerVolatile.TryApplyTorment();
        Assert.False(battle.PlayerVolatile.TryApplyTorment());
        battle.SwitchPlayer(PartyPokemon.Create(1,Mon(50),[new MoveState(33,35,35)]));
        Assert.Null(battle.PlayerVolatile.LastMove);Assert.Null(battle.PlayerVolatile.DisabledMove);
        Assert.False(battle.PlayerVolatile.Tormented);Assert.True(battle.CanSelectMove(MoveId.Tackle,true));
    }
    [Fact]
    public void SameTurnDisablePrecedesParalysisRollAndPpDeduction()
    {
        var battle=new BattleState(Mon(50),Mon(10),[MoveId.Disable],[MoveId.Tackle],deferVictoryRewards:true);
        battle.OpponentVolatile.RecordMove(MoveId.Tackle);battle.OpponentStatus.Restore(new(PrimaryStatusCondition.Paralysis,0,0));
        var rng=new Sfc32Random(67);var expected=rng;for(int i=0;i<4;i++)expected.Next16();
        var result=battle.ResolveTurn(MoveId.Disable,ref rng,MoveId.Tackle);
        Assert.True(result.Opponent.PreventedByDisable);Assert.Equal(35,battle.OpponentPp[MoveId.Tackle]);
        Assert.Equal(expected.Capture(),rng.Capture());
    }
}
