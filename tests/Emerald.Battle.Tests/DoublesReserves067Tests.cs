using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle.Tests;
public sealed class DoublesReserves067Tests
{
    private static PartyPokemon Mon(uint id,MoveId move=MoveId.WorkUp,byte level=30,ushort? hp=null)
        =>PartyPokemon.Create(id,new(SpeciesId.Mudkip,level,ExperienceTables.MediumSlow(level),NatureId.Hardy,IndividualValues.Max,new(),0),[new((int)move,MoveCatalog.Get(move).Pp,MoveCatalog.Get(move).Pp)],currentHp:hp);
    private static DoublesMoveChoice067[] Choices(MoveId move=MoveId.DazzlingGleam)=>[new(0,move,1),new(1,MoveId.WorkUp,1),new(2,MoveId.WorkUp,2),new(3,MoveId.WorkUp,3)];
    private static BattleState BattleWithKoFoes(PartyPokemon[] reserves)=>new(new[]{Mon(1,MoveId.DazzlingGleam,100),Mon(2,hp:1),Mon(3),Mon(4,hp:1)},opponentReserves:reserves);
    [Fact]
    public void TwoActiveKoDoNotWinWhileReservesExistAndRemainingAllyCompletesItsOwnAction()
    {
        var battle=BattleWithKoFoes([Mon(6),Mon(8)]);var random=new Sfc32Random(40);
        var turn=battle.ResolveDoublesTurn(Choices(),ref random);
        Assert.Equal(BattleStatus.AwaitingAction,turn.Status);Assert.Equal(new[]{1,3},battle.PendingDoublesReplacementActors());
        Assert.True(battle.RequiresDoublesReplacements);Assert.Contains(turn.Actions,a=>a.Actor==2&&a.Result.Executed);Assert.Equal(29,turn.Participants[2].Member.Moves[0].CurrentPp);
        Assert.All(turn.Participants.Where(p=>p.Side==1),p=>Assert.True(p.Member.IsFainted));
        var before=random.Capture();Assert.Throws<InvalidOperationException>(()=>battle.ResolveDoublesTurn([],ref random));Assert.Equal(before,random.Capture());
    }
    [Fact]
    public void PartialWrongSideAndDuplicatePlansAreAtomicAndLeaveNextTieAndAllPpUntouched()
    {
        var battle=BattleWithKoFoes([Mon(6),Mon(8)]);var random=new Sfc32Random(40);battle.ResolveDoublesTurn(Choices(),ref random);
        var before=battle.ParticipantSnapshots();var tie=battle.NextTurnTieIndex;var rng=random.Capture();
        Assert.Throws<ArgumentException>(()=>battle.ReplaceDoublesFainted([new(1,6)]));
        Assert.Throws<ArgumentException>(()=>battle.ReplaceDoublesFainted([new(1,6),new(3,6)]));
        Assert.Throws<ArgumentException>(()=>battle.ReplaceDoublesFainted([new(1,6),new(3,1)]));
        Assert.Equal(JsonSerializer.Serialize(before),JsonSerializer.Serialize(battle.ParticipantSnapshots()));Assert.Equal(tie,battle.NextTurnTieIndex);Assert.Equal(rng,random.Capture());Assert.Equal(2,battle.DoublesReserveMembers(1).Count);
    }
    [Fact]
    public void ReplacementLoadsPersistentIdentityPpItemStatusAndFreshStagesWithoutDrawingOrGrantingAnAction()
    {
        var incoming=Mon(6) with{Nickname="Reserve",HeldItem=ItemId.CovertCloak,CurrentHp=20,Status=new(PrimaryStatusCondition.Burn),Moves=[new((int)MoveId.WorkUp,7,40)]};
        var battle=BattleWithKoFoes([incoming,Mon(8)]);var random=new Sfc32Random(40);battle.ResolveDoublesTurn(Choices(),ref random);var rng=random.Capture();var tie=battle.NextTurnTieIndex;
        battle.ReplaceDoublesFainted([new(1,6),new(3,8)]);var entered=battle.ParticipantSnapshots()[1];
        Assert.Equal(JsonSerializer.Serialize(incoming),JsonSerializer.Serialize(entered.Member));Assert.All(entered.Stages.Values,value=>Assert.Equal(6,value));Assert.All(entered.AccuracyStages.Values,value=>Assert.Equal(6,value));
        Assert.Empty(battle.DoublesReserveMembers(1));Assert.False(battle.RequiresDoublesReplacements);Assert.Equal(rng,random.Capture());Assert.Equal(tie,battle.NextTurnTieIndex);Assert.Equal(BattleStatus.AwaitingAction,battle.Status);
    }
    [Fact]
    public void ALastReserveFillsTheFirstEmptyNativePositionOnceAndOneFoeCanContinueAlone()
    {
        var battle=BattleWithKoFoes([Mon(6)]);var random=new Sfc32Random(40);battle.ResolveDoublesTurn(Choices(),ref random);
        Assert.Equal(new[]{1},battle.PendingDoublesReplacementActors());battle.ReplaceDoublesFainted([new(1,6)]);
        Assert.Empty(battle.LegalDoublesMoves(3));Assert.Equal(new[]{1},battle.LegalDoublesTargets(0,MoveId.DazzlingGleam));
        var next=battle.ResolveDoublesTurn([new(0,MoveId.DazzlingGleam,1),new(1,MoveId.WorkUp,1),new(2,MoveId.WorkUp,2)],ref random);
        Assert.Equal(BattleStatus.Won,next.Status);Assert.False(battle.RequiresDoublesReplacements);
    }
    [Theory]
    [InlineData(true,true,BattleStatus.AwaitingAction)]
    [InlineData(true,false,BattleStatus.Won)]
    [InlineData(false,true,BattleStatus.Lost)]
    [InlineData(false,false,BattleStatus.Won)]
    public void OrderedResidualDefeatUsesWholePartiesAndStopsAtActualDefeat(bool playerReserve,bool foeReserve,BattleStatus expected)
    {
        var poisoned=Enumerable.Range(0,4).Select(id=>Mon((uint)(id+1),hp:1) with{Status=new(PrimaryStatusCondition.Poison)}).ToArray();
        var battle=new BattleState(poisoned,playerReserves:playerReserve?[Mon(5)]:[],opponentReserves:foeReserve?[Mon(6)]:[]);var random=new Sfc32Random(40);
        var turn=battle.ResolveDoublesTurn(Enumerable.Range(0,4).Select(id=>new DoublesMoveChoice067(id,MoveId.WorkUp,id)).ToArray(),ref random);
        Assert.Equal(expected,turn.Status);
        if(playerReserve&&foeReserve){Assert.All(turn.Participants,p=>Assert.True(p.Member.IsFainted));Assert.Equal(new[]{0,1},battle.PendingDoublesReplacementActors());battle.ReplaceDoublesFainted([new(0,5),new(1,6)]);Assert.False(battle.RequiresDoublesReplacements);}
        else Assert.False(battle.RequiresDoublesReplacements);
    }
    [Fact]
    public void FaintedReserveDoesNotProlongBattleAndActiveOrCrossSideDuplicateIsRejected()
    {
        var battle=BattleWithKoFoes([Mon(6,hp:0)]);var random=new Sfc32Random(40);Assert.Equal(BattleStatus.Won,battle.ResolveDoublesTurn(Choices(),ref random).Status);
        Assert.Throws<ArgumentException>(()=>BattleWithKoFoes([Mon(1)]));
        Assert.Throws<ArgumentException>(()=>new BattleState(new[]{Mon(1),Mon(2),Mon(3),Mon(4)},playerReserves:[Mon(6)],opponentReserves:[Mon(6)]));
    }
}
