using System.Text.Json;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class ShinyPlayback002Tests
{
    private static readonly Sfc32State Random = new(1,2,3,4,1);
    private static CampaignBattleSnapshot Snapshot(bool? player=false,bool? opponent=false) =>
        new("shiny-component",1,"Actions",0,true,0,0,"",SpeciesId.Treecko,SpeciesId.Zigzagoon,
            5,5,20,20,20,20,[],null,Random)
        {PlayerIdentity003=2,OpponentIdentity003=3,PlayerShiny002=player,OpponentShiny002=opponent};

    private static void Tick(BattleVisualPlayback003 playback)
    {
        playback.AdvanceSceneClock002();
        if(!playback.ConfirmMessage())playback.Advance();
    }

    [Theory]
    [InlineData(false,0,92,190)][InlineData(true,0,92,190)]
    [InlineData(true,1,26,124)][InlineData(false,1,121,215)]
    public void SinglesEntriesComposeTheVerifiedEffectWithoutChangingTheDomain(
        bool trainer,int actor,int firstTick,int duration)
    {
        var snapshot=Snapshot(actor==0,actor==1);string bytes=JsonSerializer.Serialize(snapshot);
        var playback=new BattleVisualPlayback003();playback.Observe(snapshot,trainer);
        var entry=Assert.Single(playback.Pending,clip=>clip.ShinyStartTick002.HasValue);
        Assert.Equal(actor,entry.Actor);Assert.Equal(firstTick,entry.ShinyStartTick002);
        Assert.Equal(duration,entry.Duration);
        Assert.Equal(actor==1&&!trainer?BattleVisualKind003.WildEntrance:BattleVisualKind003.SendOut,entry.Kind);
        while(playback.Busy)Tick(playback);
        Assert.Equal(Random,playback.Sample.Snapshot!.RandomState);
        Assert.Equal(bytes,JsonSerializer.Serialize(snapshot));
    }

    [Theory][InlineData(true)][InlineData(false)]
    public void WallyStartsAtTheBallAffineClearBoundaryAndStillWaitsWithScenesOff(bool scenes)
    {
        var snapshot=Snapshot(true) with{CatchTutorial002=true,PlayerTrainerSymbol002="TRAINER_PIC_WALLY"};
        var playback=new BattleVisualPlayback003();playback.Observe(snapshot,false,battleScenes:scenes);
        var entry=Assert.Single(playback.Pending,clip=>clip.Kind==BattleVisualKind003.SendOut);
        Assert.Equal(92,entry.ShinyStartTick002);Assert.Equal(186,entry.Duration);
        var source=Assert.IsType<SourceWallyPresentation002.SendOut>(entry.WallySendOut002);
        Assert.Equal(scenes?154:115,source.Duration);
        Assert.Null(source.At(scenes?130:91).HealthboxOffset);
        Assert.Equal((0,0,0,-1,256), (source.At(185).BackgroundPalette, source.At(185).MonPalette,
            source.At(185).HealthboxOffset, source.At(185).BallImage, source.At(185).MonScale));
        if(!scenes)
        {
            Assert.Equal(2,source.At(114).BackgroundPalette);
            Assert.Equal(0,source.At(115).BackgroundPalette);
        }
        while(playback.Sample.Event?.Id!=entry.Id)Tick(playback);
        for(int tick=0;tick<186;tick++)
        {
            Assert.Equal(tick-92,Assert.Single(playback.Sample.Shiny002!).Frame);
            Tick(playback);
        }
        Assert.False(playback.Busy);Assert.True(playback.Sample.PlayerVisible);
        Assert.Equal(94,Assert.Single(playback.Sample.Shiny002!).Frame);
        Assert.Equal(Random,playback.Sample.Snapshot!.RandomState);
    }

    [Fact]
    public void WildCircleTailSurvivesAWaitingMessageAndCancelRemovesIt()
    {
        var playback=new BattleVisualPlayback003();playback.Observe(Snapshot(opponent:true),false);
        while(playback.Sample.Event?.Kind!=BattleVisualKind003.WildEntrance)Tick(playback);
        for(int i=0;i<215;i++)Tick(playback);
        Assert.True(playback.WaitingForConfirmation);
        for(int frame=94;frame<=97;frame++)
        {
            var effect=Assert.Single(playback.Sample.Shiny002!);
            Assert.Equal(frame,effect.Frame);Assert.Single(SourceShinyPresentation002.Stars(frame));
            playback.AdvanceSceneClock002(); // The source sprite clock keeps running during promptclear.
            playback.Advance();Assert.True(playback.WaitingForConfirmation);
        }
        Assert.Null(playback.Sample.Shiny002);
        playback.Cancel();Assert.Null(playback.Sample.Shiny002);Assert.Null(playback.Sample.Snapshot);
    }

    [Theory][InlineData(false)][InlineData(null)]
    public void UnknownOrOrdinaryIdentityDoesNotInventAnEffect(bool? shiny)
    {
        var playback=new BattleVisualPlayback003();playback.Observe(Snapshot(shiny,shiny),false);
        Assert.All(playback.Pending,clip=>Assert.Null(clip.ShinyStartTick002));
        Assert.Null(playback.Sample.Shiny002);
    }

    [Fact]
    public void SwitchingUsesTheNewIdentityOnceAndDoesNotShineAnUnusableMember()
    {
        var before=Snapshot();var playback=new BattleVisualPlayback003();playback.Observe(before,false);
        playback.CompleteForTest();
        var after=before with{Revision=2,PlayerIdentity003=4,PlayerShiny002=true};
        playback.Commit(before,after,null);
        var entry=Assert.Single(playback.Pending,clip=>clip.ShinyStartTick002.HasValue);
        Assert.Equal(61,entry.ShinyStartTick002);Assert.Equal(155,entry.Duration);
        Assert.False(entry.Before.PlayerShiny002);Assert.True(entry.After.PlayerShiny002);
        playback.Cancel();playback.Observe(after with{PlayerHp=0},false);
        Assert.All(playback.Pending,clip=>Assert.Null(clip.ShinyStartTick002));
        Assert.Equal(Random,after.RandomState);
    }
}
