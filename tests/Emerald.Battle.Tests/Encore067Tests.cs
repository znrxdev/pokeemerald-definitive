using Emerald.Core;
namespace Emerald.Battle.Tests;
public sealed class Encore067Tests
{
    private static PersistentPokemon Mon(byte level)=>new(SpeciesId.Mudkip,level,ExperienceTables.For(GrowthRate.MediumSlow,level),NatureId.Hardy,IndividualValues.Max,new(),0);
    [Fact]
    public void FasterEncoreReplacesSelectedMoveAndConsumesOnlyTheForcedMovesPp()
    {
        var battle=new BattleState(Mon(50),Mon(10),[MoveId.Growl,MoveId.Encore],[MoveId.Growl,MoveId.Tackle],deferVictoryRewards:true);
        var rng=new Sfc32Random(67);battle.ResolveTurn(MoveId.Growl,ref rng,MoveId.Growl);
        var expected=rng;for(int i=0;i<3;i++)expected.Next16(); // two QuickDraw preparation draws and next tie; no accuracy/chance draw
        var result=battle.ResolveTurn(MoveId.Encore,ref rng,MoveId.Tackle);
        Assert.True(result.Player.EncoreApplied);Assert.Equal(MoveId.Growl,result.Opponent.Move);
        Assert.Equal(38,battle.OpponentPp[MoveId.Growl]);Assert.Equal(35,battle.OpponentPp[MoveId.Tackle]);
        Assert.Equal(2,battle.OpponentVolatile.EncoreTurns);Assert.Equal(4,battle.PlayerPp[MoveId.Encore]);
        Assert.True(battle.CanSelectMove(MoveId.Growl,false));Assert.False(battle.CanSelectMove(MoveId.Tackle,false));
        Assert.Equal(expected.Capture(),rng.Capture());
    }
    [Fact]
    public void ChosenPriorityDeterminesOrderBeforeEncoreCanReplaceAMove()
    {
        var battle=new BattleState(Mon(50),Mon(10),[MoveId.Encore],[MoveId.Growl,MoveId.QuickAttack],deferVictoryRewards:true);
        battle.OpponentVolatile.RecordMove(MoveId.Growl);
        var rng=new Sfc32Random(67);var result=battle.ResolveTurn(MoveId.Encore,ref rng,MoveId.QuickAttack);
        Assert.Equal(MoveId.QuickAttack,result.Opponent.Move);Assert.True(result.Player.EncoreApplied);
        Assert.Equal(MoveId.QuickAttack,battle.OpponentVolatile.EncoredMove);Assert.Equal(3,battle.OpponentVolatile.EncoreTurns);
    }
    [Fact]
    public void BannedMovesNoHistoryZeroPpAndExistingEncoreFail()
    {
        var state=new BattleVolatileState();
        var moves=new Dictionary<MoveId,byte>{{MoveId.Encore,5},{MoveId.Bide,10},{MoveId.Growl,0},{MoveId.Tackle,35}};
        var order=moves.Keys.ToArray();
        Assert.False(state.TryApplyEncore(moves,order,false));
        Assert.False(SourcePpRules067.EncoreBanned(MoveId.Bide)); // This checkout does not ban Bide.
        foreach(var move in new[]{MoveId.Encore,MoveId.Struggle,MoveId.Growl})
        {
            state.RecordMove(move);Assert.False(state.TryApplyEncore(moves,order,false));
        }
        state.RecordMove(MoveId.Tackle);Assert.True(state.TryApplyEncore(moves,order,false));
        Assert.False(state.TryApplyEncore(moves,order,true));Assert.Equal(3,state.EncoreTurns);
    }
    [Fact]
    public void EncoreEndsWhenPpRunsOutOrTheRecordedSlotChanges()
    {
        var state=new BattleVolatileState();var moves=new Dictionary<MoveId,byte>{{MoveId.Tackle,10},{MoveId.Growl,1}};
        state.RecordMove(MoveId.Growl);state.TryApplyEncore(moves,[MoveId.Tackle,MoveId.Growl],true);
        moves[MoveId.Growl]=0;state.ClearTurnEnd([MoveId.Tackle,MoveId.Growl],moves);
        Assert.Null(state.EncoredMove);Assert.Equal(0,state.EncoreTurns);
        moves[MoveId.Growl]=5;state.TryApplyEncore(moves,[MoveId.Tackle,MoveId.Growl],true);
        state.ClearTurnEnd([MoveId.Growl,MoveId.Tackle],moves);Assert.Null(state.EncoredMove);
    }
    [Fact]
    public void EncoreExpiresAfterConfiguredEndTurnPasses()
    {
        var state=new BattleVolatileState();var moves=new Dictionary<MoveId,byte>{{MoveId.Growl,40}};
        state.RecordMove(MoveId.Growl);state.TryApplyEncore(moves,[MoveId.Growl],false);
        for(int i=0;i<3;i++)state.ClearTurnEnd([MoveId.Growl],moves);
        Assert.Null(state.EncoredMove);Assert.Equal(0,state.EncoreTurns);
    }
    [Fact]
    public void EncoreForcesAnAlreadyDisabledMoveAndCancelsItWithoutPp()
    {
        var battle=new BattleState(Mon(50),Mon(10),[MoveId.Encore],[MoveId.Growl,MoveId.Tackle],deferVictoryRewards:true);
        battle.OpponentVolatile.RecordMove(MoveId.Growl);battle.OpponentVolatile.TryApplyDisable(battle.OpponentPp);
        var rng=new Sfc32Random(67);var result=battle.ResolveTurn(MoveId.Encore,ref rng,MoveId.Tackle);
        Assert.True(result.Player.EncoreApplied);Assert.Equal(MoveId.Growl,result.Opponent.Move);Assert.True(result.Opponent.PreventedByDisable);
        Assert.Equal(40,battle.OpponentPp[MoveId.Growl]);Assert.Equal(35,battle.OpponentPp[MoveId.Tackle]);
    }
    [Fact]
    public void TormentEncoreCombinationUsesStruggleWithoutOverridingTheFallback()
    {
        var battle=new BattleState(Mon(50),Mon(50),[MoveId.Growl,MoveId.Tackle],[MoveId.Growl],deferVictoryRewards:true);
        var state=battle.PlayerVolatile;state.RecordMove(MoveId.Growl);
        state.TryApplyEncore(battle.PlayerPp,battle.PlayerMoves,false);state.TryApplyTorment();
        Assert.True(battle.RequiresStruggle(true));var rng=new Sfc32Random(67);
        var result=battle.ResolveTurn(MoveId.Struggle,ref rng,MoveId.Growl);
        Assert.Equal(MoveId.Struggle,result.Player.Move);Assert.Equal(40,battle.PlayerPp[MoveId.Growl]);
        Assert.True(battle.CanSelectMove(MoveId.Growl,true));Assert.False(battle.CanSelectMove(MoveId.Tackle,true));
    }
    [Fact]
    public void SwitchingClearsEncoreAndItsRecordedSlot()
    {
        var battle=new BattleState(Mon(50),Mon(10),[MoveId.Growl,MoveId.Tackle],deferVictoryRewards:true);
        battle.PlayerVolatile.RecordMove(MoveId.Growl);battle.PlayerVolatile.TryApplyEncore(battle.PlayerPp,battle.PlayerMoves,true);
        battle.SwitchPlayer(PartyPokemon.Create(1,Mon(50),[new MoveState(33,35,35)]));
        Assert.Null(battle.PlayerVolatile.EncoredMove);Assert.Equal(0,battle.PlayerVolatile.EncoreTurns);
        Assert.True(battle.CanSelectMove(MoveId.Tackle,true));
    }
}
