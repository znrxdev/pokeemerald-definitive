using Emerald.Core;
namespace Emerald.Battle.Tests;

public sealed class CaptureTurnPrefix067Tests
{
    private static PersistentPokemon Mon(SpeciesId species=SpeciesId.Mudkip,byte level=30)
        =>new(species,level,ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,level),NatureId.Hardy,IndividualValues.Max,new(),0);
    private static BattleState Battle(ItemId? item=null,SpeciesId species=SpeciesId.Zigzagoon,byte level=30)
    {
        var battle=new BattleState(Mon(),Mon(species,level),[MoveId.WorkUp],[MoveId.WorkUp],deferVictoryRewards:true);
        battle.SwitchPlayer(PartyPokemon.Create(1,Mon(),[new((int)MoveId.WorkUp,30,30)],heldItem:ItemId.QuickClaw));
        battle.SwitchOpponent(PartyPokemon.Create(2,Mon(species,level),[new((int)MoveId.WorkUp,30,30)],heldItem:item));return battle;
    }
    [Theory]
    [InlineData(null,0)]
    [InlineData(ItemId.BigRoot,30)]
    [InlineData(ItemId.QuickClaw,20)]
    public void SuccessfulBallCommitsOnlyRivalSourcePrefixAndNeverExecutesItsMove(ItemId? item,byte parameter)
    {
        var battle=Battle(item);var random=new Sfc32Random(37);var before=random.Capture();var oracle=random;
        int tie=(int)(24u*oracle.Next16()>>16);byte itemRoll=parameter>0?(byte)(100u*oracle.Next16()>>16):(byte)0;byte abilityRoll=(byte)(100u*oracle.Next16()>>16);
        var prepared=battle.PrepareCaptureTurn(ItemId.MasterBall,new(0,0),random);
        Assert.Equal(before,random.Capture());Assert.Empty(battle.LastOrderPreparation);Assert.Null(battle.CurrentTurnTieIndex);Assert.Equal(BattleStatus.AwaitingAction,battle.Status);
        Assert.True(prepared.Capture.Success);Assert.Equal(oracle.Capture(),prepared.Capture.Before);Assert.Equal(oracle.Capture(),prepared.Capture.After);
        Assert.Null(battle.CommitCaptureTurn(prepared,ref random));Assert.Equal(oracle.Capture(),random.Capture());Assert.Equal(tie,battle.CurrentTurnTieIndex);Assert.Null(battle.NextTurnTieIndex);
        var order=Assert.Single(battle.LastOrderPreparation);Assert.Equal(1,order.Actor);Assert.Equal(parameter,order.ItemParameter);Assert.Equal(itemRoll,order.ItemRoll);Assert.Equal(abilityRoll,order.AbilityRoll);
        Assert.Equal(BattleStatus.Captured,battle.Status);Assert.Equal(30,battle.OpponentPp[MoveId.WorkUp]);Assert.Equal(6,battle.OpponentStages[Stat.Attack]);Assert.Equal(30,battle.PlayerPp[MoveId.WorkUp]);
        var after=random.Capture();Assert.Throws<InvalidOperationException>(()=>battle.CommitCaptureTurn(prepared,ref random));Assert.Equal(after,random.Capture());
    }
    [Fact]
    public void FailedBallUsesOnePreparedPrefixBeforeShakeDrawsAndOneResponseAfterwards()
    {
        bool found=false;
        for(uint seed=0;seed<64&&!found;seed++)
        {
            var battle=Battle(ItemId.BigRoot,SpeciesId.Nosepass,30);var random=new Sfc32Random(seed);var oracle=random;
            int tie=(int)(24u*oracle.Next16()>>16);oracle.Next16();oracle.Next16();var beforeCapture=oracle.Capture();
            var expected=CaptureMechanics.AttemptActive(battle.Opponent,battle.OpponentHp,battle.OpponentPersistentStatus,ItemId.PokeBall,new(8,0),ref oracle);
            if(expected.Success)continue;
            found=true;Assert.True(expected.Odds>0);Assert.NotEqual(beforeCapture,expected.After);
            var prepared=battle.PrepareCaptureTurn(ItemId.PokeBall,new(8,0),random);Assert.Equal(expected,prepared.Capture);
            int nextTie=(int)(24u*oracle.Next16()>>16);
            var turn=battle.CommitCaptureTurn(prepared,ref random)!.Value;
            Assert.True(turn.Opponent.Executed);Assert.False(turn.Player.Executed);Assert.Equal(MoveId.WorkUp,turn.Opponent.Move);
            Assert.Equal(oracle.Capture(),random.Capture());Assert.Equal(tie,battle.CurrentTurnTieIndex);Assert.Equal(nextTie,battle.NextTurnTieIndex);
            Assert.Equal(expected.Before,Assert.Single(battle.LastOrderPreparation).RandomAfter);
            Assert.Equal(29,battle.OpponentPp[MoveId.WorkUp]);Assert.Equal(7,battle.OpponentStages[Stat.Attack]);Assert.Equal(7,battle.OpponentStages[Stat.SpecialAttack]);
        }
        Assert.True(found);
    }
    [Fact]
    public void PreviousTurnsCachedTieIsReusedWithoutAnExtraDrawBeforeTheBall()
    {
        var battle=Battle(ItemId.BigRoot);var random=new Sfc32Random(37);battle.ResolveTurn(MoveId.WorkUp,ref random,MoveId.WorkUp);
        var tie=battle.NextTurnTieIndex;var before=random.Capture();var oracle=random;oracle.Next16();oracle.Next16();
        var prepared=battle.PrepareCaptureTurn(ItemId.MasterBall,new(0,0),random);Assert.Equal(before,random.Capture());Assert.Equal(oracle.Capture(),prepared.Capture.Before);
        battle.CommitCaptureTurn(prepared,ref random);Assert.Equal(tie,battle.CurrentTurnTieIndex);Assert.Equal(oracle.Capture(),random.Capture());Assert.Equal(29,battle.OpponentPp[MoveId.WorkUp]);
    }
    [Fact]
    public void ForeignAndStalePlansRejectEvenIfCallerRestoresTheOldRandomState()
    {
        var battle=Battle();var other=Battle();var random=new Sfc32Random(37);var original=random;
        var prepared=battle.PrepareCaptureTurn(ItemId.MasterBall,new(0,0),random);
        Assert.Throws<InvalidOperationException>(()=>other.CommitCaptureTurn(prepared,ref random));Assert.Equal(original.Capture(),random.Capture());
        battle.ResolveTurn(MoveId.WorkUp,ref random,MoveId.WorkUp);random=original;
        Assert.Throws<InvalidOperationException>(()=>battle.CommitCaptureTurn(prepared,ref random));Assert.Equal(original.Capture(),random.Capture());Assert.Equal(BattleStatus.AwaitingAction,battle.Status);Assert.Equal(29,battle.OpponentPp[MoveId.WorkUp]);
    }
    [Fact]
    public void UnsupportedBallPreviewAndCommitRejectWithoutMutatingTheOwnedStreamOrBattle()
    {
        var battle=Battle(ItemId.BigRoot);var random=new Sfc32Random(37);var before=random.Capture();
        var prepared=battle.PrepareCaptureTurn(ItemId.RepeatBall,new(0,0),random);Assert.False(prepared.Capture.Eligible);
        Assert.Throws<InvalidOperationException>(()=>battle.CommitCaptureTurn(prepared,ref random));Assert.Equal(before,random.Capture());Assert.Empty(battle.LastOrderPreparation);Assert.Null(battle.CurrentTurnTieIndex);Assert.Equal(30,battle.OpponentPp[MoveId.WorkUp]);
    }
}
