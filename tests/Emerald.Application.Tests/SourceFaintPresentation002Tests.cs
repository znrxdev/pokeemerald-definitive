using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class SourceFaintPresentation002Tests
{
    [Theory]
    [InlineData(SpeciesId.Zigzagoon, 15, 81, 83)] // 80 + backYOffset 6.
    [InlineData(SpeciesId.Taillow, 14, 80, 82)] // 80 + backYOffset 15.
    [InlineData(SpeciesId.Marshtomp, 16, 82, 84)] // 80 + backYOffset 3.
    public void PlayerSlidesFivePixelsUntilTheCenterExceeds160(SpeciesId species, int steps, int destroy, int print)
    {
        var fall = new SourceFaintPresentation002(species, true);
        Assert.Equal(steps, fall.Steps);
        Assert.Equal(destroy, fall.DestroyTick);
        Assert.Equal(print, fall.Duration);
        Assert.Equal(new(0, 64, 64, true), fall.At(65));
        Assert.Equal(new(5, 64, 64, true), fall.At(66));
        Assert.Equal(new(steps * 5, 64, 64, true), fall.At(destroy - 1));
        Assert.Equal(new(steps * 5, 64, 64, false), fall.At(destroy));
        Assert.False(fall.At(print - 1).Visible);
    }

    [Theory]
    [InlineData(SpeciesId.Ralts, 7, 81, 84)] // frontYOffset 12.
    [InlineData((SpeciesId)279, 8, 83, 86)] // Pelipper frontYOffset 2.
    public void OpponentClearsOneEightPixelStripEveryOtherCallback(SpeciesId species, int strips, int destroy, int print)
    {
        var fall = new SourceFaintPresentation002(species, false);
        Assert.Equal(strips, fall.Steps);
        Assert.Equal(destroy, fall.DestroyTick);
        Assert.Equal(print, fall.Duration);
        Assert.Equal(new(0, strips * 8, strips * 8, true), fall.At(66));
        Assert.Equal(new(8, (strips - 1) * 8, strips * 8, true), fall.At(67));
        Assert.Equal(fall.At(67), fall.At(68));
        Assert.Equal(new(16, (strips - 2) * 8, strips * 8, true), fall.At(69));
        Assert.Equal(new(strips * 8, 0, strips * 8, true), fall.At(destroy - 1));
        Assert.False(fall.At(destroy).Visible);
    }

    [Fact]
    public void WallyPlayerDoesNotAcquireTheGenericFallOrFaintEffect()
    {
        var fall = new SourceFaintPresentation002(SpeciesId.Zigzagoon, true, true);
        Assert.Equal(66, fall.Duration);
        for (int tick = 0; tick < 66; tick++) Assert.Equal(new(0, 64, 64, true), fall.At(tick));
        Assert.False(new SourceFaintPresentation002(SpeciesId.Ralts, false, true).WallyPlayer);
    }

    [Fact]
    public void UnreviewedSpeciesAndSamplesOutsideTheClipAreRejected()
    {
        Assert.Throws<NotSupportedException>(() => new SourceFaintPresentation002((SpeciesId)1, true));
        var fall = new SourceFaintPresentation002(SpeciesId.Ralts, false);
        Assert.Throws<ArgumentOutOfRangeException>(() => fall.At(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => fall.At(84));
    }
}
