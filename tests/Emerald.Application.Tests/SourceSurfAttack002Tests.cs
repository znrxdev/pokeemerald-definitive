using Emerald.Battle;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class SourceSurfAttack002Tests
{
    [Theory]
    [InlineData(0,-2,-47,48,112,1,0,true)]
    [InlineData(1,-4,-46,47,112,1,0,true)]
    [InlineData(4,-10,-43,44,112,3,1,true)]
    [InlineData(25,-52,-22,23,112,13,6,true)]
    [InlineData(48,-98,1,0,112,13,5,true)]
    [InlineData(109,-220,62,0,112,12,6,true)]
    [InlineData(132,-266,85,0,112,0,5,true)]
    [InlineData(133,-266,85,0,112,0,5,false)]
    [InlineData(134,0,0,0,112,0,5,false)]
    [InlineData(135,0,0,0,112,0,5,false)]
    public void PlayerTaskPassesRetainTheNativeScrollPaletteAndFade(
        int tick, int x, int y, int top, int bottom, int eva, int rotation, bool visible)
    {
        var frame = SourceSurfAttack002.Frame(0, tick);
        Assert.Equal(new SurfAttackFrame002(x, y, top, bottom, eva, 16 - eva, rotation, visible), frame);
    }

    [Theory]
    [InlineData(0,-222,255,0,1)]
    [InlineData(1,-220,254,1,1)]
    [InlineData(25,-172,230,25,13)]
    [InlineData(112,2,143,112,10)]
    public void OpponentTaskUsesItsOwnTilemapScrollAndGrowingWindow(int tick, int x, int y, int bottom, int eva)
    {
        var frame = SourceSurfAttack002.Frame(1, tick);
        Assert.Equal((x, y, 0, bottom, eva), (frame.X, frame.Y, frame.Top, frame.Bottom, frame.Eva));
    }

    [Fact]
    public void SharedPlaybackUsesTheWholeSourceClipAndTheDelayedSound()
    {
        Assert.Equal(136, MoveVisualRules003.Duration(MoveId.Surf));
        Assert.Equal("Surf", MoveVisualRules003.Family(MoveId.Surf));
        Assert.Equal(26, SourceSurfAttack002.SoundTick);
        Assert.Equal("SE_M_SURF", SourceSurfAttack002.Sound);
        Assert.Equal(SourceSurfAttack002.Frame(0, 135), SourceSurfAttack002.Frame(0, 500));
        Assert.Throws<ArgumentOutOfRangeException>(() => SourceSurfAttack002.Frame(2, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => SourceSurfAttack002.Frame(0, -1));
    }
}
