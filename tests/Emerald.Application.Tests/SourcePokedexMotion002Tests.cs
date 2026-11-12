using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class SourcePokedexMotion002Tests
{
    // Literal Q8.8 source vectors. /64 and /256 truncate signed values toward zero.
    [Theory]
    [InlineData(0,0)][InlineData(1,0)][InlineData(2,1)][InlineData(4,2)]
    [InlineData(8,4)][InlineData(12,2)][InlineData(16,0)][InlineData(17,0)]
    [InlineData(18,-1)][InlineData(24,-4)][InlineData(31,0)][InlineData(32,0)]
    public void ArrowUsesSourceSignedDivisionAndThirtyTwoTickCycle(int tick,int down)
    {
        Assert.Equal(down,SourcePokedexMotion002.ArrowOffset(tick,true));
        Assert.Equal(-down,SourcePokedexMotion002.ArrowOffset(tick,false));
        Assert.Equal(down,SourcePokedexMotion002.ArrowOffset(tick+32,true));
    }
    [Theory]
    [InlineData(-1,0,27,362)][InlineData(0,0,80,256)][InlineData(1,0,133,362)]
    [InlineData(0,4,94,261)][InlineData(0,8,108,277)][InlineData(0,16,133,362)]
    [InlineData(0,-2,73,258)][InlineData(2,-2,155,2621)]
    public void CarouselUsesTheSourceSineAndReciprocalAffineScale(int delta,int offset,int y,int scale)
    {
        var p=SourcePokedexMotion002.Carousel(delta,offset);
        Assert.True(p.Visible);Assert.Equal(y,p.CenterY);Assert.Equal(scale,p.AffineY);
    }
    [Theory][InlineData(-2)][InlineData(2)][InlineData(3)]
    public void CarouselHidesAnglesAtOrOutsideSixtyFour(int row)
        =>Assert.False(SourcePokedexMotion002.Carousel(row,0).Visible);
    [Theory]
    [InlineData(64,0,-40,80,0,256)][InlineData(64,1,40,80,0,-256)]
    [InlineData(80,0,-36,65,-97,236)][InlineData(80,1,36,95,97,-236)]
    public void OriginalObjWindowPoseHasNativePositionAndMatrix(int rotation,int half,int x,int y,int cos,int sin)
        =>Assert.Equal(new PokedexWheelPose002(x,y,cos,sin),SourcePokedexMotion002.Wheel(rotation,half));
    [Fact]
    public void WindowSamplesTheOriginalMaskInsideItsFixedDestinationBox()
    {
        var pose=SourcePokedexMotion002.Wheel(64,1);
        Assert.True(pose.TrySourcePixel(40,80,out int x,out int y));Assert.Equal((16,16),(x,y));
        Assert.True(pose.TrySourcePixel(55,95,out x,out y));Assert.Equal((1,31),(x,y));
        Assert.False(pose.TrySourcePixel(56,80,out _,out _));
        Assert.False(pose.TrySourcePixel(40,96,out _,out _));
    }
    [Fact]
    public void WheelFollowsEachPartialScrollAndWrapsAsAnEightBitSourceAngle()
    {
        Assert.Equal(64,SourcePokedexMotion002.WheelRotation(0,0));
        Assert.Equal(64,SourcePokedexMotion002.WheelRotation(1,16));
        Assert.Equal(66,SourcePokedexMotion002.WheelRotation(1,14));
        Assert.Equal(80,SourcePokedexMotion002.WheelRotation(1,0));
        Assert.Equal(80,SourcePokedexMotion002.WheelRotation(17,0));
    }
    [Fact]
    public void PageClockResetsOnReentryAndDoesNotAdvanceBehindAnInfoPage()
    {
        var history=new PokedexState();history.Grant();history.RegisterCaught(SpeciesId.Mudkip);
        var before=history.CaptureCheckpoint105();
        var dex=new PokedexSession002(PokedexCatalog002.Original,()=>history,()=>false);
        Assert.True(dex.Open());Assert.Equal(0,dex.Snapshot.ListAnimationTick002);
        for(int i=0;i<35;i++)dex.Tick();
        Assert.Equal(3,dex.Snapshot.ListAnimationTick002);
        Assert.True(dex.Handle(dex.Snapshot.Revision,PokedexCommand002.Right));
        for(int i=0;i<16;i++)dex.Tick();
        // Select a seen entry through a source numerical list with unknown gaps.
        while(dex.Snapshot.Rows[dex.Snapshot.Selection].Seen==false)
        {
            Assert.True(dex.Handle(dex.Snapshot.Revision,PokedexCommand002.Down));
            for(int i=0;i<8;i++)dex.Tick();
        }
        Assert.True(dex.Handle(dex.Snapshot.Revision,PokedexCommand002.Confirm));
        int stopped=dex.Snapshot.ListAnimationTick002;
        for(int i=0;i<80;i++)dex.Tick();
        Assert.Equal(stopped,dex.Snapshot.ListAnimationTick002);
        Assert.True(dex.Handle(dex.Snapshot.Revision,PokedexCommand002.Cancel));
        for(int i=0;i<50;i++)dex.Tick();
        Assert.Null(dex.Snapshot.InfoTransition002);
        Assert.Equal(0,dex.Snapshot.ListAnimationTick002);
        Assert.Equal(before.Seen,history.CaptureCheckpoint105().Seen);
        Assert.Equal(before.Caught,history.CaptureCheckpoint105().Caught);
    }
}
