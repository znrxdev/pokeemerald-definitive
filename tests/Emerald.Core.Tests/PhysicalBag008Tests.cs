using Emerald.Core;
using Xunit;

namespace Emerald.Core.Tests;

public sealed class PhysicalBag008Tests
{
    [Fact]
    public void OrdinaryItemsUsePhysicalPilesAndOnePocketCapacityAcrossDifferentItems()
    {
        var bag = InventoryState.CreateSourcePockets();
        Assert.True(bag.TryAdd(ItemId.PokeBall, 1000));
        Assert.True(bag.TryAdd(ItemId.PremierBall, 2));
        Assert.Equal(new[] { new InventoryStack(ItemId.PokeBall,999),
            new InventoryStack(ItemId.PokeBall,1), new InventoryStack(ItemId.PremierBall,2) },
            bag.PocketStacks("POCKET_POKE_BALLS"));
        Assert.Equal(1000, bag.Count(ItemId.PokeBall));
        // The Premier row occupies a complete physical slot, including its
        // unused quantity capacity: those 997 spaces cannot hold Poke Balls.
        Assert.Equal(15*999-1000, bag.FreeSpaceForItem(ItemId.PokeBall));
        Assert.True(bag.RequiresStackSave);
        Assert.True(bag.TryRemovePocketStack("POCKET_POKE_BALLS", 1, 1));
        Assert.Equal(999, bag.Count(ItemId.PokeBall));
        Assert.Equal(2, bag.StackSnapshot().Count);
        Assert.True(bag.TryAdd(ItemId.PokeBall, 100));
        Assert.Equal(3, bag.StackSnapshot().Count);
        var prior = bag.CaptureCheckpoint();
        Assert.False(bag.TryAdd(ItemId.PokeBall, 16000));
        Assert.Equal(prior.SourceStacks008, bag.CaptureCheckpoint().SourceStacks008);
    }

    [Fact]
    public void BagSnapshotsPreservePhysicalOrderAndQuantityAfterReorderingDuplicateRows()
    {
        var bag = InventoryState.CreateSourcePockets();
        bag.TryAdd(ItemId.Potion, 1000);
        bag.TryAdd(ItemId.Antidote, 2);
        bag.ReorderSourceStacks("POCKET_ITEMS", [1,2,0]);
        var original = bag.CaptureCheckpoint();
        var restored = InventoryState.FromCheckpoint(original);
        Assert.Equal(new[] { new InventoryStack(ItemId.Potion,1),
            new InventoryStack(ItemId.Antidote,2), new InventoryStack(ItemId.Potion,999) },
            restored.StackSnapshot());
        Assert.True(restored.TryRemovePocketStack("POCKET_ITEMS",2,100));
        Assert.Equal(900, restored.Count(ItemId.Potion));
        restored.RestoreCheckpointInPlace(original);
        Assert.Equal(original.SourceStacks008, restored.StackSnapshot());
    }

    [Fact]
    public void OldCountsCannotInventPhysicalPilesAndMalformedPilesAreRejectedAtomically()
    {
        var old = new InventoryCheckpoint(30, new() { [ItemId.Potion] = 1000 })
        { SourcePocketProfile133 = InventoryState.CreateSourcePockets().CaptureCheckpoint().SourcePocketProfile133 };
        Assert.Throws<InvalidDataException>(() => InventoryState.FromCheckpoint(old));
        var bag = InventoryState.CreateSourcePockets();
        bag.TryAdd(ItemId.Potion, 3);
        Assert.Throws<InvalidDataException>(() => bag.RestoreStacks([new(ItemId.Potion,1000)]));
        Assert.Throws<InvalidDataException>(() => bag.RestoreStacks(
            Enumerable.Repeat(new InventoryStack(ItemId.PokeBall,1),17).ToArray()));
        Assert.Equal(3, bag.Count(ItemId.Potion));
        Assert.False(bag.RequiresStackSave);
    }
}
