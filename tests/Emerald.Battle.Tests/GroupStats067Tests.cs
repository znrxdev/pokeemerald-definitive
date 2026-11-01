using Emerald.Core;
namespace Emerald.Battle.Tests;

public sealed class GroupStats067Tests
{
    private static PartyPokemon Mon(uint id,MoveId move=MoveId.WorkUp,byte level=30,ushort ability=0,ItemId? held=null,ushort? hp=null)
        =>PartyPokemon.Create(id,new(SpeciesId.Mudkip,level,ExperienceTables.MediumSlow(level),NatureId.Hardy,IndividualValues.Max,new(),ability),[new((int)move,MoveCatalog.Get(move).Pp,MoveCatalog.Get(move).Pp)],currentHp:hp,heldItem:held);
    private static DoublesMoveChoice067[] Choices(MoveId move,int actor=0)
        =>Enumerable.Range(0,4).Select(id=>new DoublesMoveChoice067(id,id==actor?move:MoveId.WorkUp,id==actor?(move==MoveId.Howl?actor:(actor&1)^1):id)).ToArray();
    [Theory]
    [InlineData(MoveId.TailWhip)]
    [InlineData(MoveId.Leer)]
    [InlineData(MoveId.Growl)]
    [InlineData(MoveId.StringShot)]
    [InlineData(MoveId.SweetScent)]
    [InlineData(MoveId.Howl)]
    public void SixSourceStatGroupsResolveAsOneActionWithTwoExplicitRecipientsAndOnePpCost(MoveId move)
    {
        var battle=new BattleState(new[]{Mon(1,move,60),Mon(2),Mon(3),Mon(4)});var random=new Sfc32Random(38);
        var turn=battle.ResolveDoublesTurn(Choices(move),ref random);var action=turn.Actions.Single(a=>a.Actor==0);
        Assert.Equal(move,action.Result.Move);Assert.True(action.Result.Executed);Assert.Equal(4,turn.Actions.Count);
        Assert.Equal(move==MoveId.Howl?new[]{0,2}:new[]{1,3},action.Result.PrimaryStatTargets!.Select(r=>r.Target));
        Assert.All(action.Result.PrimaryStatTargets!,r=>Assert.True(Assert.Single(r.Effects).Applied));
        Assert.Equal(MoveCatalog.Get(move).Pp-1,turn.Participants[0].Member.Moves[0].CurrentPp);Assert.Equal(move,battle.PlayerVolatile.LastMove);
    }
    [Fact]
    public void SpreadPressureCostsOneBasePpPlusEachOpposingPressureRegardlessOfAllyPressure()
    {
        var battle=new BattleState(new[]{Mon(1,MoveId.Leer,60),Mon(2,ability:46),Mon(3,ability:46),Mon(4,ability:46)});var random=new Sfc32Random(38);
        var turn=battle.ResolveDoublesTurn(Choices(MoveId.Leer),ref random);
        Assert.Equal(27,turn.Participants[0].Member.Moves[0].CurrentPp);Assert.All(turn.Actions.Single(a=>a.Actor==0).Result.PrimaryStatTargets!,t=>Assert.True(t.Effects[0].Applied));
    }
    [Fact]
    public void AllBlockedRecipientsStillSpendPpButSkipEveryAccuracyDraw()
    {
        var battle=new BattleState(new[]{Mon(1,MoveId.StringShot,60),Mon(2,ability:29),Mon(3),Mon(4,ability:29)});var random=new Sfc32Random(38);var oracle=random;for(int i=0;i<6;i++)oracle.Next16();
        var turn=battle.ResolveDoublesTurn(Choices(MoveId.StringShot),ref random);Assert.Equal(oracle.Capture(),random.Capture());
        Assert.All(turn.Actions.Single(a=>a.Actor==0).Result.PrimaryStatTargets!,t=>{Assert.Null(t.Accuracy);Assert.Equal(SecondaryEffectFailure.AbilityBlocked,t.Effects[0].Failure);});
        Assert.Equal(39,turn.Participants[0].Member.Moves[0].CurrentPp);
    }
    [Fact]
    public void AbsoluteRecipientAccuracyOrderUsesSeparateDrawsBeforeRelativeApplication()
    {
        var battle=new BattleState(new[]{Mon(1),Mon(2),Mon(3),Mon(4,MoveId.StringShot,60)});var random=new Sfc32Random(38);var oracle=random;
        for(int i=0;i<5;i++)oracle.Next16();byte zeroRoll=(byte)(100u*oracle.Next16()>>16),twoRoll=(byte)(100u*oracle.Next16()>>16);oracle.Next16();
        var turn=battle.ResolveDoublesTurn(Choices(MoveId.StringShot,3),ref random);var targets=turn.Actions.Single(a=>a.Actor==3).Result.PrimaryStatTargets!;
        Assert.Equal(new[]{0,2},targets.Select(t=>t.Target));Assert.Equal(zeroRoll,targets[0].Accuracy!.Value.Roll);Assert.Equal(twoRoll,targets[1].Accuracy!.Value.Roll);Assert.Equal(oracle.Capture(),random.Capture());
    }
    [Fact]
    public void HowlCertainSelfDropBypassesAmuletButContraryAllyDropRemainsBlocked()
    {
        var battle=new BattleState(new[]{Mon(1,MoveId.Howl,60,126,ItemId.ClearAmulet),Mon(2),Mon(3,ability:126,held:ItemId.ClearAmulet),Mon(4)});var random=new Sfc32Random(38);
        var turn=battle.ResolveDoublesTurn(Choices(MoveId.Howl),ref random);var targets=turn.Actions.Single(a=>a.Actor==0).Result.PrimaryStatTargets!;
        Assert.Equal(new[]{0,2},targets.Select(t=>t.Target));Assert.True(targets[0].Effects[0].Applied);Assert.Equal(-1,targets[0].Effects[0].Changes![0].Delta);Assert.Equal(SecondaryEffectFailure.ItemBlocked,targets[1].Effects[0].Failure);
        Assert.Equal(5,turn.Participants[0].Stages[Stat.Attack]);Assert.Equal(39,turn.Participants[0].Member.Moves[0].CurrentPp);
    }
    [Fact]
    public void MixedBlockedAndSimpleRecipientsOnlyRollAccuracyForTheEligibleTarget()
    {
        var battle=new BattleState(new[]{Mon(1,MoveId.StringShot,60),Mon(2,ability:29),Mon(3),Mon(4,ability:86)});var random=new Sfc32Random(38);var oracle=random;for(int i=0;i<5;i++)oracle.Next16();byte roll=(byte)(100u*oracle.Next16()>>16);oracle.Next16();
        var turn=battle.ResolveDoublesTurn(Choices(MoveId.StringShot),ref random);var targets=turn.Actions.Single(a=>a.Actor==0).Result.PrimaryStatTargets!;
        Assert.Null(targets[0].Accuracy);Assert.Equal(SecondaryEffectFailure.AbilityBlocked,targets[0].Effects[0].Failure);Assert.Equal(roll,targets[1].Accuracy!.Value.Roll);Assert.Equal(-4,targets[1].Effects[0].Changes![0].Delta);Assert.Equal(2,turn.Participants[3].Stages[Stat.Speed]);Assert.Equal(oracle.Capture(),random.Capture());
    }
    [Fact]
    public void HowlSkipsPartnerFaintedEarlierInTheSameGlobalTurn()
    {
        var battle=new BattleState(new[]{Mon(1,MoveId.Howl),Mon(2,MoveId.ExtremeSpeed,60),Mon(3,hp:1),Mon(4)});var random=new Sfc32Random(38);
        var turn=battle.ResolveDoublesTurn([new(0,MoveId.Howl,0),new(1,MoveId.ExtremeSpeed,2),new(2,MoveId.WorkUp,2),new(3,MoveId.WorkUp,3)],ref random);
        var target=Assert.Single(turn.Actions.Single(a=>a.Actor==0).Result.PrimaryStatTargets!);Assert.Equal(0,target.Target);Assert.True(target.Effects[0].Applied);Assert.Equal(39,turn.Participants[0].Member.Moves[0].CurrentPp);Assert.Equal(30,turn.Participants[2].Member.Moves[0].CurrentPp);Assert.True(turn.Participants[2].Member.IsFainted);
    }
    [Fact]
    public void SleepCancelsTheWholeGroupBeforePpAndBeforeEitherRecipientChanges()
    {
        var sleeping=Mon(1,MoveId.Leer,60) with{Status=new(PrimaryStatusCondition.Sleep,0,3)};
        var battle=new BattleState(new[]{sleeping,Mon(2),Mon(3),Mon(4)});var random=new Sfc32Random(38);
        var turn=battle.ResolveDoublesTurn(Choices(MoveId.Leer),ref random);var action=turn.Actions.Single(a=>a.Actor==0).Result;
        Assert.False(action.Executed);Assert.Null(action.PrimaryStatTargets);Assert.Equal(30,turn.Participants[0].Member.Moves[0].CurrentPp);Assert.Equal(2,turn.Participants[0].Member.Status.SleepTurns);
        Assert.Equal(6,turn.Participants[1].Stages[Stat.Defense]);Assert.Equal(6,turn.Participants[3].Stages[Stat.Defense]);
    }
}
