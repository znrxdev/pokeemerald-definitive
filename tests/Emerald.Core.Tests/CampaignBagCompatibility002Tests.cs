namespace Emerald.Core.Tests;

public sealed class CampaignBagCompatibility002Tests
{
    private const string Previous="54079739468A444165C0C949067B0680740845415B7CABAE98D609AAB404AB80";

    [Fact]
    public void AcceptedOldBagKeepsItsPhysicalPilesAndOnlyNewSavesUseTheExtension()
    {
        var before=new InventoryCheckpoint104(30,new(){[ItemId.Potion]=1000,[ItemId.PokeBall]=2})
        {
            SourcePocketProfile133=Previous,
            SourceStacks008=[new(ItemId.Potion,999),new(ItemId.Potion,1),new(ItemId.PokeBall,2)]
        };
        var inventory=InventoryState.FromCheckpoint104(before);
        Assert.Equal(before.SourceStacks008,inventory.StackSnapshot008());
        Assert.NotEqual(Previous,inventory.CaptureCheckpoint104().SourcePocketProfile133);
        Assert.Equal(0,inventory.Count(ItemId.EscapeRope));
        Assert.Equal(0,inventory.Count(ItemId.OrangeMail));
        Assert.True(inventory.TryAdd(ItemId.EscapeRope,1));
        Assert.True(inventory.TryAdd(ItemId.OrangeMail,2));
        var restored=InventoryState.FromCheckpoint104(inventory.CaptureCheckpoint104());
        Assert.Equal(inventory.StackSnapshot008(),restored.StackSnapshot008());
    }

    [Theory]
    [InlineData(ItemId.EscapeRope)][InlineData(ItemId.OrangeMail)]
    public void PreviousProfileCannotClaimAnUnrepresentedIdentity(ItemId item)
    {
        var checkpoint=new InventoryCheckpoint104(30,new(){[item]=1})
        {SourcePocketProfile133=Previous};
        Assert.Throws<InvalidDataException>(()=>InventoryState.FromCheckpoint104(checkpoint));
        checkpoint=checkpoint with
        {
            Items=new(){[ItemId.Potion]=1},
            SourceStacks008=[new(item,1)]
        };
        Assert.Throws<InvalidDataException>(()=>InventoryState.FromCheckpoint104(checkpoint));
    }

    [Fact]
    public void UnknownFingerprintNeverAcquiresTheCurrentClassification()
    {
        var checkpoint=InventoryState.CreateSourcePockets133().CaptureCheckpoint104() with
        {SourcePocketProfile133=new('A',64)};
        Assert.Throws<InvalidDataException>(()=>InventoryState.FromCheckpoint104(checkpoint));
    }
}
