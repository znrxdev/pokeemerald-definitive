using Emerald.Core;

namespace Emerald.Core.Tests;

public sealed class Sfc32RandomTests
{
    [Fact]
    public void SameSeedProducesSameSequence()
    {
        var left = new Sfc32Random(0x12345678);
        var right = new Sfc32Random(0x12345678);
        for (var i = 0; i < 64; i++) Assert.Equal(left.Next32(), right.Next32());
    }

    [Fact]
    public void DifferentSeedsDiverge()
    {
        var left = new Sfc32Random(1);
        var right = new Sfc32Random(2);
        Assert.NotEqual(left.Next32(), right.Next32());
    }
}
