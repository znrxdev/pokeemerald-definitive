using Emerald.Battle;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class AbilityPresentation106Tests
{
    [Theory]
    [InlineData(0, -132, 81, false, true)]
    [InlineData(3, -120, 81, true, true)]
    [InlineData(31, -8, 81, false, true)]
    [InlineData(32, -8, 81, false, true)]
    [InlineData(81, -8, 81, false, true)]
    [InlineData(82, -12, 81, false, true)]
    [InlineData(113, -136, 81, false, true)]
    [InlineData(114, -136, 81, false, true)]
    [InlineData(115, -136, 81, false, false)]
    public void OriginalPlayerCallbackSamples(int tick, int x, int y, bool sound, bool visible) =>
        Assert.Equal(new(visible, x, y, sound), SourceAbilityPopup106.At(0, tick));

    [Theory]
    [InlineData(0, 270)]
    [InlineData(3, 258)]
    [InlineData(31, 146)]
    [InlineData(81, 146)]
    [InlineData(82, 150)]
    [InlineData(113, 274)]
    public void OriginalOpponentCallbackUsesSpriteCenterRatherThanTopLeft(int tick, int x) =>
        Assert.Equal(x, SourceAbilityPopup106.At(1, tick).X);

    [Theory]
    [InlineData(0, 64)]
    [InlineData(1, 3)]
    [InlineData(2, 81)]
    [InlineData(3, 20)]
    public void DoublesSharesTheSameCallbackWithOriginalCoordinates(int actor, int top) =>
        Assert.Equal(top, SourceAbilityPopup106.At(actor, 31, doubles: true).Y);

    [Theory]
    [InlineData("Silcoon", "Silcoon's")]
    [InlineData("SILKS", "SILKS'")]
    [InlineData("Atlas", "Atlas'")]
    public void PossessiveUsesOriginalFinalSRule(string name, string expected) =>
        Assert.Equal(expected, SourceAbilityPopup106.Possessive(name));

    private static EndTurnAbility106 Cure(int actor = 0)
    {
        var random = new Sfc32Random(2);
        return new(actor, 61, SourceShedSkinRules106.Check(32, 61,
            new(PrimaryStatusCondition.Poison, 0, 0), ref random)!);
    }

    private static CampaignBattleSnapshot View() => new("ability106", 1, "Actions", 0, true, 0, 0,
        "Choose an action.", (SpeciesId)266, (SpeciesId)268, 20, 20, 40, 40, 40, 40,
        [new(MoveId.Harden, "Harden", 30, 30)], null, new Sfc32Random(2).Capture())
        { PlayerIdentity003 = 1, OpponentIdentity003 = 2, PlayerName = "Silcoon", OpponentName = "Cascoon",
            PlayerStatus = PrimaryStatusCondition.Poison, OpponentStatus = PrimaryStatusCondition.Poison };

    [Fact]
    public void TextUsesSourceClockAndIconWaitsUntilAfterThe64FrameTimeout()
    {
        var before = View();
        var after = before with { Revision = 2, PlayerStatus = PrimaryStatusCondition.None };
        var playback = new BattleVisualPlayback003 { TextOptions106 = new(TextSpeed.Instant) };
        playback.Observe(before, false);
        playback.CompleteForTest();
        var random = new Sfc32Random(2).Capture();
        var turn = new TurnResult(new(false, false, null, null, null), new(false, false, null, null, null),
            BattleStatus.AwaitingAction, 40, 40, (random.A, random.B, random.C, random.Counter)) { EndTurnAbilities106 = [Cure()] };
        playback.Commit(before, after, turn);
        var scene = Assert.IsType<AbilityCurePresentation106>(playback.Sample.Event!.AbilityCure106);
        Assert.Equal("SE_BALL_TRAY_ENTER", playback.Sample.Event!.Sound.Cue);
        Assert.Equal(BattleSoundAvailability003.SourceMidiRendered, playback.Sample.Event.Sound.Availability);
        Assert.Equal(1, scene.PrintTicks);
        Assert.Equal(97, scene.IconTick);
        Assert.False(playback.WaitingForConfirmation);
        Assert.False(playback.ConfirmMessage());
        Assert.Equal(before.Message, playback.Sample.Snapshot!.Message);
        Assert.Equal(PrimaryStatusCondition.Poison, playback.Sample.Snapshot.PlayerStatus);
        playback.Advance(32);
        Assert.Equal("", playback.Sample.Snapshot!.Message);
        playback.Advance();
        Assert.Equal("Silcoon was cured of its poisoning!", playback.Sample.Snapshot!.Message);
        playback.Advance(63);
        Assert.Equal(PrimaryStatusCondition.Poison, playback.Sample.Snapshot!.PlayerStatus);
        playback.Advance();
        Assert.Equal(PrimaryStatusCondition.None, playback.Sample.Snapshot!.PlayerStatus);
        playback.Advance();
        Assert.False(playback.Busy);
        var tail = Assert.Single(playback.Sample.AbilityPopups106!);
        Assert.Equal(98, tail.Tick);
        playback.AdvanceSceneClock002(17);
        Assert.Null(playback.Sample.AbilityPopups106);
        Assert.Equal(PrimaryStatusCondition.None, playback.Sample.Snapshot!.PlayerStatus);
    }

    [Theory]
    [InlineData(TextSpeed.Slow)]
    [InlineData(TextSpeed.Mid)]
    [InlineData(TextSpeed.Fast)]
    public void MessageTimeoutBeginsAfterTheConfiguredTextCompletes(TextSpeed speed)
    {
        var options = new GameOptions(speed);
        var scene = new AbilityCurePresentation106(Cure(), "Silcoon", "", options);
        Assert.Equal(scene.Message.Length * options.CharacterDelay, scene.PrintTicks);
        Assert.Equal(32 + scene.PrintTicks + 64, scene.IconTick);
        Assert.Equal(scene.Message, scene.TextAt(32 + scene.PrintTicks, "old"));
        Assert.NotEqual(scene.Message, scene.TextAt(32 + scene.PrintTicks - 1, "old"));
    }

    [Fact]
    public void HydrationUsesTheSharedStatusCureWithItsOwnAbilityName()
    {
        var rng = new Sfc32Random(1).Capture();
        var cure = new EndTurnAbility106(1, BattleState.HydrationAbility067,
            new(new(PrimaryStatusCondition.Paralysis, 0, 0), default, null, true, rng, rng));
        var scene = new AbilityCurePresentation106(cure, "Wingull", "Wild ", new());
        Assert.Equal("Hydration", scene.Ability);
        Assert.Equal(SourceShedSkinRules106.CureMessage(PrimaryStatusCondition.Paralysis, "Wild Wingull"), scene.Message);
        Assert.Equal(scene.Message, scene.TextAt(scene.IconTick, ""));
    }

    [Fact]
    public void FailedRollHasNoPopupAndReadingPlaybackDoesNotOwnRngOrCure()
    {
        var random = new Sfc32Random(0);
        var result = new EndTurnAbility106(0, 61, SourceShedSkinRules106.Check(32, 61,
            new(PrimaryStatusCondition.Poison, 0, 0), ref random)!);
        Assert.False(result.Check.Cured);
        var state = random.Capture();
        Assert.Throws<ArgumentException>(() => new AbilityCurePresentation106(result, "Silcoon", "", new()));
        for (int tick = 0; tick < 200; tick++) _ = SourceAbilityPopup106.At(0, tick);
        Assert.Equal(state, random.Capture());
    }
}
