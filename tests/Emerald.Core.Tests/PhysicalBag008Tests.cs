using Emerald.Core;
using Xunit;

namespace Emerald.Core.Tests;

public sealed class PhysicalBag008Tests
{
    [Fact]
    public void OrdinaryItemsUsePhysicalPilesAndOnePocketCapacityAcrossDifferentItems()
    {
        var bag = InventoryState.CreateSourcePockets133();
        Assert.True(bag.TryAdd(ItemId.PokeBall, 1000));
        Assert.True(bag.TryAdd(ItemId.PremierBall, 2));
        Assert.Equal(new[] { new InventoryStack008(ItemId.PokeBall,999),
            new InventoryStack008(ItemId.PokeBall,1), new InventoryStack008(ItemId.PremierBall,2) },
            bag.PocketStacks008("POCKET_POKE_BALLS"));
        Assert.Equal(1000, bag.Count(ItemId.PokeBall));
        // The Premier row occupies a complete physical slot, including its
        // unused quantity capacity: those 997 spaces cannot hold Poke Balls.
        Assert.Equal(15*999-1000, bag.FreeSpaceForItem133(ItemId.PokeBall));
        Assert.True(bag.RequiresStackSave008);
        Assert.True(bag.TryRemovePocketStack008("POCKET_POKE_BALLS", 1, 1));
        Assert.Equal(999, bag.Count(ItemId.PokeBall));
        Assert.Equal(2, bag.StackSnapshot008().Count);
        Assert.True(bag.TryAdd(ItemId.PokeBall, 100));
        Assert.Equal(3, bag.StackSnapshot008().Count);
        var prior = bag.CaptureCheckpoint104();
        Assert.False(bag.TryAdd(ItemId.PokeBall, 16000));
        Assert.Equal(prior.SourceStacks008, bag.CaptureCheckpoint104().SourceStacks008);
    }

    [Fact]
    public void BagSnapshotsPreservePhysicalOrderAndQuantityAfterReorderingDuplicateRows()
    {
        var bag = InventoryState.CreateSourcePockets133();
        bag.TryAdd(ItemId.Potion, 1000);
        bag.TryAdd(ItemId.Antidote, 2);
        bag.ReorderSourceStacks008("POCKET_ITEMS", [1,2,0]);
        var original = bag.CaptureCheckpoint104();
        var restored = InventoryState.FromCheckpoint104(original);
        Assert.Equal(new[] { new InventoryStack008(ItemId.Potion,1),
            new InventoryStack008(ItemId.Antidote,2), new InventoryStack008(ItemId.Potion,999) },
            restored.StackSnapshot008());
        Assert.True(restored.TryRemovePocketStack008("POCKET_ITEMS",2,100));
        Assert.Equal(900, restored.Count(ItemId.Potion));
        restored.RestoreCheckpointInPlace008(original);
        Assert.Equal(original.SourceStacks008, restored.StackSnapshot008());
    }

    [Fact]
    public void OldCountsCannotInventPhysicalPilesAndMalformedPilesAreRejectedAtomically()
    {
        var old = new InventoryCheckpoint104(30, new() { [ItemId.Potion] = 1000 })
        { SourcePocketProfile133 = InventoryState.CreateSourcePockets133().CaptureCheckpoint104().SourcePocketProfile133 };
        Assert.Throws<InvalidDataException>(() => InventoryState.FromCheckpoint104(old));
        var bag = InventoryState.CreateSourcePockets133();
        bag.TryAdd(ItemId.Potion, 3);
        Assert.Throws<InvalidDataException>(() => bag.RestoreStacks008([new(ItemId.Potion,1000)]));
        Assert.Throws<InvalidDataException>(() => bag.RestoreStacks008(
            Enumerable.Repeat(new InventoryStack008(ItemId.PokeBall,1),17).ToArray()));
        Assert.Equal(3, bag.Count(ItemId.Potion));
        Assert.False(bag.RequiresStackSave008);
    }
}
