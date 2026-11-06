using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class CaptureDexTransition008Tests
{
    // Literal vectors from palette.c normal alternating banks and
    // pokedex.c SpriteCB_SlideCaughtMonToCenter. No Battle calculation oracle.
    [Theory]
    [InlineData(0,false,0,0)]
    [InlineData(2,false,2,0)]
    [InlineData(16,false,16,14)]
    [InlineData(21,false,16,16)]
    [InlineData(22,true,16,16)]
    [InlineData(24,true,14,16)]
    [InlineData(38,true,0,2)]
    [InlineData(43,true,0,0)]
    [InlineData(44,true,0,0)]
    public void EntryUsesBothBanksAndCriesOnlyAfterTheReturningPalette(int tick,bool dex,int bg,int obj)
    {
        var transition=new CaptureDexTransition008(true);
        Assert.Equal(45,transition.Frames.Count);
        var frame=transition.Frames[tick];
        Assert.Equal((dex,bg,obj,48,56,tick==44),
            (frame.Dex,frame.Background,frame.Sprites,frame.X,frame.Y,frame.Cry));
    }

    [Theory]
    [InlineData(0,true,0,48,56)]
    [InlineData(16,true,16,80,72)]
    [InlineData(22,false,16,92,78)]
    [InlineData(36,false,2,120,80)]
    [InlineData(43,false,0,120,80)]
    public void ExitFadesOnlyBackgroundAndKeepsSlidingTheOriginalSprite(int tick,bool dex,int bg,int x,int y)
    {
        var transition=new CaptureDexTransition008(false);
        Assert.Equal(44,transition.Frames.Count);
        var frame=transition.Frames[tick];
        Assert.Equal((dex,bg,0,x,y,false),(frame.Dex,frame.Background,frame.Sprites,frame.X,frame.Y,frame.Cry));
        Assert.Equal(-1,transition.CryTick);
    }

    private static CampaignBattleSnapshot View()=>new("caught",10,"CaptureDexNotice",0,true,0,0,"Data added.",
        SpeciesId.Mudkip,SpeciesId.Zigzagoon,5,3,20,20,1,15,[],"Captured",new(1,2,3,4,1));

    [Fact]
    public void ExistingPlaybackSwitchesScreensAtBlackAndOwnsNoDomainState()
    {
        var before=View();var after=before with{CaptureDex006=SpeciesId.Zigzagoon,Phase="CaptureDex"};
        var visual=new BattleVisualPlayback003();visual.Observe(before,false);visual.CompleteForTest();
        visual.CommitCaptureDexFade006(before,after);
        for(int tick=0;tick<45;tick++)
        {
            Assert.Equal(tick<22?before:after,visual.Sample.Snapshot);
            Assert.Equal(before.RandomState,visual.Sample.Snapshot!.RandomState);
            Assert.True(visual.Busy);visual.Advance();
        }
        Assert.False(visual.Busy);Assert.Equal(after,visual.Sample.Snapshot);
        var question=before with{Phase="CaptureNameQuestion",CaptureDisplay008=SpeciesId.Zigzagoon};
        visual.CommitCaptureDexFade006(after,question);
        visual.CompleteForTest();
        Assert.Equal(question,visual.Sample.Snapshot);
    }

    [Fact]
    public void CryIsDeduplicatedByPresentationIdentityAndNotReplayedOnExit()
    {
        var before=View();var after=before with{CaptureDex006=SpeciesId.Zigzagoon};
        var visual=new BattleVisualPlayback003();visual.Observe(before,false);visual.CompleteForTest();
        visual.CommitCaptureDexFade006(before,after);
        var boundary=new SourceCryBoundary001();
        Assert.Null(boundary.ObserveRegistration008(visual.Sample));
        visual.Advance(44);
        var cue=boundary.ObserveRegistration008(visual.Sample)!.Cue!;
        Assert.Equal((SpeciesId.Zigzagoon,0,"caught-dex-registration"),(cue.Species,cue.SourcePan,cue.Boundary));
        Assert.Null(boundary.ObserveRegistration008(visual.Sample));
        visual.CompleteForTest();visual.CommitCaptureDexFade006(after,before);
        Assert.Null(boundary.ObserveRegistration008(visual.Sample with{Tick=43}));
    }
}
