using Xunit;

namespace Emerald.Application.Tests;

public sealed class SourcePokedexAreaGlow002Tests
{
    [Theory]
    [InlineData(1, 1, 16)]
    [InlineData(2, 1, 15)]
    [InlineData(16, 11, 11)]
    [InlineData(32, 16, 0)]
    [InlineData(48, 11, 11)]
    [InlineData(64, 0, 16)]
    [InlineData(65, 1, 16)]
    public void OriginalQ8SineAndAlternatingAnglesDriveHardwareBlend(int tick, int front, int back)
    {
        var glow = new SourcePokedexAreaGlow002(true, false);
        for (int i = 1; i < tick; i++) glow.Tick();
        Assert.Equal(new(tick, front, back, false, false), glow.Snapshot);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(12, false)]
    [InlineData(13, true)]
    [InlineData(25, true)]
    [InlineData(26, false)]
    [InlineData(39, true)]
    [InlineData(52, false)]
    [InlineData(65, true)]
    public void SpecialAreasFlashAfterThirteenCallbacks(int tick, bool visible)
    {
        var glow = new SourcePokedexAreaGlow002(false, true);
        for (int i = 1; i < tick; i++) glow.Tick();
        Assert.Equal(new(tick, 0, 16, visible, true), glow.Snapshot);
    }

    [Fact]
    public void MixedHabitatsAlternateTheFullGlowAndMarkerTasks()
    {
        var glow = new SourcePokedexAreaGlow002(true, true);
        for (int tick = 2; tick <= 193; tick++)
        {
            glow.Tick();
            if (tick == 64) Assert.Equal(new(64, 0, 16, false, true), glow.Snapshot);
            if (tick == 77) Assert.Equal(new(77, 0, 16, true, true), glow.Snapshot);
            if (tick == 116) Assert.Equal(new(116, 0, 16, false, false), glow.Snapshot);
            if (tick == 117) Assert.Equal(new(117, 1, 16, false, false), glow.Snapshot);
            if (tick == 193) Assert.Equal(new(193, 0, 16, true, true), glow.Snapshot);
        }
    }
}
