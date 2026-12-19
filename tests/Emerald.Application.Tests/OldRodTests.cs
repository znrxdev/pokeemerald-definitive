using Emerald.Core;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class OldRodTests
{
    [Fact]
    public void OldRodIsACampaignKeyItemAndSurvivesBagReload()
    {
        var item = ItemCatalog.ResolveRuntimeId("ITEM_OLD_ROD");
        Assert.Equal((ItemId)709, item);
        Assert.True(ItemCatalog.IsDefined(item));
        Assert.Contains(item, ItemCatalog.DefinedItems);
        var definition = CampaignItemServices.Describe(item);
        Assert.Equal("Old Rod", definition.Name);
        Assert.Equal("POCKET_KEY_ITEMS", definition.Pocket);
        var inventory = InventoryState.CreateSourcePockets();
        Assert.True(inventory.TryAdd(item, 1));
        Assert.Equal(1, InventoryState.FromCheckpoint(inventory.CaptureCheckpoint()).Count(item));
    }

    [Fact]
    public void OldRodDeliveryUsesTheExistingCampaignBagService()
    {
        var world = new WorldState("MAP_ROUTE101", 6, 13, Facing.Left, LegalNewGameTests.Content().Maps);
        var state = ApplicationGameState.Empty(42);
        var service = new AuthoredPartyEvents(state, world, new(state.Party));
        var item = ItemCatalog.ResolveRuntimeId("ITEM_OLD_ROD");
        Assert.True(service.TryGiveItem((ushort)item, 1, bufferGift: true));
        Assert.Equal(1, state.Inventory.Count(item));
        Assert.Equal("Old Rod", world.TextVariables["STR_VAR_2"]);
        Assert.Equal("KEY ITEMS", world.TextVariables["STR_VAR_3"]);
    }
}
