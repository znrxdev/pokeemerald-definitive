using System.Text.Json.Nodes;
using Emerald.Core;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class FieldItemContext002Tests
{
    private static void Press(CampaignMenuSession001 menu,CampaignMenuCommand001 command)=>
        Assert.True(menu.Handle(menu.Snapshot.Revision,command));

    private static void SelectUse(CampaignMenuSession001 menu,ItemId item)
    {
        menu.OpenField();
        while(menu.Snapshot.Entries[menu.Snapshot.Selection]!="BAG")Press(menu,CampaignMenuCommand001.Down);
        Press(menu,CampaignMenuCommand001.Confirm);
        if(item==ItemId.EscapeRope)Press(menu,CampaignMenuCommand001.Left);
        Assert.Equal(item,Assert.Single(menu.Snapshot.Items).Id);
        Press(menu,CampaignMenuCommand001.Confirm);
    }

    [Theory]
    [InlineData(ItemId.XAttack)][InlineData(ItemId.XDefense)][InlineData(ItemId.XSpeed)]
    public void BattleOnlyItemsUseDadsAdviceWithoutAPokemonPickerOrConsumption(ItemId item)
    {
        var session=LegalNewGameTests.New();LegalNewGameTests.SettleTruck(session);
        Assert.True(session.GameState.Inventory.TryAdd(item,1));
        var random=session.GameState.RandomState;
        var menu=session.Events!.Menus001!;
        SelectUse(menu,item);Press(menu,CampaignMenuCommand001.Confirm);
        Assert.Equal("Notice",menu.Page);
        Assert.Equal("Bag",menu.Snapshot.ParentPage);
        Assert.Equal("DAD's advice…\nHOENN, there's a time and place for\neverything!",menu.Snapshot.FullFieldNotice002);
        Assert.Equal(1,session.GameState.Inventory.Count(item));
        Assert.Empty(session.Party.Slots.OfType<PartyPokemon>());
        Assert.Equal(random,session.GameState.RandomState);
        session.Events.TickFieldMenuFrame005(); // Instant text uses the same World UI tick.
        Assert.Equal("HOENN, there's a time and place for\neverything!",menu.Snapshot.Details[0]);
        Press(menu,CampaignMenuCommand001.Confirm);
        Assert.Equal("Bag",menu.Page);
    }

    [Fact]
    public void EscapeRopeRejectsSourceNonEscapingMapsWithoutChangingWorldOrInventory()
    {
        var content=LegalNewGameTests.Content();
        foreach(var map in content.Maps.Maps)
        {
            var world=new WorldState(map.Id,2,2,Facing.Down,content.Maps);
            world.SetPlayerIdentity("MAY",1);
            var state=ApplicationGameState.Empty(7);
            Assert.True(state.Inventory.TryAdd(ItemId.EscapeRope,1));
            var random=state.RandomState;
            var before=world.Snapshot();
            var menu=new WorldEventSession(world,new(),content.Events,state).Menus001!;
            SelectUse(menu,ItemId.EscapeRope);Press(menu,CampaignMenuCommand001.Confirm);
            Assert.Equal("Notice",menu.Page);
            Assert.Contains("MAY, there's a time and place for",menu.Snapshot.FullFieldNotice002!);
            Assert.Equal(before.Position,world.Position);
            Assert.Equal(random,state.RandomState);
            Assert.Equal(1,state.Inventory.Count(ItemId.EscapeRope));
        }
    }

    [Fact]
    public void EscapeEnabledMapRemainsExplicitlyUnsupportedBeforeChangingState()
    {
        var content=LegalNewGameTests.Content();
        var source=content.Maps.Find("MAP_INSIDE_OF_TRUCK")!;
        var header=JsonNode.Parse(source.OriginalHeaderJson)!;
        header["allow_escaping"]=true;
        var map=source with{OriginalHeaderJson=header.ToJsonString()};
        var maps=new WorldMapCatalogue([map]);
        var world=new WorldState(map.Id,2,2,Facing.Down,maps);
        var state=ApplicationGameState.Empty(7);
        state.Inventory.TryAdd(ItemId.EscapeRope,1);
        var random=state.RandomState;
        var menu=new WorldEventSession(world,new(),content.Events,state).Menus001!;
        SelectUse(menu,ItemId.EscapeRope);
        Assert.Throws<NotSupportedException>(()=>menu.Handle(menu.Snapshot.Revision,CampaignMenuCommand001.Confirm));
        Assert.Equal(1,state.Inventory.Count(ItemId.EscapeRope));
        Assert.Equal(random,state.RandomState);
        Assert.Equal("BagAction",menu.Page);
    }
}
