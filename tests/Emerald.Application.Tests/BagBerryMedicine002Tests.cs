using Emerald.Battle;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class BagBerryMedicine002Tests
{
    private static PartyPokemon Member(uint id,MoveId move=MoveId.Tackle,ushort hp=20)=>PartyPokemon.Create(id,
        new(SpeciesId.Mudkip,30,21760,NatureId.Hardy,IndividualValues.Max,new(),67),
        [new((int)move,MoveCatalog.Get(move).Pp,MoveCatalog.Get(move).Pp)],currentHp:hp) with{OriginalTrainerId=99};

    private static ApplicationGameState State(ItemId berry)
    {
        var member=Member(1);
        if(berry==ItemId.PechaBerry)member=member with{Status=new(PrimaryStatusCondition.ToxicPoison,6)};
        var party=new PartyState([member]);party.SelectActive(0);
        var state=new ApplicationGameState(party,new Sfc32Random(1).Capture(),inventory:InventoryState.CreateSourcePockets133());
        Assert.True(state.Inventory.TryAdd(berry,2));
        return state;
    }

    [Theory]
    [InlineData(ItemId.OranBerry,30)]
    [InlineData(ItemId.SitrusBerry,39)]
    [InlineData(ItemId.PechaBerry,20)]
    public void OriginalFieldBagUsesTheSharedMedicineAndKeepsIdentityPpAndRandom(ItemId berry,ushort hp)
    {
        var state=State(berry);
        var member=state.Party.Active!;
        var random=state.RandomState;
        var menu=new CampaignMenuSession001(state,()=>true);
        void Press(CampaignMenuCommand001 c)=>Assert.True(menu.Handle(menu.Snapshot.Revision,c));
        menu.OpenField();
        while(menu.Snapshot.Entries[menu.Snapshot.Selection]!="BAG")Press(CampaignMenuCommand001.Down);
        Press(CampaignMenuCommand001.Confirm);
        while(menu.Snapshot.Pocket!=3)Press(CampaignMenuCommand001.Right);
        Press(CampaignMenuCommand001.Confirm);
        Assert.Equal(new[]{"USE","GIVE","TOSS","CANCEL"},menu.Snapshot.Entries);
        Press(CampaignMenuCommand001.Confirm);
        Assert.Equal("ItemTarget",menu.Page);
        Press(CampaignMenuCommand001.Confirm);
        Assert.Equal("Notice",menu.Page);
        Assert.Equal("Bag",menu.Snapshot.ParentPage);
        Assert.Equal(hp,state.Party.Active!.CurrentHp);
        Assert.Equal(PrimaryStatusCondition.None,state.Party.Active.Status.Condition);
        Assert.Equal(member,state.Party.Active with{CurrentHp=20,Status=member.Status});
        Assert.Equal(1,state.Inventory.Count(berry));
        Assert.Equal(random,state.RandomState);
    }

    [Theory]
    [InlineData(ItemId.OranBerry,30)]
    [InlineData(ItemId.SitrusBerry,39)]
    [InlineData(ItemId.PechaBerry,20)]
    public void OriginalWildBagExposesUseAndCommitsOneOpposingAction(ItemId berry,ushort hp)
    {
        var state=State(berry);
        var encounter=new EncounterBattleSession067("berry-medicine002",state,Member(2,MoveId.Withdraw,79),new(0,0,false));
        var menu=new EncounterBattleMenu067(encounter);
        void Press(CampaignBattleCommand c)=>Assert.True(menu.Handle(menu.Snapshot.ExecutionId,menu.Snapshot.Revision,c));
        Press(CampaignBattleCommand.Right);Press(CampaignBattleCommand.Confirm);
        while(menu.Snapshot.Bag005!.Pocket!=3)Press(CampaignBattleCommand.Right);
        Assert.Equal(berry,Assert.Single(menu.Snapshot.Bag005!.Items).Id);
        Press(CampaignBattleCommand.Confirm);
        Assert.Equal(new[]{"USE","CANCEL"},menu.Snapshot.Bag005!.Entries);
        Press(CampaignBattleCommand.Confirm);Press(CampaignBattleCommand.Confirm);
        var result=Assert.Single(menu.Results);
        Assert.True(result.Accepted,result.Reason);
        Assert.True(result.Turn!.Value.Opponent.Executed);
        Assert.False(result.Turn.Value.Player.Executed);
        Assert.Equal(hp,state.Party.Active!.CurrentHp);
        Assert.Equal(hp,encounter.Battle.PlayerHp);
        Assert.Equal(PrimaryStatusCondition.None,encounter.Battle.PlayerPersistentStatus.Condition);
        Assert.Equal(PrimaryStatusCondition.None,state.Party.Active.Status.Condition);
        Assert.Equal(1,state.Inventory.Count(berry));
        Assert.Equal(35,state.Party.Active.Moves[0].CurrentPp);
        Assert.Equal(39,encounter.Battle.OpponentPp[MoveId.Withdraw]);
        // Independent src/random.c SFC32 seed1, 16 warm-ups plus three draws.
        Assert.Equal(new Sfc32State(194465194,3056105906,2349964327,20,1),state.RandomState);
        Assert.Equal(berry,result.Turn.Value.PlayerItem002!.Item);
    }
}
