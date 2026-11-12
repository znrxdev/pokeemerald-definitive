using Xunit;

namespace Emerald.Core.Tests;

public sealed class PokedexWaterHistory002Tests
{
    [Theory]
    [InlineData(183, false)]
    [InlineData(183, true)]
    [InlineData(118, false)]
    [InlineData(118, true)]
    [InlineData(72, false)]
    [InlineData(72, true)]
    [InlineData(279, false)]
    [InlineData(279, true)]
    public void SourceWaterSpeciesRetainTheirActualSeenAndCaughtHistory(ushort id, bool caught)
    {
        // Literal IDs from the verified Route102/103/Petalburg water projection.
        Assert.True(SpeciesCatalog.TryGetMetadata(id, out var metadata));
        Assert.Equal(id, metadata.Id);
        var species = (SpeciesId)id;
        var checkpoint = new PokedexCheckpoint105(true, [species], caught ? [species] : []);
        var restored = PokedexState.FromCheckpoint105(checkpoint);
        Assert.True(restored.Obtained);
        Assert.Equal(checkpoint.Seen, restored.Seen.Order().ToArray());
        Assert.Equal(checkpoint.Caught, restored.Caught.Order().ToArray());
        Assert.Equal(checkpoint.Seen, restored.CaptureCheckpoint105().Seen);
        Assert.Equal(checkpoint.Caught, restored.CaptureCheckpoint105().Caught);
    }

    [Fact]
    public void WaterMetadataDoesNotAuthorizeUnknownIdsDuplicatesOrInventedSeenHistory()
    {
        var marill = (SpeciesId)183;
        foreach (var invalid in new[]
        {
            new PokedexCheckpoint105(true, [(SpeciesId)0], []),
            new PokedexCheckpoint105(true, [(SpeciesId)65535], []),
            new PokedexCheckpoint105(true, [marill, marill], []),
            new PokedexCheckpoint105(true, [marill], [marill, marill]),
            new PokedexCheckpoint105(true, [], [marill])
        })
            Assert.Throws<InvalidDataException>(() => PokedexState.FromCheckpoint105(invalid));
    }
}
