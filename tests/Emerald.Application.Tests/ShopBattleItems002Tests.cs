using Emerald.Battle;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class ShopBattleItems002Tests
{
    private static PartyPokemon Member(uint identity,MoveId move,ushort hp=79) =>
        PartyPokemon.Create(identity,new(SpeciesId.Mudkip,30,21760,NatureId.Hardy,IndividualValues.Max,new(),67),
            [new((int)move,MoveCatalog.Get(move).Pp,MoveCatalog.Get(move).Pp)],currentHp:hp);
    private static void Press(EncounterBattleMenu067 menu,CampaignBattleCommand command) =>
        Assert.True(menu.Handle(menu.Snapshot.ExecutionId,menu.Snapshot.Revision,command));

    [Theory]
    [InlineData(ItemId.SuperPotion,79,null)]
    [InlineData(ItemId.XAttack,20,Stat.Attack)]
    [InlineData(ItemId.XDefense,20,Stat.Defense)]
    [InlineData(ItemId.XSpeed,20,Stat.Speed)]
    public void PurchasedItemsUseTheOriginalBattleBagAndTheSharedWildResponse(ItemId item,ushort hp,Stat? stat)
    {
        var party=new PartyState([Member(1,MoveId.Tackle,20)]);
        party.SelectActive(0);
        var state=new ApplicationGameState(party,new Sfc32Random(1).Capture(),new(5000),InventoryState.CreateSourcePockets133());
        Assert.True(new CampaignItemServices001(state).Buy([item],item,1).Accepted);
        var encounter=new EncounterBattleSession067("shop-item002",state,Member(2,MoveId.Withdraw),new(0,0,false));
        var menu=new EncounterBattleMenu067(encounter);
        Press(menu,CampaignBattleCommand.Right);
        Press(menu,CampaignBattleCommand.Confirm);
        Assert.Equal("Bag",menu.Snapshot.Bag005!.Page);
        Assert.Equal(item,Assert.Single(menu.Snapshot.Bag005.Items).Id);
        Press(menu,CampaignBattleCommand.Confirm);
        Assert.Equal(new[]{"USE","CANCEL"},menu.Snapshot.Bag005!.Entries);
        Press(menu,CampaignBattleCommand.Confirm);
        if (stat is null)
        {
            Assert.Equal("Target",menu.Phase);
            Press(menu,CampaignBattleCommand.Confirm);
        }
        else Assert.Equal("Message",menu.Phase);
        var result=Assert.Single(menu.Results);
        Assert.True(result.Accepted,result.Reason);
        Assert.True(result.Turn!.Value.Opponent.Executed);
        Assert.False(result.Turn.Value.Player.Executed);
        Assert.Equal(hp,party.Active!.CurrentHp);
        Assert.Equal(hp,encounter.Battle.PlayerHp);
        Assert.Equal(0,state.Inventory.Count(item));
        Assert.Equal(MoveCatalog.Get(MoveId.Tackle).Pp,party.Active.Moves[0].CurrentPp);
        Assert.Equal(39,encounter.Battle.OpponentPp[MoveId.Withdraw]);
        Assert.Equal(20u,state.RandomState.Counter);
        if(stat is {} changed)Assert.Equal((byte)8,encounter.Battle.PlayerStages[changed]);
        Assert.Equal(item,result.Turn.Value.PlayerItem002!.Item);
    }

    [Fact]
    public void CappedStatUseStaysInTheBagAndLeavesPartyInventoryAndRngUntouched()
    {
        var party=new PartyState([Member(1,MoveId.Tackle,20)]);
        party.SelectActive(0);
        var state=new ApplicationGameState(party,new Sfc32Random(1).Capture(),new(5000),InventoryState.CreateSourcePockets133());
        Assert.True(state.Inventory.TryAdd(ItemId.XAttack,4));
        var battle=new EncounterBattleSession067("capped-item002",state,Member(2,MoveId.Withdraw),new(0,0,false));
        var menu=new EncounterBattleMenu067(battle);
        Press(menu,CampaignBattleCommand.Right);
        for(int i=0;i<3;i++)
        {
            Press(menu,CampaignBattleCommand.Confirm);
            Press(menu,CampaignBattleCommand.Confirm);
            Press(menu,CampaignBattleCommand.Confirm);
            Assert.Equal("Message",menu.Phase);
            Press(menu,CampaignBattleCommand.Confirm);
        }
        Assert.Equal(12,battle.Battle.PlayerStages[Stat.Attack]);
        var random=state.RandomState;
        var before=party.Active;
        Press(menu,CampaignBattleCommand.Confirm);
        Press(menu,CampaignBattleCommand.Confirm);
        Press(menu,CampaignBattleCommand.Confirm);
        Assert.Equal("Bag",menu.Phase);
        var notice=menu.Snapshot.Bag005!;
        Assert.Equal("Notice",notice.Page);
        Assert.Equal("It won't have any effect.",Assert.Single(notice.Details));
        Assert.False(menu.Results.Last().Accepted);
        Assert.Equal(1,state.Inventory.Count(ItemId.XAttack));
        Assert.Same(before,party.Active);
        Assert.Equal(random,state.RandomState);
        Assert.Equal(37,battle.Battle.OpponentPp[MoveId.Withdraw]);
        Press(menu,CampaignBattleCommand.Cancel);
        Assert.Equal("Bag",menu.Snapshot.Bag005!.Page);
    }

    [Fact]
    public void SuperPotionFromTheSameBagWorksInTheFieldAndPreservesItsOwner()
    {
        var party=new PartyState([Member(1,MoveId.Tackle,20)]);
        party.SelectActive(0);
        var state=new ApplicationGameState(party,new Sfc32Random(1).Capture(),new(3000),InventoryState.CreateSourcePockets133());
        var rng=state.RandomState;
        Assert.True(new CampaignItemServices001(state).Buy([ItemId.SuperPotion],ItemId.SuperPotion,2).Accepted);
        var menu=new CampaignMenuSession001(state,()=>true);
        menu.OpenField();
        void Command(CampaignMenuCommand001 command)=>Assert.True(menu.Handle(menu.Snapshot.Revision,command));
        while(menu.Snapshot.Entries[menu.Snapshot.Selection]!="BAG")Command(CampaignMenuCommand001.Down);
        Command(CampaignMenuCommand001.Confirm);
        Command(CampaignMenuCommand001.Confirm);
        Command(CampaignMenuCommand001.Confirm);
        Command(CampaignMenuCommand001.Confirm);
        Assert.Equal("Notice",menu.Page);
        Assert.Equal("Bag",menu.Snapshot.ParentPage);
        Assert.Equal(79,party.Active!.CurrentHp);
        Assert.Equal(1,state.Inventory.Count(ItemId.SuperPotion));
        Assert.Equal(rng,state.RandomState);
        Assert.Same(party,state.Party);
    }
}
