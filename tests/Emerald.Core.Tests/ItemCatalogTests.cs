using Emerald.Core;

namespace Emerald.Core.Tests;

public sealed class ItemCatalogTests
{
    [Fact]
    public void GeneratedItemCatalogPreservesSourceParameters()
    {
        Assert.Equal(532, ItemCatalog.ValidatedMetadata.Count);
        var ball = ItemCatalog.Get(1);
        Assert.Equal("POKE_BALL", ball.Identifier);
        Assert.Equal("Poké Ball", ball.Name);
        Assert.Equal((uint)200, ball.Price);
        Assert.Equal("POCKET_POKE_BALLS", ball.Pocket);
    }

    [Theory]
    [InlineData("POKE_BALL", ItemId.PokeBall)]
    [InlineData("ITEM_ORAN_BERRY", ItemId.OranBerry)]
    [InlineData("sitrus-berry", ItemId.SitrusBerry)]
    [InlineData("ANTIDOTE", ItemId.Antidote)]
    [InlineData("AWAKENING", ItemId.Awakening)]
    [InlineData("ITEM_MYSTIC_WATER", ItemId.MysticWater)]
    [InlineData("ITEM_POISON_BARB", ItemId.PoisonBarb)]
    public void RuntimeItemResolverAcceptsSourceIdentifierForms(string identifier, ItemId expected)
    {
        Assert.True(ItemCatalog.TryResolveRuntimeId(identifier, out var actual));
        Assert.Equal(expected, actual);
        Assert.Equal(expected, ItemCatalog.ResolveRuntimeId(identifier));
    }

    [Fact]
    public void RuntimeItemResolverRejectsValidatedMetadataWithoutAnExecutableIdentity()
    {
        Assert.Contains(ItemCatalog.ValidatedMetadata.Values,item=>item.Identifier=="HEAL_BALL");
        Assert.False(ItemCatalog.TryResolveRuntimeId("HEAL_BALL", out _));
        Assert.Throws<NotSupportedException>(() => ItemCatalog.ResolveRuntimeId("HEAL_BALL"));
    }

    [Fact]
    public void CompleteSpeciesCatalogIsAdditiveAndSourceBacked()
    {
        Assert.Equal(218, CompleteSpeciesCatalog.ValidatedSpeciesCount);
        Assert.Equal(2598, CompleteSpeciesCatalog.ValidatedLearnsetEntryCount);
        Assert.Equal("Mudkip", CompleteSpeciesCatalog.ValidatedMetadata[258].Name);
        Assert.Contains(CompleteSpeciesCatalog.ValidatedMetadata.Values, x => x.Identifier == "TREECKO");
    }
}
