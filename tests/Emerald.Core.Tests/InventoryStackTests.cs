using System.Text.Json;
using Emerald.Core;

namespace Emerald.Core.Tests;

public sealed class InventoryStackTests
{
    [Fact]
    public void BagAndPcFillEarlierPartialStacksBeforeAllocatingAnotherSlot()
    {
        InventoryStack[] initial = [new(ItemId.PokeBall, 998), new(ItemId.GreatBall, 3), new(ItemId.PokeBall, 997)];
        var bag = InventoryState.CreateSourcePockets();
        var pc = new PcItemStorage();
        bag.RestoreStacks(initial);
        pc.RestoreInPlace(initial);
        Assert.True(bag.TryAdd(ItemId.PokeBall, 4));
        Assert.True(pc.TryAdd(ItemId.PokeBall, 4));
        InventoryStack[] expected = [new(ItemId.PokeBall, 999), new(ItemId.GreatBall, 3),
            new(ItemId.PokeBall, 999), new(ItemId.PokeBall, 1)];
        Assert.Equal(expected, pc.Snapshot());
        Assert.Equal(expected, bag.StackSnapshot());
        var json = JsonSerializer.Serialize(bag.CaptureCheckpoint());
        using var document = JsonDocument.Parse(json);
        Assert.Equal(4, document.RootElement.GetProperty("SourceStacks008").GetArrayLength());
        Assert.NotNull(document.RootElement.GetProperty("SourcePocketProfile133").GetString());
        var restored = InventoryState.FromCheckpoint(JsonSerializer.Deserialize<InventoryCheckpoint>(json)!);
        Assert.Equal(expected, restored.StackSnapshot());
        Assert.Throws<InvalidDataException>(() => pc.RestoreInPlace([null!]));
        Assert.Equal(expected, pc.Snapshot());
    }
}
