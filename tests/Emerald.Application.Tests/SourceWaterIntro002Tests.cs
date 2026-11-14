using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class SourceWaterIntro002Tests
{
    [Theory]
    [InlineData(0,80,81,240)]
    [InlineData(2,79,82,240)]
    [InlineData(32,49,112,240)]
    [InlineData(33,48,113,240)]
    [InlineData(34,44,117,238)]
    [InlineData(45,0,161,216)]
    [InlineData(152,0,161,2)]
    public void NativeWindowAndInitialSplitScanlinesMatchLiteralSourceVectors(
        int tick,int top,int bottom,int displacement)
    {
        foreach(var terrain in new[]{CampaignBattleTerrain002.Pond,CampaignBattleTerrain002.Water})
        {
            var frame=SourceWaterIntro002.Frame(terrain,tick);
            Assert.Equal(top,frame.Top);Assert.Equal(bottom,frame.Bottom);
            Assert.Equal(displacement,frame.Displacement);
            Assert.Equal(tick>=33,frame.SpritesReleased);
            Assert.True(frame.Bg1Visible);
        }
    }

    [Theory]
    [InlineData(0,6,0)]
    [InlineData(65,396,0)]
    [InlineData(66,402,-1)]
    [InlineData(121,732,-56)]
    [InlineData(152,918,-56)]
    public void PondKeepsItsThirtyTwoTickDelayThenScrollsOnePixel(int tick,int x,int y)
    {
        var frame=SourceWaterIntro002.Frame(CampaignBattleTerrain002.Pond,tick);
        Assert.Equal(x,frame.X);Assert.Equal(y,frame.Y);
        Assert.Equal(16,frame.Eva);Assert.Equal(0,frame.Evb);
    }

    [Theory]
    [InlineData(0,0)]
    [InlineData(30,-12)]
    [InlineData(45,-16)]
    [InlineData(60,-8)]
    [InlineData(75,0)]
    [InlineData(90,-4)]
    public void WaterUsesDegreeCosineAndSignedCTruncation(int tick,int y)
    {
        var frame=SourceWaterIntro002.Frame(CampaignBattleTerrain002.Water,tick);
        Assert.Equal((tick+1)*8,frame.X);Assert.Equal(y,frame.Y);
    }

    [Theory]
    [InlineData(65,16,0)]
    [InlineData(66,15,1)]
    [InlineData(70,14,2)]
    [InlineData(126,0,16)]
    public void WaterPackedAlphaCounterCrossfadesEveryFourTicks(int tick,int eva,int evb)
    {
        var frame=SourceWaterIntro002.Frame(CampaignBattleTerrain002.Water,tick);
        Assert.Equal(eva,frame.Eva);Assert.Equal(evb,frame.Evb);Assert.Equal(16,eva+evb);
    }

    [Fact]
    public void MapClearingAndRegisterResetAreSeparateAndStableAfterCompletion()
    {
        foreach(var terrain in new[]{CampaignBattleTerrain002.Pond,CampaignBattleTerrain002.Water})
        {
            Assert.False(SourceWaterIntro002.Frame(terrain,153).Bg1Visible);
            var final=SourceWaterIntro002.Frame(terrain,154);
            Assert.Equal(new WaterIntroFrame002(0,0,0,160,0,0,16,false,true),final);
            Assert.Equal(final,SourceWaterIntro002.Frame(terrain,900));
        }
    }

    [Theory]
    [InlineData(0,66,511)]
    [InlineData(0,121,456)]
    [InlineData(55,121,511)]
    [InlineData(56,121,0)]
    [InlineData(159,121,103)]
    public void PondVerticalAddressUsesTheNative512PixelScreenNotTheLoaded256PixelBlock(
        int y,int tick,int expected)
    {
        Assert.Equal(expected,SourceWaterIntro002.ForegroundSourceRow002(y,
            SourceWaterIntro002.Frame(CampaignBattleTerrain002.Pond,tick)));
    }

    private static CampaignBattleSnapshot View(CampaignBattleTerrain002 terrain)
        =>new("water-intro",0,"Actions",0,true,0,0,"Choose an action.",
            SpeciesId.Mudkip,SpeciesId.Treecko,30,30,79,79,79,79,[],null,new(1,2,3,4,1))
            {Terrain002=terrain,PlayerIdentity003=1,OpponentIdentity003=2};

    [Fact]
    public void OriginalBackgroundTaskContinuesWhileAppearanceWaitsForConfirmation()
    {
        var view=View(CampaignBattleTerrain002.Water);
        var visual=new BattleVisualPlayback003();visual.Observe(view,false);
        Assert.Equal(33,Assert.Single(visual.Pending,c=>c.Kind==BattleVisualKind003.SceneReveal).Duration);
        var entrance=Assert.Single(visual.Pending,c=>c.Kind==BattleVisualKind003.WildEntrance);
        Assert.Equal(190,entrance.Duration);Assert.NotNull(entrance.NativeWild002);Assert.Equal("",entrance.After.Message);
        Assert.Contains("appeared",Assert.Single(visual.Pending,c=>c.Kind==BattleVisualKind003.AppearanceMessage).After.Message);
        for(int t=0;t<500&&!visual.WaitingForConfirmation;t++)
        {
            visual.AdvanceSceneClock002();visual.Advance();
        }
        Assert.True(visual.WaitingForConfirmation);
        int messageTick=visual.Sample.Tick;
        for(int t=0;t<20;t++){visual.AdvanceSceneClock002();visual.Advance();}
        Assert.Equal(messageTick,visual.Sample.Tick);
        Assert.Equal(154,visual.Sample.WaterIntroTick002);
        Assert.False(SourceWaterIntro002.Frame(view.Terrain002,visual.Sample.WaterIntroTick002!.Value).Bg1Visible);
        Assert.Equal(view.RandomState,visual.Sample.Snapshot!.RandomState);
        Assert.True(visual.ConfirmMessage());visual.CompleteForTest();
        Assert.Equal(view,visual.Sample.Snapshot);
    }

    [Theory]
    [InlineData(CampaignBattleTerrain002.Water,137)]
    [InlineData(CampaignBattleTerrain002.Pond,137)]
    [InlineData(CampaignBattleTerrain002.Grass,137)]
    public void CryBoundaryFollowsTheApplicableSlideRatherThanTheRenderFps(
        CampaignBattleTerrain002 terrain,int tick)
    {
        var view=View(terrain);var boundary=new SourceCryBoundary001();
        var native=new SourceWildEntrance002(view.Opponent!.Value,view.OpponentIdentity003,true);
        var clip=new BattleVisualEvent003(1,BattleVisualKind003.WildEntrance,1,native.Duration,view,view){NativeWild002=native};
        var before=new BattleVisualSample003(view,clip,tick-1,true,BattleTransition003.Slice,null,0);
        Assert.Null(boundary.ObserveSendOut(before));
        var cue=boundary.ObserveSendOut(before with{Tick=tick});
        Assert.NotNull(cue);Assert.NotNull(cue!.Cue);
        Assert.Null(boundary.ObserveSendOut(before with{Tick=tick+1}));
    }
}
