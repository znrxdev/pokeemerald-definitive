namespace Emerald.Core.Tests;

public sealed class CampaignBagCompatibility002Tests
{
    private const string Previous="54079739468A444165C0C949067B0680740845415B7CABAE98D609AAB404AB80";
    private const string CampaignR13="33CF600538A9D865733998345C912BDE9CCB30E8A06C9CCA814C95E4A5CCA030";
    [Fact]
    public void PreviousCampaignProfileRetainsItsPilesAndAddsNoBerryOnLoad()
    {
        var before=new InventoryCheckpoint(30,new(){[ItemId.OrangeMail]=1,[ItemId.Potion]=1000,[ItemId.OranBerry]=9})
        {SourcePocketProfile133=CampaignR13,SourceStacks008=[new(ItemId.Potion,999),new(ItemId.Potion,1),new(ItemId.OrangeMail,1),new(ItemId.OranBerry,9)]};
        var bag=InventoryState.FromCheckpoint(before);
        Assert.Equal(before.SourceStacks008,bag.StackSnapshot());
        Assert.Equal(0,bag.Count((ItemId)514));
        Assert.NotEqual(CampaignR13,bag.CaptureCheckpoint().SourcePocketProfile133);
        Assert.True(bag.TryAdd((ItemId)514,999));
        Assert.False(bag.TryAdd((ItemId)514,1));
        Assert.Equal(new InventoryStack((ItemId)514,999),bag.PocketStacks("POCKET_BERRIES")[^1]);
        var restored=InventoryState.FromCheckpoint(bag.CaptureCheckpoint());
        Assert.Equal(bag.StackSnapshot(),restored.StackSnapshot());
    }
    [Theory][InlineData(Previous)][InlineData(CampaignR13)]
    public void HistoricalProfilesMayNotClaimTheMissingCheriAlias(string fingerprint)
    {
        var checkpoint=new InventoryCheckpoint(30,new(){[(ItemId)514]=1}){SourcePocketProfile133=fingerprint};
        Assert.Throws<InvalidDataException>(()=>InventoryState.FromCheckpoint(checkpoint));
        checkpoint=checkpoint with{Items=new(){[ItemId.Potion]=1},SourceStacks008=[new((ItemId)514,1)]};
        Assert.Throws<InvalidDataException>(()=>InventoryState.FromCheckpoint(checkpoint));
    }

    [Fact]
    public void AcceptedOldBagKeepsItsPhysicalPilesAndOnlyNewSavesUseTheExtension()
    {
        var before=new InventoryCheckpoint(30,new(){[ItemId.Potion]=1000,[ItemId.PokeBall]=2})
        {
            SourcePocketProfile133=Previous,
            SourceStacks008=[new(ItemId.Potion,999),new(ItemId.Potion,1),new(ItemId.PokeBall,2)]
        };
        var inventory=InventoryState.FromCheckpoint(before);
        Assert.Equal(before.SourceStacks008,inventory.StackSnapshot());
        Assert.NotEqual(Previous,inventory.CaptureCheckpoint().SourcePocketProfile133);
        Assert.Equal(0,inventory.Count(ItemId.EscapeRope));
        Assert.Equal(0,inventory.Count(ItemId.OrangeMail));
        Assert.True(inventory.TryAdd(ItemId.EscapeRope,1));
        Assert.True(inventory.TryAdd(ItemId.OrangeMail,2));
        var restored=InventoryState.FromCheckpoint(inventory.CaptureCheckpoint());
        Assert.Equal(inventory.StackSnapshot(),restored.StackSnapshot());
    }

    [Theory]
    [InlineData(ItemId.EscapeRope)][InlineData(ItemId.OrangeMail)]
    public void PreviousProfileCannotClaimAnUnrepresentedIdentity(ItemId item)
    {
        var checkpoint=new InventoryCheckpoint(30,new(){[item]=1})
        {SourcePocketProfile133=Previous};
        Assert.Throws<InvalidDataException>(()=>InventoryState.FromCheckpoint(checkpoint));
        checkpoint=checkpoint with
        {
            Items=new(){[ItemId.Potion]=1},
            SourceStacks008=[new(item,1)]
        };
        Assert.Throws<InvalidDataException>(()=>InventoryState.FromCheckpoint(checkpoint));
    }

    [Fact]
    public void UnknownFingerprintNeverAcquiresTheCurrentClassification()
    {
        var checkpoint=InventoryState.CreateSourcePockets().CaptureCheckpoint() with
        {SourcePocketProfile133=new('A',64)};
        Assert.Throws<InvalidDataException>(()=>InventoryState.FromCheckpoint(checkpoint));
    }
}
