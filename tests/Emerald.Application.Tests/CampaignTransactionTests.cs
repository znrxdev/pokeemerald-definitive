using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class CampaignTransactionTests
{
    [Fact]
    public void DiscardRejectsAReplacedSelectionAndKeepsTheExactStackOnRollback()
    {
        var session = LegalNewGameTests.New();
        LegalNewGameTests.SettleTruck(session);
        var state = session.GameState;
        var items = new CampaignItemServices001(state);
        var bag = state.Inventory;
        Assert.True(bag.TryAdd(ItemId.Potion, 1000));
        Assert.True(bag.TryAdd(ItemId.Repel, 1));
        var stacks = bag.StackSnapshot();
        var checkpoint = state.CaptureBattleRollback();

        Assert.False(items.TossBag("POCKET_ITEMS", 2, ItemId.Potion, 1).Accepted);
        Assert.False(items.TossBag("POCKET_ITEMS", 1, ItemId.Potion, 0).Accepted);
        Assert.Equal(stacks, bag.StackSnapshot());
        Assert.True(items.TossBag("POCKET_ITEMS", 1, ItemId.Potion, 1).Accepted);
        Assert.Equal(999, bag.PocketStacks("POCKET_ITEMS")[0].Quantity);

        state.RestoreBattleRollback(checkpoint);
        Assert.Same(bag, state.Inventory);
        Assert.Equal(stacks, state.Inventory.StackSnapshot());
    }
}
