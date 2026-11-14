using Emerald.Application;
using Emerald.Core;
using Xunit;
using System.Text.Json;

public sealed class SourceSendOut002Tests
{
    [Theory]
    [InlineData(0)][InlineData(1)]
    public void BothMemberChangesCarryTheirOwnBallWithoutMutatingTheRawSnapshot(int actor)
    {
        var before=new CampaignBattleSnapshot("ball-change",1,"Actions",0,true,0,0,"",
            SpeciesId.Treecko,SpeciesId.Wurmple,5,5,20,20,20,20,[],null,new(1,2,3,4,1))
            {PlayerIdentity003=1,OpponentIdentity003=2,PlayerBall002=ItemId.PokeBall,OpponentBall002=ItemId.PokeBall};
        var after=actor==0?before with{Revision=2,PlayerIdentity003=3,PlayerBall002=ItemId.PremierBall}:
            before with{Revision=2,OpponentIdentity003=3,OpponentBall002=ItemId.PremierBall};
        string original=JsonSerializer.Serialize(after);
        var playback=new BattleVisualPlayback003();playback.Observe(before,true);playback.CompleteForTest();
        playback.Commit(before,after,null);
        var clip=Assert.Single(playback.Pending,c=>c.Kind==BattleVisualKind003.SendOut);
        Assert.Equal(actor,clip.Actor);
        var native=Assert.IsType<SourceSendOut002>(clip.NativeSendOut002);
        Assert.False(native.InitialTrainer);Assert.Equal((ushort)ItemId.PremierBall,native.Ball.Item);
        while(playback.Sample.Event!.Kind!=BattleVisualKind003.SendOut)playback.Advance();
        Assert.Equal(ItemId.PremierBall,actor==0?playback.Sample.Snapshot!.PlayerBall002:playback.Sample.Snapshot!.OpponentBall002);
        playback.CompleteForTest();
        Assert.Equal(original,JsonSerializer.Serialize(after));
    }
    [Fact]
    public void LaterPlayerSendoutDoesNotRecreateTheTrainerOrRepeatItsWait()
    {
        var source=new SourceSendOut002(SpeciesId.Zigzagoon,true,2,true,ItemId.PremierBall,false);
        Assert.False(source.InitialTrainer);
        Assert.Equal(47,source.OpenTick);
        Assert.Equal(61,source.CryTick);
        Assert.Null(source.At(61).HealthboxOffset);
        Assert.Equal(110,source.At(62).HealthboxOffset);
        Assert.Equal("premier",source.Ball.Resource);
    }

    [Theory]
    [InlineData(false,130)][InlineData(true,156)]
    public void LaterEnemyHealthboxWaitsForItsFrontAndShinyController(bool shiny,int expected)
    {
        var source=new SourceSendOut002(SpeciesId.Wurmple,false,5,true,ItemId.PokeBall,false,shiny);
        // Wurmple's source image/callback finishes at129 on this local
        // release clock; its next CB1 is130. Shiny completion is155.
        Assert.Equal(129,source.MotionEndTick);
        Assert.Equal(expected,source.HealthboxStart);
        Assert.Null(source.At(expected-1).HealthboxOffset);
        Assert.Equal(-110,source.At(expected).HealthboxOffset);
        Assert.Equal(0,source.At(expected+22).HealthboxOffset);
    }
    [Fact]
    public void IndependentSourceTraceIncludesTheSignedEnemyAndUpwardArcs()
    {
        using var data=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,
            "Corpus","send-out-source-vectors002.json")));
        foreach(var row in data.RootElement.GetProperty("Cases").EnumerateArray())
        {
            var start=row.GetProperty("Start").EnumerateArray().Select(x=>x.GetInt32()).ToArray();
            var end=row.GetProperty("End").EnumerateArray().Select(x=>x.GetInt32()).ToArray();
            var release=new SourceBallRelease002(row.GetProperty("Delay").GetInt32(),start[0],start[1],end[0],end[1]);
            Assert.Equal(row.GetProperty("OpenTick").GetInt32(),release.OpenTick);
            Assert.Equal(row.GetProperty("CryTick").GetInt32(),release.CryTick);
            foreach(var sample in row.GetProperty("Samples").EnumerateArray())
            {
                var actual=release.At(sample.GetProperty("Tick").GetInt32());
                foreach(var name in new[]{"BallX","BallY","BallImage","BallRotation","MonScale","MonY"})
                    Assert.Equal(sample.GetProperty(name).GetInt32(),
                        (int)typeof(SourceBallReleaseFrame002).GetProperty(name)!.GetValue(actual)!);
                Assert.Equal(sample.GetProperty("Sound").GetString(),actual.Sound);
            }
        }
    }
    [Theory]
    [InlineData(ItemId.PokeBall,"poke",31,22,30)]
    [InlineData(ItemId.GreatBall,"great",16,23,30)]
    [InlineData(ItemId.UltraBall,"ultra",31,31,15)]
    [InlineData(ItemId.MasterBall,"master",23,20,28)]
    [InlineData(ItemId.PremierBall,"premier",31,9,10)]
    public void TheActualBallKeepsItsOriginalFadeAndGraphic(ItemId item,string resource,int red,int green,int blue)
    {
        var send=new SourceSendOut002(SpeciesId.Zigzagoon,true,171437002,true,item,true);
        Assert.Equal(resource,send.Ball.Resource);
        Assert.Equal((red,green,blue),((int)send.Ball.Red,(int)send.Ball.Green,(int)send.Ball.Blue));
        Assert.Equal(78,send.OpenTick);
        Assert.Equal(92,send.CryTick);
        Assert.Equal("SE_BALL_THROW",send.At(32).Ball.Sound);
        Assert.Equal("SE_BALL_OPEN",send.At(78).Ball.Sound);
    }

    [Fact]
    public void OrdinaryIntroShowsTheHealthboxWhileTheBackCallbackIsStillRunning()
    {
        var send=new SourceSendOut002(SpeciesId.Zigzagoon,true,171437002,true,ItemId.PokeBall,true);
        var tutorial=new SourceWallyPresentation002.SendOut(171437002,true);
        Assert.Null(send.At(91).HealthboxOffset);
        Assert.Equal(110,send.At(92).HealthboxOffset);
        Assert.Equal(0,send.At(114).HealthboxOffset);
        Assert.Null(tutorial.At(130).HealthboxOffset);
        Assert.Equal(110,tutorial.At(131).HealthboxOffset);
        Assert.Equal(131,send.MotionEndTick);
        // Single initial task: no residual displacement from KO's first task.
        Assert.Equal((2,2),(send.At(92).MonX,send.At(92).MonY));
    }

    [Fact]
    public void EnemyThrowUsesTheEffectiveModernArcAndHasNoPlayerDelay()
    {
        var send=new SourceSendOut002(SpeciesId.Wurmple,false,1,true,ItemId.PokeBall,true);
        Assert.Equal(47,send.OpenTick);
        Assert.Equal(61,send.CryTick);
        Assert.Equal("SE_BALL_THROW",send.At(1).Ball.Sound);
        Assert.Equal((200,24,0),(send.At(2).Ball.BallX,send.At(2).Ball.BallY,send.At(2).Ball.BallImage));
        Assert.Equal(-1,send.At(1).Ball.BallImage);
        Assert.Null(send.At(60).HealthboxOffset);
        Assert.Equal(-110,send.At(61).HealthboxOffset);
        Assert.Equal(0,send.At(83).HealthboxOffset);
    }

    [Fact]
    public void EveryScopedSpeciesSupportsOneEntryInBothDirectionsAndScenesOff()
    {
        var species=SourceBattleAppearance002.Original.Select(row=>(SpeciesId)row.Species).Distinct().ToArray();
        Assert.Equal(24,species.Length);
        foreach(var id in species)
        foreach(bool player in new[]{true,false})
        foreach(uint nature in new uint[]{0,1,3})
        {
            var send=new SourceSendOut002(id,player,nature,true,ItemId.PokeBall,true);
            Assert.True(send.Duration>send.CryTick+22);
            Assert.Equal(0,send.At(send.Duration).HealthboxOffset);
            Assert.Null(send.At(send.Duration).Ball.Sound);
            var disabled=new SourceSendOut002(id,player,nature,false,ItemId.PokeBall,true);
            Assert.Equal(disabled.CryTick,disabled.MotionEndTick);
            Assert.Null(disabled.FrameResourceAt(disabled.CryTick+8,false,false));
            Assert.Equal((0,0),(disabled.At(disabled.CryTick).MonX,disabled.At(disabled.CryTick).MonY));
        }
    }

    [Fact]
    public void SharedExtractionKeepsAllTutorialReleaseBoundaries()
    {
        var send=new SourceWallyPresentation002.SendOut(171437002,true);
        Assert.Equal(154,send.Duration);
        foreach(var (tick,image,scale,hud) in new (int,int,int,int?)[]{
            (0,-1,0,null),(33,0,0,null),(76,0,0,null),(78,1,0,null),(79,1,58,null),
            (87,2,202,null),(88,-1,220,null),(91,-1,256,null),(92,-1,256,null),
            (130,-1,256,null),(131,-1,256,110),(153,-1,256,0)})
        {
            var actual=send.At(tick);
            Assert.Equal((image,scale,hud),(actual.BallImage,actual.MonScale,actual.HealthboxOffset));
        }
    }
}
