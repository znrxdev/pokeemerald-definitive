using Xunit;

namespace Emerald.Application.Tests;

public sealed class SourceStarterVisual008Tests
{
    [Theory]
    [InlineData(0,0,60,64,16,20)]
    [InlineData(0,7,88,64,128,160)]
    [InlineData(0,15,120,64,256,320)]
    [InlineData(1,7,120,74,128,160)]
    [InlineData(1,12,120,64,208,260)]
    [InlineData(2,7,152,64,128,160)]
    [InlineData(2,15,120,64,256,320)]
    [InlineData(2,100,120,64,256,320)]
    public void RevealMatchesSourcePositionsAndTwoIndependentAffineTables(int mon,int tick,int x,int y,int scale,int circle)
        =>Assert.Equal((x,y,scale,circle),SourceStarterVisual008.Reveal(mon,tick));

    [Theory]
    [InlineData(0,1)][InlineData(3,1)][InlineData(4,0)][InlineData(8,2)]
    [InlineData(31,0)][InlineData(32,0)][InlineData(63,0)][InlineData(64,1)]
    [InlineData(72,0)][InlineData(80,2)][InlineData(120,0)][InlineData(127,0)]
    [InlineData(128,1)]
    public void BallCycleUsesTheOriginalFourAndEightTickIntervalsAndLongPause(int tick,int expected)
        =>Assert.Equal(expected,SourceStarterVisual008.BallFrame(tick));

    [Theory]
    [InlineData(0,0,60,32)][InlineData(1,16,120,64)][InlineData(2,48,180,24)]
    [InlineData(0,64,60,32)]
    public void HandUsesOriginalSineAmplitudeAndFourAngleUnitsPerTick(int mon,int tick,int x,int y)
        =>Assert.Equal((x,y),SourceStarterVisual008.Hand(mon,tick));

    [Fact]
    public void InvalidProjectionInputsDoNotCreateASelectionOrACompetingClock()
    {
        Assert.Throws<ArgumentOutOfRangeException>(()=>SourceStarterVisual008.Ball(3));
        Assert.Throws<ArgumentOutOfRangeException>(()=>SourceStarterVisual008.BallFrame(-1));
        Assert.Throws<ArgumentOutOfRangeException>(()=>SourceStarterVisual008.Hand(0,-1));
    }
}
