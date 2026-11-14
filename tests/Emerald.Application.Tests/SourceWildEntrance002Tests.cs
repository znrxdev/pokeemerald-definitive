using Emerald.Application;
using Emerald.Core;
using Xunit;

public sealed class SourceWildEntrance002Tests
{
    [Fact]
    public void SourceWildSlidesTwoPixelsThenReleasesShadeBeforeItsSingleFrontRequest()
    {
        var source=new SourceWildEntrance002(SpeciesId.Wurmple,5,true);
        Assert.Equal(new(-240,0,10,null),source.At(0));
        Assert.Equal(new(-238,0,10,null),source.At(1));
        Assert.Equal(new(-2,0,10,null),source.At(119));
        Assert.Equal(new(0,0,10,null),source.At(120));
        Assert.Equal(new(0,0,10,-110),source.At(121));
        Assert.Equal(8,source.At(123).Palette);
        Assert.Equal(0,source.At(132).Palette);
        Assert.Equal(-5,source.At(142).HealthboxOffset);
        Assert.Equal(0,source.At(143).HealthboxOffset);
        Assert.Null(source.FrameResourceAt(136,false,false));
        Assert.Equal(137,SourceWildEntrance002.CryTick);
        Assert.Equal(138,SourceWildEntrance002.FirstMotion);
    }

    [Fact]
    public void FullScopedCatalogHasSingleFrontTracksAndScenesOffKeepsTheWildSlide()
    {
        foreach(var id in SourceBattleAppearance002.Original.Select(row=>(SpeciesId)row.Species).Distinct())
        {
            var source=new SourceWildEntrance002(id,5,true);
            Assert.True(source.Duration>source.MotionEnd);
            Assert.Equal(0,source.At(source.Duration).Palette);
            var disabled=new SourceWildEntrance002(id,5,false);
            Assert.Equal(144,disabled.Duration);
            Assert.Null(disabled.FrameResourceAt(148,false,false));
            Assert.Equal(new(0,0,0,0),disabled.At(144));
        }
    }

    [Fact]
    public void WildCryWaitsForThePaletteAndNeverUsesTheWeakBallPredicate()
    {
        var raw=new CampaignBattleSnapshot("wild-native",1,"Actions",0,true,0,0,"",SpeciesId.Treecko,SpeciesId.Wurmple,
            5,3,20,20,1,20,[],null,new(1,2,3,4,1)){OpponentStatus=PrimaryStatusCondition.Poison};
        var playback=new BattleVisualPlayback003();playback.Observe(raw,false);
        var clip=Assert.Single(playback.Pending,c=>c.Kind==BattleVisualKind003.WildEntrance);
        Assert.NotNull(clip.NativeWild002);
        var boundary=new SourceCryBoundary001();
        Assert.Null(boundary.ObserveSendOut(new(raw,clip,136,true,BattleTransition003.Slice,null,0)));
        var cue=boundary.ObserveSendOut(new(raw,clip,137,true,BattleTransition003.Slice,null,0));
        Assert.Equal("CRY_MODE_NORMAL",cue!.Cue!.Mode);
        Assert.Equal(25,cue.Cue.SourcePan);
        Assert.Null(boundary.ObserveSendOut(new(raw,clip,138,true,BattleTransition003.Slice,null,0)));
        Assert.DoesNotContain(playback.Pending,c=>c.Actor==1&&c.Kind==BattleVisualKind003.SendOut);
    }
}
