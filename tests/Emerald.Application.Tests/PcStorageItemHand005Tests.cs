using Emerald.Core;
using Xunit;
using static Emerald.Application.CampaignMenuCommand001;

namespace Emerald.Application.Tests;

public sealed class PcStorageItemHand005Tests
{
    [Fact]
    public void MoveItemsSwitchesTheHandWithoutUsingBagAndBReturnsItOnceAfterConfirmation()
    {
        var session=LegalNewGameTests.New();
        LegalNewGameTests.SettleTruck(session);
        PartyPokemon Mon(uint id,ItemId item)=>PartyPokemon.Create(id,
            new(SpeciesId.Mudkip,5,135,NatureId.Hardy,default,default,67),[new(33,3,56)],heldItem:item);
        var first=Mon(1,ItemId.Potion);
        var other=Mon(2,ItemId.Awakening);
        var storage=session.GameState.CampaignServices005!.Storage;
        storage.PlaceFromPc005(new(0,0),first);
        storage.PlaceFromPc005(new(0,1),other);
        var menu=session.Events!.Menus001!;
        Assert.False(menu.Execute("move-items-test","StorageMenu"));
        var random=session.GameState.RandomState;
        void Press(CampaignMenuCommand001 key=Confirm)=>Assert.True(menu.Handle(menu.Snapshot.Revision,key));
        void FinishMotion(){while(menu.Snapshot.Storage?.ItemMotion is not null)menu.TickSourceUi005();}
        var initialBag=session.GameState.Inventory.Count(ItemId.Awakening);
        Press(Down);Press(Down);Press(Down);Press();
        Press();
        Assert.Equal(new[]{"TAKE","BAG","INFO","CANCEL"},menu.Snapshot.Storage!.Actions);
        Press(Down);Press(Down);Press();
        Assert.Equal(0,menu.Snapshot.Storage!.ItemInfo!.Columns);
        Press(Cancel); // Opening cannot be interrupted.
        for (int i=0; i<21; i++) menu.TickSourceUi005();
        Assert.Equal(21,menu.Snapshot.Storage!.ItemInfo!.Columns);
        Assert.Equal("Restores the HP of\na Pokémon by\n20 points.",menu.Snapshot.Storage.ItemInfo.Description);
        Assert.Equal(first,storage.Get(new(0,0)));
        Press(Right);
        for (int i=0; i<21; i++) menu.TickSourceUi005();
        Assert.Null(menu.Snapshot.Storage!.ItemInfo);
        Assert.Equal(0,menu.Snapshot.Storage.Position);
        Assert.Equal(random,session.GameState.RandomState);
        Press(Select);
        Assert.True(menu.Snapshot.Storage!.QuickAction);
        Press();
        Assert.Equal(ItemId.Potion,menu.Snapshot.Storage!.ItemHand!.Item);
        Assert.Equal(StorageItemMotionKind005.Take,menu.Snapshot.Storage.ItemMotion!.Kind);
        FinishMotion();
        Assert.Empty(menu.Snapshot.Storage!.Actions);
        Press(Select);
        Assert.False(menu.Snapshot.Storage!.QuickAction);
        Press(Right);Press();
        Assert.Equal(new[]{"SWITCH","CANCEL"},menu.Snapshot.Storage!.Actions);
        Press();
        Assert.Equal(ItemId.Potion,storage.Get(new(0,1))!.HeldItem);
        Assert.Equal(ItemId.Awakening,menu.Snapshot.Storage!.ItemHand!.Item);
        Assert.Equal(StorageItemMotionKind005.Switch,menu.Snapshot.Storage.ItemMotion!.Kind);
        Assert.Null(menu.Snapshot.Storage.Notice);
        FinishMotion();
        Assert.Equal(initialBag,session.GameState.Inventory.Count(ItemId.Awakening));
        Press(); // Acknowledge Changed to Awakening.
        Press(Cancel);Assert.True(menu.Snapshot.Storage!.ItemHand!.Yes);
        Press(Cancel);Assert.False(menu.Snapshot.Storage!.ItemHand!.PutInBag);
        Assert.Equal(initialBag,session.GameState.Inventory.Count(ItemId.Awakening));
        Press(Cancel);Press();
        Assert.Equal(StorageItemMotionKind005.PutAway,menu.Snapshot.Storage!.ItemMotion!.Kind);
        FinishMotion();
        Assert.Null(menu.Snapshot.Storage!.ItemHand);
        Assert.Null(storage.Get(new(0,0))!.HeldItem);
        Assert.Equal(initialBag+1,session.GameState.Inventory.Count(ItemId.Awakening));
        Assert.Equal(first,storage.Get(new(0,0))! with{HeldItem=ItemId.Potion});
        Assert.Equal(other,storage.Get(new(0,1))! with{HeldItem=ItemId.Awakening});
        Assert.Equal(random,session.GameState.RandomState);
    }
}
