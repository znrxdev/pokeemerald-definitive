using Xunit;

namespace Emerald.Application.Tests;

public sealed class ShinyPresentation002Tests
{
    [Theory]
    [InlineData(59,0)][InlineData(60,0)][InlineData(61,1)][InlineData(65,3)]
    [InlineData(76,7)][InlineData(77,8)][InlineData(93,2)][InlineData(94,1)]
    [InlineData(97,1)][InlineData(98,0)]
    public void SourceOamPrecedesTasksAndKeepsTheCircleTailAfterTheControllerCanFinish(int frame,int count)
        =>Assert.Equal(count,SourceShinyPresentation002.Stars(frame).Count);

    [Fact]
    public void FirstCircleAndDiagonalUseTheLiteralSourceOffsetsAndSizes()
    {
        Assert.Equal(new SourceShinyStar002(0,16,0,24),Assert.Single(SourceShinyPresentation002.Stars(61)));
        var fifth=SourceShinyPresentation002.Stars(65);
        Assert.Equal(new SourceShinyStar002(0,16,22,9),fifth.Single(star=>star.Ordinal==0));
        Assert.Equal(new SourceShinyStar002(1,16,-27,27),fifth.Single(star=>star.Ordinal==1));
        Assert.Equal(new SourceShinyStar002(2,8,0,24),fifth.Single(star=>star.Ordinal==2));
        var ninth=SourceShinyPresentation002.Stars(69);
        Assert.Equal(new SourceShinyStar002(0,16,16,-17),ninth.Single(star=>star.Ordinal==0));
        Assert.Equal(new SourceShinyStar002(8,8,-10,22),Assert.Single(SourceShinyPresentation002.Stars(97)));
    }

    [Fact]
    public void BallParticlesDelaySpawnsWithoutResettingTheSixtyFrameTimer()
    {
        Assert.Empty(SourceShinyPresentation002.Stars(80,80));
        Assert.Equal(new SourceShinyStar002(0,16,0,24),Assert.Single(SourceShinyPresentation002.Stars(81,80)));
        Assert.Equal(114,SourceShinyPresentation002.ControllerReadyFrame(80));
        Assert.Equal(118,SourceShinyPresentation002.RenderEndFrame(80));
        Assert.Equal(94,SourceShinyPresentation002.ControllerReadyFrame());
        Assert.Equal(98,SourceShinyPresentation002.RenderEndFrame());
    }
}
