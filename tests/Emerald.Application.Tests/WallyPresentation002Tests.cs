using System.Text.Json;
using Emerald.Battle;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class WallyPresentation002Tests
{
    [Theory]
    [InlineData(0,0)][InlineData(23,0)][InlineData(24,1)][InlineData(32,1)]
    [InlineData(33,2)][InlineData(56,2)][InlineData(57,0)][InlineData(65,0)]
    [InlineData(66,3)][InlineData(115,3)][InlineData(116,3)]
    public void OriginalHoennThrowHasNonuniformFramesAndReturnsToIdle(int tick,int expected)
        =>Assert.Equal(expected,SourceWallyPresentation.BackFrame(tick));

    [Fact]
    public void SourceStringsKeepTutorialTextAndAutomaticControlsSeparate()
    {
        Assert.Equal("You encountered a wild RALTS!",SourceWallyPresentation.Text("Wild"));
        Assert.Equal("ZIGZAGOON, that's enough! Come back!",SourceWallyPresentation.Text("Recall"));
        Assert.Equal("You throw a Ball now, right? I… I'll do my best!",SourceWallyPresentation.Text("Throw"));
        Assert.Equal("WALLY used POKé BALL!",SourceWallyPresentation.Text("UseItem"));
        Assert.Equal("Gotcha! RALTS was caught!",SourceWallyPresentation.Text("Caught"));
        Assert.Equal(116,SourceWallyPresentation.ThrowTotalTicks);
        Assert.Equal(24,SourceWallyPresentation.ThrowReleaseTick);
        Assert.Equal(127,SourceWallyPresentation.TextPause);
    }
    private static ApplicationGameState Owner(uint seed=1)
    {
        var random=new Sfc32Random(891);var party=new PartyState();
        party.Add(SourceProgressionRules067.CreateOrdinaryWild(SpeciesId.Treecko,8,ref random));party.SelectActive(0);
        var bag=InventoryState.CreateSourcePockets();Assert.True(bag.TryAdd(ItemId.PokeBall,7));
        var state=new ApplicationGameState(party,new Sfc32Random(seed).Capture(),new(2345),bag);
        state.InitializeExplicitDiagnosticIdentity(0x12345678);
        state.CampaignServices=new(party){Acquisition=CampaignAcquisitionState.Fresh()};
        return state;
    }
    private static string Resources(ApplicationGameState state)=>JsonSerializer.Serialize(new{
        Party=state.Party.Snapshot(),Bag=state.Inventory.CaptureCheckpoint(),state.PlayerIdentity,state.Wallet.Money,
        Storage=state.CampaignServices!.Storage.Snapshot(),Acquisition=state.CampaignServices.Acquisition!.Capture()});

    [Fact]
    public void SharedPlaybackCompletesTutorialWithoutInputsDuplicateClipsOrPlayerMutations()
    {
        var state=Owner();string resources=Resources(state);
        var scenario=new WallyTutorialSession(state);
        scenario.SavePlayerParty("source");scenario.LoadWallyZigzagoon("source");scenario.StartBattle("source");
        var adapter=new WallyTutorialPlayback();var playback=new BattleVisualPlayback();
        var clips=new Dictionary<long,BattleVisualEvent>();
        CaptureVisualClip? capture=null;int maximumTick=0;bool sawBag=false,sawStanding=false;
        for(long tick=0;tick<9000&&scenario.Phase!=WallyTutorialPhase.Completed;tick++)
        {
            adapter.Synchronize(scenario,playback);
            // The real host also refreshes the raw view after synchronizing.
            // In particular Capture -> Return must not enqueue a second exit.
            playback.Observe(scenario.Snapshot,false);
            int count=playback.PendingCount;
            if(playback.Busy)adapter.Synchronize(scenario,playback);
            Assert.Equal(count,playback.PendingCount);
            if(playback.Sample.Event is {} clip)
            {
                clips.TryAdd(clip.Id,clip);capture??=clip.CaptureAnimation;
                Assert.False(playback.WaitingForConfirmation);
                var before=state.RandomState;
                playback.Advance();
                Assert.Equal(before,state.RandomState);
                Assert.Equal(resources,Resources(state));
            }
            else scenario.Tick(tick);
            if(scenario.Snapshot is {} view)
            {sawBag|=view.BattleBag is not null;sawStanding|=view.PlayerTrainerStanding;}
            maximumTick=(int)tick;
        }
        Assert.Equal(WallyTutorialPhase.Completed,scenario.Phase);
        Assert.True(maximumTick>1000);Assert.Equal(2,scenario.TurnsResolved);
        Assert.True(sawBag);Assert.True(sawStanding);
        Assert.Equal(resources,Resources(state));
        Assert.Equal(BattleTransition.Slice,playback.Transition);
        Assert.Null(playback.TrainerSymbol);
        Assert.Single(clips.Values,c=>c.Kind==BattleVisualKind.Transition);
        Assert.DoesNotContain(clips.Values,c=>c.Kind==BattleVisualKind.TrainerEntrance&&c.Actor==1);
        var recall=Assert.Single(clips.Values,c=>c.Kind==BattleVisualKind.Recall&&c.Actor==0);
        Assert.Equal(45,recall.Duration);
        Assert.Equal("SE_BALL_OPEN",recall.Sound.Cue);
        Assert.Single(clips.Values,c=>c.Kind==BattleVisualKind.TrainerEntrance&&c.Actor==0&&c.Duration==48);
        Assert.Single(clips.Values,c=>c.MessageTag=="WallyRecall"&&c.Duration==64);
        Assert.Single(clips.Values,c=>c.MessageTag=="WallyThrow"&&c.Duration==64);
        Assert.Single(clips.Values,c=>c.MessageTag=="WallyWild"&&c.Duration==127);
        Assert.Single(clips.Values,c=>c.Kind==BattleVisualKind.Capture);
        Assert.DoesNotContain(clips.Values,c=>c.Kind is BattleVisualKind.Experience or BattleVisualKind.LevelFanfare or BattleVisualKind.CaptureDexFade);
        Assert.NotNull(capture);Assert.Equal("WALLY used POKé BALL!",clips.Values.Single(c=>c.CaptureAnimation is not null).Before.Message);
        Assert.False(playback.Busy);Assert.Null(playback.Sample.Snapshot);
        scenario.LoadPlayerParty("source");Assert.False(scenario.IsActive);Assert.Equal(resources,Resources(state));
    }

    [Fact]
    public void SourceRecallKeepsPaletteAndMatrixCallbacksInOrderBeforeTheTrainerReturns()
    {
        static void Frame(int tick,int matrix,int mon,int background)
        {
            Assert.Equal(new SourceWallyPresentation.RecallFrame(matrix,mon,background),
                SourceWallyPresentation.RecallAt(tick));
        }
        Assert.Equal(45,SourceWallyPresentation.RecallTicks);
        Frame(0,0x100,0,0);
        Frame(10,0x100,10,10);
        Frame(12,0x100,12,12);
        Frame(13,0x130,13,12);
        Frame(21,0x2b0,16,16);
        Frame(22,0x2e0,16,16);
        Frame(23,0,16,16);
        Frame(24,0,16,14);
        Frame(32,0,16,6);
        Frame(43,0,16,0);
        Assert.False(SourceWallyPresentation.RecallAt(23).MonVisible);
    }
    [Fact]
    public void CaptureUsesOriginalStandingOriginAndReleasesOnlyAtSecondTrainerCommand()
    {
        var random=new Sfc32Random(1).Capture();
        var capture=new CapturePresentation(ItemId.PokeBall,new(true,true,4,0,0,false,false,random,random,"source tutorial"),SpeciesId.Ralts,1,false);
        var standard=CaptureVisual.Build(capture);
        var standing=CaptureVisual.Build(capture with{ThrowOrigin=new(64,91,24)});
        Assert.Equal(standard.Frames.Count+24,standing.Frames.Count);
        Assert.All(standing.Frames.Take(24),f=>{Assert.Equal("TrainerPreparation",f.Phase);Assert.Equal(0,f.BallAlpha);Assert.Null(f.Cue);});
        var release=standing.Frames[24];
        Assert.Equal((64,91,"ThrowInit","SE_BALL_THROW"),(release.BallX,release.BallY,release.Phase,release.Cue));
        Assert.Equal((32,80),(standard.Frames[0].BallX,standard.Frames[0].BallY));
        Assert.Equal(standard.ControllerTicks+24,standing.ControllerTicks);
        Assert.Equal(standing.ControllerTicks,standing.Frames.Select((f,i)=>(f,i)).Single(x=>x.f.Cue=="MUS_RG_CAUGHT_INTRO").i+1);
    }
    [Fact]
    public void PrematureKoUsesSharedFaintExperienceControllerAndReturnWithoutCaptureClips()
    {
        var state=Owner(12);string resources=Resources(state);var scenario=new WallyTutorialSession(state);
        scenario.SavePlayerParty("ko");scenario.LoadWallyZigzagoon("ko");scenario.StartBattle("ko");
        var adapter=new WallyTutorialPlayback();var playback=new BattleVisualPlayback();
        var clips=new Dictionary<long,BattleVisualEvent>();int confirmations=0;
        for(long tick=0;tick<6000&&scenario.Phase!=WallyTutorialPhase.Completed;tick++)
        {
            adapter.Synchronize(scenario,playback);playback.Observe(scenario.Snapshot,false);
            if(playback.Sample.Event is {} clip)
            {
                clips.TryAdd(clip.Id,clip);var random=state.RandomState;
                if(playback.WaitingForConfirmation)
                {
                    Assert.Contains(clip.MessageTag,new[]{"Faint","ExperienceGain"});
                    Assert.Equal("Won",clip.After.Outcome);
                    for(int i=0;i<5;i++)playback.Advance();
                    Assert.Equal(clip.Id,playback.Sample.Event!.Id);
                    Assert.True(playback.ConfirmMessage());confirmations++;
                }
                else playback.Advance();
                Assert.Equal(random,state.RandomState);
            }
            else scenario.Tick(tick);
            Assert.Equal(resources,Resources(state));
        }
        Assert.Equal(WallyTutorialPhase.Completed,scenario.Phase);Assert.Equal(PartyBattlePhase.Won,scenario.Result);
        var faint=Assert.Single(clips.Values,c=>c.Kind==BattleVisualKind.Faint&&c.Actor==1);
        var experience=Assert.Single(clips.Values,c=>c.MessageTag=="ExperienceGain");
        var returned=Assert.Single(clips.Values,c=>c.Kind==BattleVisualKind.Return);
        Assert.True(faint.Id<experience.Id&&experience.Id<returned.Id);
        Assert.Equal("ZIGZAGOON gained 32 EXP. Points!",experience.After.Message);Assert.False(experience.Automatic);
        Assert.Equal(2,confirmations);
        Assert.DoesNotContain(clips.Values,c=>c.Kind is BattleVisualKind.Capture or BattleVisualKind.Recall
            or BattleVisualKind.Experience or BattleVisualKind.LevelFanfare or BattleVisualKind.CaptureDexFade);
        Assert.DoesNotContain(clips.Values,c=>c.MessageTag is "WallyThrow" or "WallyRecall");
        Assert.False(playback.Busy);scenario.LoadPlayerParty("ko");Assert.Equal(resources,Resources(state));
    }
    [Fact]
    public void CryWaitsForTutorialMonRatherThanTrainerMotion()
    {
        var state=Owner();var scenario=new WallyTutorialSession(state);
        scenario.SavePlayerParty("cry");scenario.LoadWallyZigzagoon("cry");scenario.StartBattle("cry");
        var view=scenario.Snapshot!;
        var sendOut = new SourceWallyPresentation.SendOut(view.PlayerIdentity, true);
        var e=new BattleVisualEvent(1,BattleVisualKind.SendOut,0,sendOut.Duration,view,view)
            { WallySendOut = sendOut };
        var cries=new SourceCryBoundary();
        var sample=new BattleVisualSample(view,e,48,true,BattleTransition.Slice,null,1,false,true);
        Assert.Null(cries.ObserveSendOut(sample));
        Assert.Null(cries.ObserveSendOut(sample with{Tick=91}));
        var cue=cries.ObserveSendOut(sample with{Tick=92});
        Assert.NotNull(cue);Assert.Equal(SpeciesId.Zigzagoon,cue.Species);
        Assert.Null(cries.ObserveSendOut(sample with{Tick=93}));
    }

    [Theory]
    [InlineData(33,24,68,0)]
    [InlineData(34,25,66,0)]
    [InlineData(40,37,59,0)]
    [InlineData(41,38,58,25)]
    [InlineData(58,48,63,194)]
    [InlineData(70,61,88,238)]
    [InlineData(76,72,121,132)]
    public void IntroBallUsesTheSourceFixedPointArcAndMidairSpin(int tick, int x, int y, int rotation)
    {
        var sendOut = new SourceWallyPresentation.SendOut(2, true);
        var frame = sendOut.At(tick);
        Assert.Equal((x,y,rotation,0,0), (frame.BallX,frame.BallY,frame.BallRotation,frame.BallImage,frame.MonScale));
        Assert.Null(frame.HealthboxOffset);
    }

    [Theory]
    [InlineData(2,true,131,154,2,2)]
    [InlineData(5,true,112,135,2,2)]
    [InlineData(1,true,130,153,1,1)]
    [InlineData(2,false,92,115,0,0)]
    public void IntroHealthboxWaitsForNatureMotionAndUsesAll23SourceSteps(
        uint personality, bool scene, int firstHud, int duration, int firstX, int firstY)
    {
        var sendOut = new SourceWallyPresentation.SendOut(personality, scene);
        Assert.Equal(duration, sendOut.Duration);
        Assert.Equal("SE_BALL_THROW", sendOut.At(32).Sound);
        Assert.Equal("SE_BALL_OPEN", sendOut.At(78).Sound);
        Assert.Equal((1,0,16), (sendOut.At(78).BallImage,sendOut.At(78).MonScale,sendOut.At(78).MonPalette));
        Assert.Equal((58,14), (sendOut.At(79).MonScale,sendOut.At(79).MonY));
        Assert.Equal(2, sendOut.At(83).BallImage);
        Assert.Equal(-1, sendOut.At(88).BallImage);
        Assert.Equal((256,firstX,firstY), (sendOut.At(92).MonScale,sendOut.At(92).MonX,sendOut.At(92).MonY));
        Assert.Equal(16, sendOut.At(94).BackgroundPalette);
        Assert.Equal(2, sendOut.At(114).BackgroundPalette);
        if (scene) Assert.Equal(0, sendOut.At(115).BackgroundPalette);
        Assert.Null(sendOut.At(firstHud-1).HealthboxOffset);
        for (int i = 0; i < 23; i++)
            Assert.Equal(110-5*i, sendOut.At(firstHud+i).HealthboxOffset);
    }
}
