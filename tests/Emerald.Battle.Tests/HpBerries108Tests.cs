using Emerald.Core;
using Xunit;
namespace Emerald.Battle.Tests;

public sealed class HpBerries108Tests
{
    private static PersistentPokemon Mon(ushort ability=0)=>new(SpeciesId.Mudkip,30,21760,NatureId.Hardy,IndividualValues.Max,new(),ability);
    private static PartyPokemon Member(uint id,ushort hp=79,ushort ability=0,ItemId? item=null)=>PartyPokemon.Create(id,Mon(ability),[new((int)MoveId.Withdraw,40,40)],currentHp:hp,heldItem:item);
    private static BattleState State(PartyPokemon user,PartyPokemon foe)
    {var battle=new BattleState(user.Pokemon,foe.Pokemon,[MoveId.Withdraw],[MoveId.Withdraw]);battle.SwitchPlayer(user);battle.SwitchOpponent(foe);return battle;}
    [Theory][InlineData(39,0,58,true)][InlineData(40,0,40,false)][InlineData(79,0,79,false)][InlineData(1,0,20,true)][InlineData(39,103,39,false)][InlineData(39,247,77,true)]
    public void SitrusUsesFloorPercentThenRipenInsteadOfFixedHealOrRoundingTheDoubledPercent(ushort hp,ushort ability,ushort expected,bool consumed)
    {
        var state=State(Member(100,hp,ability,ItemId.SitrusBerry),Member(200));var random=new Sfc32Random(1);var before=random.Capture();state.ResolveEntryEvents067(ref random);
        Assert.Equal(expected,state.PlayerHp);Assert.Equal(consumed?null:ItemId.SitrusBerry,state.PlayerHeldItem);Assert.Equal(before,random.Capture());state.ResolveEntryEvents067(ref random);
        Assert.Equal(consumed?1:0,state.HpItemEvents097.Count);if(consumed)Assert.Equal(ItemId.SitrusBerry,Assert.Single(state.HpItemEvents097).Item);
    }
    [Theory][InlineData(0)][InlineData(1)][InlineData(2)][InlineData(3)]
    public void EachDoublesOwnerUsesTheSamePercentageCallbackAndPartyIdentity(int actor)
    {
        var members=Enumerable.Range(0,4).Select(i=>Member((uint)(100+i),i==actor?(ushort)39:(ushort)79,item:i==actor?ItemId.SitrusBerry:null)).ToArray();var state=new BattleState(members);var random=new Sfc32Random(7);var before=random.Capture();state.ResolveEntryEvents067(ref random);
        Assert.Equal(actor,Assert.Single(state.HpItemEvents097).Actor);Assert.Equal(58,state.ParticipantSnapshots()[actor].Member.CurrentHp);Assert.Equal((uint)(100+actor),state.ParticipantSnapshots()[actor].Member.Personality);Assert.Null(state.ParticipantSnapshots()[actor].Member.HeldItem);Assert.Equal(before,random.Capture());
    }
    [Fact]public void MixedOranSitrusOwnersConsumeOnceWithTheirOwnAmountsInOneEntryPhase()
    {
        var state=new BattleState([Member(100,39,item:ItemId.OranBerry),Member(200,39,item:ItemId.SitrusBerry),Member(300,39,item:ItemId.SitrusBerry),Member(400,39,item:ItemId.OranBerry)]);var random=new Sfc32Random(1);state.ResolveEntryEvents067(ref random);state.ResolveEntryEvents067(ref random);
        Assert.Equal(new ushort[]{49,58,58,49},state.ParticipantSnapshots().Select(p=>p.Member.CurrentHp));Assert.Equal(4,state.HpItemEvents097.Count);Assert.All(state.ParticipantSnapshots(),p=>Assert.Null(p.Member.HeldItem));
    }
    [Theory][InlineData(127)][InlineData(266)][InlineData(267)]public void OpposingUnnerveFamilyPreventsPercentageConsumption(ushort ability)
    {
        var state=State(Member(100,39,item:ItemId.SitrusBerry),Member(200,ability:ability));var random=new Sfc32Random(1);state.ResolveEntryEvents067(ref random);Assert.Equal(39,state.PlayerHp);Assert.Equal(ItemId.SitrusBerry,state.PlayerHeldItem);Assert.Empty(state.HpItemEvents097);
    }
    [Fact]public void PoisonCrossingThresholdConsumesAfterResidualWithoutExtraHealingRng()
    {
        var state=State(Member(100,44,item:ItemId.SitrusBerry) with{Status=new(PrimaryStatusCondition.Poison)},Member(200));var random=new Sfc32Random(1);state.ResolveTurn(MoveId.Withdraw,ref random,MoveId.Withdraw);
        Assert.Equal(54,state.PlayerHp);Assert.Null(state.PlayerHeldItem);Assert.Equal("Residual",Assert.Single(state.HpItemEvents097).Timing);
        // tie + held-parameter sampling +twoQuickDraw preparations +nextTie.
        Assert.Equal(new Sfc32State(3974640225,2084279995,3615146283,22,1),random.Capture());
    }
    [Theory][InlineData(139)][InlineData(167)][InlineData(256)][InlineData(291)]public void UnimplementedPercentageCompanionsRejectBeforeAnyEntryStateOrRng(ushort ability)
    {
        var state=new BattleState(Mon(ability),Mon(),[MoveId.Withdraw],[MoveId.Withdraw]);var random=new Sfc32Random(1);var before=random.Capture();
        Assert.Throws<NotSupportedException>(()=>state.SwitchPlayer(Member(100,39,ability,ItemId.SitrusBerry)));Assert.Equal(79,state.PlayerHp);Assert.Null(state.PlayerHeldItem);Assert.Equal(before,random.Capture());
    }
    [Fact]public void TrainerOwnersPersistPercentageConsumptionOnBothSides()
    {
        var players=new PartyState([Member(100,39,item:ItemId.SitrusBerry)]);players.SelectActive(0);var foe=new PartyState([Member(200,39,item:ItemId.SitrusBerry)]);foe.SelectActive(0);var initial=new Sfc32Random(1).Capture();
        var session=new TrainerBattleSession(players,new TrainerPartyProjection(foe,initial,initial,"Explicit private held-item ownership fixture"),new FirstAvailableDamagingMovePolicy());var random=new Sfc32Random(1);session.PrepareEntryEvents109(ref random);session.ResolveTurn(MoveId.Withdraw,ref random);
        Assert.Equal(58,players.Active!.CurrentHp);Assert.Equal(58,foe.Active!.CurrentHp);Assert.Null(players.Active.HeldItem);Assert.Null(foe.Active.HeldItem);Assert.Equal(2,session.Battle.HpItemEvents097.Count);
        Assert.Equal("SitrusBerry:slot=0:recovered=19",Assert.Single(session.ItemTrace));
    }
}
