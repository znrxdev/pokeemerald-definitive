using Emerald.Core;
namespace Emerald.Battle.Tests;

public sealed class SideProtection067Tests
{
    private static PartyPokemon Mon(uint id,MoveId move,SpeciesId species=SpeciesId.Mudkip,ushort? hp=null,MoveId? second=null)
    {
        var moves=second is{} other?new[]{move,other}:new[]{move};
        return PartyPokemon.Create(id,new(species,30,ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,30),NatureId.Hardy,IndividualValues.Max,new(),0),moves.Select(m=>new MoveState((int)m,MoveCatalog.Get(m).Pp,MoveCatalog.Get(m).Pp)),currentHp:hp);
    }
    private static BattleState Single(PartyPokemon a,PartyPokemon b)
    {
        var s=new BattleState(a.Pokemon,b.Pokemon,a.Moves.Select(m=>(MoveId)m.MoveId),b.Moves.Select(m=>(MoveId)m.MoveId));
        s.SwitchPlayer(a);s.SwitchOpponent(b);return s;
    }
    [Theory][InlineData(MoveId.WideGuard,MoveId.Swift,true)][InlineData(MoveId.WideGuard,MoveId.Growl,true)][InlineData(MoveId.WideGuard,MoveId.Tackle,false)][InlineData(MoveId.QuickGuard,MoveId.QuickAttack,true)][InlineData(MoveId.QuickGuard,MoveId.ExtremeSpeed,true)][InlineData(MoveId.QuickGuard,MoveId.Tackle,false)]
    public void SideGuardUsesNativeTargetOrChosenPriorityInsteadOfBlockingEveryAttack(MoveId guard,MoveId attack,bool blocked)
    {
        var s=Single(Mon(1,guard,SpeciesId.Treecko),Mon(2,attack));var rng=new Sfc32Random(1);var turn=s.ResolveTurn(guard,ref rng,attack);
        Assert.True(turn.Player.Protection!.Success);Assert.Equal(3,BattleSourceRules.Priority(guard));Assert.Equal(blocked,turn.Opponent.BlockedByProtection);
        Assert.False(s.PlayerVolatile.Protected);Assert.Equal(MoveCatalog.Get(guard).Pp-1,s.PlayerPp[guard]);
        if(blocked){Assert.Equal(73,s.PlayerHp);Assert.Null(turn.Opponent.Accuracy);Assert.Equal(21u,rng.Capture().Counter);}
        else Assert.True(s.PlayerHp<73);
    }
    [Theory][InlineData(MoveId.WideGuard)][InlineData(MoveId.QuickGuard)]
    public void ConsecutiveGuardPreservesSampleEvenWhenFailureIsIgnoredAndProtectSharesTheChain(MoveId guard)
    {
        var s=Single(Mon(1,guard,SpeciesId.Treecko,second:MoveId.Protect),Mon(2,MoveId.Withdraw));var rng=new Sfc32Random(1);
        s.ResolveTurn(guard,ref rng,MoveId.Withdraw);var second=s.ResolveTurn(guard,ref rng,MoveId.Withdraw);
        Assert.True(second.Player.Protection!.Success);Assert.Equal(3,second.Player.Protection.Denominator);Assert.NotNull(second.Player.Protection.Sample);Assert.Equal(second.Player.Protection.Before.Counter+1,second.Player.Protection.After.Counter);
        var third=s.ResolveTurn(MoveId.Protect,ref rng,MoveId.Withdraw);Assert.Equal(2,third.Player.Protection!.UsesBefore);Assert.Equal(9,third.Player.Protection.Denominator);Assert.False(third.Player.Protection.ConsecutiveFailureIgnored);
    }
    [Fact] public void GuaranteedConsecutiveGuardStillFailsWhenLastToMove()
    {
        var s=Single(Mon(1,MoveId.QuickGuard),Mon(2,MoveId.WideGuard,SpeciesId.Treecko));var rng=new Sfc32Random(1);var turn=s.ResolveTurn(MoveId.QuickGuard,ref rng,MoveId.WideGuard);
        Assert.True(turn.Opponent.Protection!.Success);Assert.False(turn.Player.Protection!.Success);Assert.Null(turn.Player.Protection.Sample);Assert.Equal("LastToMove",turn.Player.Protection.Reason);Assert.Equal(14,s.PlayerPp[MoveId.QuickGuard]);
    }
    [Fact] public void WideGuardAlsoStopsAnAlliedSpreadAttackWithoutProtectingTheOppositeSide()
    {
        var s=new BattleState(new[]{Mon(1,MoveId.WideGuard,SpeciesId.Treecko),Mon(2,MoveId.Withdraw),Mon(3,MoveId.BrutalSwing),Mon(4,MoveId.Withdraw)});var rng=new Sfc32Random(1);
        var turn=s.ResolveDoublesTurn([new(0,MoveId.WideGuard,0),new(1,MoveId.Withdraw,1),new(2,MoveId.BrutalSwing,1),new(3,MoveId.Withdraw,3)],ref rng);var hits=turn.Actions.Single(a=>a.Actor==2).Result.SpreadTargets!;
        Assert.True(hits.Single(h=>h.Target==0).Protected);Assert.Equal(73,turn.Participants[0].Member.CurrentHp);Assert.All(hits.Where(h=>h.Target!=0),h=>Assert.True(h.HpAfter<h.HpBefore));
    }
    [Fact] public void SideProtectionSurvivesTheCastersFaintUntilTurnEndAndThenExpires()
    {
        var s=new BattleState(new[]{Mon(1,MoveId.WideGuard,SpeciesId.Treecko,1),Mon(2,MoveId.Tackle,SpeciesId.Zigzagoon,second:MoveId.Withdraw),Mon(3,MoveId.Withdraw),Mon(4,MoveId.Swift)});var rng=new Sfc32Random(1);
        var first=s.ResolveDoublesTurn([new(0,MoveId.WideGuard,0),new(1,MoveId.Tackle,0),new(2,MoveId.Withdraw,2),new(3,MoveId.Swift,0)],ref rng);
        Assert.Equal(0,first.Participants[0].Member.CurrentHp);Assert.Equal(79,first.Participants[2].Member.CurrentHp);Assert.True(Assert.Single(first.Actions.Single(a=>a.Actor==3).Result.SpreadTargets!).Protected);
        var second=s.ResolveDoublesTurn([new(1,MoveId.Withdraw,1),new(2,MoveId.Withdraw,2),new(3,MoveId.Swift,2)],ref rng);
        Assert.False(Assert.Single(second.Actions.Single(a=>a.Actor==3).Result.SpreadTargets!).Protected);Assert.True(second.Participants[2].Member.CurrentHp<79);
    }
    [Fact] public void SwitchingResetsThePokemonsConsecutiveChain()
    {
        var s=Single(Mon(1,MoveId.WideGuard,SpeciesId.Treecko),Mon(2,MoveId.Withdraw));var rng=new Sfc32Random(1);s.ResolveTurn(MoveId.WideGuard,ref rng,MoveId.Withdraw);s.SwitchPlayer(Mon(3,MoveId.QuickGuard,SpeciesId.Treecko));var turn=s.ResolveTurn(MoveId.QuickGuard,ref rng,MoveId.Withdraw);Assert.Equal(0,turn.Player.Protection!.UsesBefore);Assert.Null(turn.Player.Protection.Sample);
    }
}
