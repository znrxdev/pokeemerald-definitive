using Emerald.Battle;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class OwnerPlaytestBattle101Tests
{
    private static CampaignBattleSnapshot Battle(string owner, CampaignBattleTerrain terrain) =>
        new(owner, 1, "Actions", 0, true, 0, 0, "", SpeciesId.Treecko, SpeciesId.Wurmple,
            5, 3, 20, 20, 18, 18, [], null, new(1, 2, 3, 4, 1))
        { Terrain = terrain, OpponentIdentity = 5, OpponentShiny = false };

    [Theory]
    [InlineData(CampaignBattleTerrain.Grass)]
    [InlineData(CampaignBattleTerrain.Pond)]
    [InlineData(CampaignBattleTerrain.Water)]
    public void WildShortcutReachesBothAnchorsThenKeepsCryAndConfirmation(CampaignBattleTerrain terrain)
    {
        var raw = Battle("ordinary-wild", terrain);
        var playback = new BattleVisualPlayback();
        playback.Observe(raw, false);
        Assert.False(playback.TrySkipEntrance());
        playback.Advance(playback.Sample.Event!.Duration);
        Assert.False(playback.TrySkipEntrance());
        int approachTicks=playback.Sample.Event!.Duration + 45;
        for (int i=0;i<approachTicks;i++) playback.Advance();

        var before = playback.Sample;
        Assert.Equal(BattleVisualKind.WildEntrance, before.Event!.Kind);
        Assert.Equal(230, SourceWildEntrance.PlayerTrainerX(before.Tick));
        Assert.Equal(-150, before.Event.NativeWild!.At(before.Tick).X);
        Assert.True(playback.TrySkipEntrance());
        var skipped = playback.Sample;
        Assert.Equal(before.Event.Id, skipped.Event!.Id);
        Assert.Equal(120, skipped.Tick);
        Assert.Equal(80, SourceWildEntrance.PlayerTrainerX(skipped.Tick));
        Assert.Equal(0, skipped.Event.NativeWild!.At(skipped.Tick).X);
        Assert.Equal(raw.RandomState, skipped.Snapshot!.RandomState);
        Assert.False(playback.TrySkipEntrance());
        Assert.False(playback.WaitingForConfirmation);
        if (terrain != CampaignBattleTerrain.Grass)
            Assert.True(skipped.WaterIntroTick >= 120);

        var cries = new SourceCryBoundary();
        Assert.Null(cries.ObserveSendOut(skipped));
        playback.Advance(SourceWildEntrance.CryTick - skipped.Tick);
        Assert.Equal("CRY_MODE_NORMAL", cries.ObserveSendOut(playback.Sample)!.Cue!.Mode);
        playback.Advance(1000);
        Assert.Equal(BattleVisualKind.AppearanceMessage, playback.Sample.Event!.Kind);
        Assert.True(playback.WaitingForConfirmation);
        Assert.False(playback.TrySkipEntrance());
        Assert.True(playback.ConfirmMessage());
        Assert.Equal(BattleVisualKind.SendOut, playback.Sample.Event!.Kind);
        Assert.Equal(0, playback.Sample.Event.Actor);
    }

    [Fact]
    public void TrainerShortcutLeavesTheChallengeAndBothSendOutsInOrder()
    {
        var raw = Battle("trainer", CampaignBattleTerrain.Grass) with
        {
            TrainerSummary = new(new[] { 0, 1, 1, 1, 1, 1 }, new[] { 1, 1, 1, 1, 1, 0 })
        };
        var playback = new BattleVisualPlayback();
        playback.Observe(raw, true, "TRAINER_TRAINER_UNUSED");
        playback.Advance(playback.Sample.Event!.Duration);
        playback.Advance(playback.Sample.Event!.Duration + 11);
        Assert.Equal(BattleVisualKind.TrainerEntrance, playback.Sample.Event!.Kind);
        Assert.True(playback.TrySkipEntrance());
        Assert.Equal(BattleVisualKind.TrainerPartySummary, playback.Sample.Event!.Kind);
        Assert.False(playback.TrySkipEntrance());
        playback.Advance(1000);
        Assert.Equal("TrainerChallenge", playback.Sample.Event!.MessageTag);
        Assert.False(playback.TrySkipEntrance());
        Assert.True(playback.ConfirmMessage());
        playback.Advance(1000);
        Assert.Equal("TrainerSendOut", playback.Sample.Event!.MessageTag);
        Assert.True(playback.ConfirmMessage());
        Assert.Equal(0, playback.Sample.Event!.Actor);
        Assert.Equal(raw.RandomState, playback.Sample.Snapshot!.RandomState);
    }

    [Fact]
    public void TutorialShortcutLeavesTheAutomaticTextAndOriginalTrainerThrow()
    {
        var raw = Battle("tutorial", CampaignBattleTerrain.Grass) with
        {
            Player = SpeciesId.Zigzagoon, Opponent = SpeciesId.Ralts,
            CatchTutorial = true, PlayerTrainerSymbol = "TRAINER_PIC_WALLY"
        };
        var playback = new BattleVisualPlayback();
        playback.Observe(raw, false);
        playback.Advance(playback.Sample.Event!.Duration);
        playback.Advance(playback.Sample.Event!.Duration + 30);
        Assert.True(playback.TrySkipEntrance());
        var text = playback.Sample.Event!;
        Assert.Equal("WallyWild", text.MessageTag);
        Assert.Equal(127, text.Duration);
        Assert.False(playback.TrySkipEntrance());
        Assert.False(playback.ConfirmMessage());
        playback.Advance(127);
        Assert.NotNull(playback.Sample.Event!.WallySendOut);
    }

    [Theory]
    [InlineData(true, false, 4)]
    [InlineData(true, true, 1)]
    [InlineData(false, false, 2)]
    public void OrdinaryBallRestsInPlatformCenterThroughShakesAndFinalResult(bool success, bool critical, byte checks)
    {
        var before = new Sfc32State(1, 2, 3, 4, 1);
        var after = new Sfc32State(5, 6, 7, 8, 1);
        var outcome = new ActiveCaptureResult(true, success, checks, 255, 0, critical, critical,
            before, after, "capture contract");
        var capture = new CapturePresentation(ItemId.PokeBall, outcome, SpeciesId.Wurmple, 5, false);
        var clip = CaptureVisual.Build(capture);
        var open = clip.Frames.First(f => f.Phase == "Open");
        Assert.Equal((176, 32), (open.BallX, open.BallY));
        Assert.All(clip.Frames.Where(f => f.Phase is "ShakeWait" or "CaptureInit" or "Captured" or "ReleaseWait"),
            f => Assert.Equal((176, 64), (f.BallX, f.BallY)));
        Assert.Equal(outcome, clip.Capture.Result);
        var wally = CaptureVisual.Build(capture with { ThrowOrigin = new(64, 91, 24) });
        var first = wally.Frames.First(f => f.Phase == "ThrowInit");
        Assert.Equal((64, 91), (first.BallX, first.BallY));
        Assert.NotEqual(64, wally.Frames.First(f => f.Phase == "ShakeWait").BallY);
    }
}
