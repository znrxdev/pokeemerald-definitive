using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class SourceKnockoutReaction002Tests
{
    private static BattleVisualEvent003 Clip(uint personality, int actor = 1, bool wally = false)
    {
        var view = new CampaignBattleSnapshot("ko-contract", 3, "Message", 0, true, 0, 0, "Tackle!",
            SpeciesId.Zigzagoon, SpeciesId.Ralts, 5, 5, (ushort)(actor == 0 ? 0 : 1), 20,
            (ushort)(actor == 1 ? 0 : 1), 20, [], null, new(11, 22, 33, 44, 1))
            { PlayerIdentity003 = personality, OpponentIdentity003 = 77, CatchTutorial002 = wally };
        return new(11, BattleVisualKind003.Faint, actor, 84, view, view);
    }

    [Theory]
    [InlineData(5, 86, 2)]
    [InlineData(2, 105, 2)]
    [InlineData(1, 104, 1)]
    public void TwoSourceLaunchesKeepTheFirstDisplacementAndCompleteBothTasks(uint personality, int complete, int step)
    {
        var reaction = SourceKnockoutReaction002.For(Clip(personality))!;
        Assert.Equal("BACK_ANIM_TRIANGLE_DOWN", reaction.Family);
        Assert.Equal("SOURCE_CALLBACK_AVAILABLE", reaction.AnimationStatus);
        Assert.Equal(complete, reaction.CallbackCompleteTick);
        Assert.Equal(complete + 1, reaction.WaitCompleteTick);
        Assert.Equal(new(0, 0, 0, false), reaction.At(64));
        Assert.Equal(new(0, 0, 1, false), reaction.At(65));
        Assert.Equal(new(step, step, 2, false), reaction.At(66));
        Assert.Equal(new(step * 2, step * 2, 2, false), reaction.At(67));
        Assert.Equal(new(step, step, 2, false), reaction.At(complete - 1));
        Assert.Equal(new(step, step, 0, true), reaction.At(complete));
        Assert.Equal(new(step, step, 0, true), reaction.At(complete + 70));
    }

    [Theory]
    [InlineData(5, 67)]
    [InlineData(2, 67)]
    [InlineData(2, 86)]
    public void NormalAndFastCyclesMatchLiteralSourceCoordinates(uint personality, int start)
    {
        int[] x = [4,6,8,10,12,14,10,6,2,-2,-6,-10,-8,-6,-4,-2,0,2];
        int[] y = [4,6,8,10,12,14,14,14,14,14,14,14,12,10,8,6,4,2];
        var reaction = SourceKnockoutReaction002.For(Clip(personality))!;
        for (int i = 0; i < x.Length; i++)
            Assert.Equal(new(x[i], y[i], 2, false), reaction.At(start + i));
    }

    [Fact]
    public void SlowCycleMatchesTheIndependentThirtySixSourceSteps()
    {
        int[] x = [2,3,4,5,6,7,8,9,10,11,12,13,11,9,7,5,3,1,-1,-3,-5,-7,-9,-11,-10,-9,-8,-7,-6,-5,-4,-3,-2,-1,0,1];
        int[] y = [2,3,4,5,6,7,8,9,10,11,12,13,13,13,13,13,13,13,13,13,13,13,13,13,12,11,10,9,8,7,6,5,4,3,2,1];
        var reaction = SourceKnockoutReaction002.For(Clip(1))!;
        for (int i = 0; i < 36; i++) Assert.Equal(new(x[i], y[i], 2, false), reaction.At(67 + i));
    }

    [Fact]
    public void BothNormalCriesUseLiteralPanTenAndDuckMusicEvenAtOneHp()
    {
        var clip = Clip(2);
        var reaction = SourceKnockoutReaction002.For(clip)!;
        var boundary = new SourceCryBoundary001();
        BattleVisualSample003 Sample(int tick) => new(clip.Before, clip, tick, true, BattleTransition003.Slice, null, 0)
            { Knockout002 = [new(reaction, tick)] };
        Assert.Empty(boundary.ObserveKnockout002(Sample(64)));
        var first = Assert.Single(boundary.ObserveKnockout002(Sample(65)));
        var second = Assert.Single(boundary.ObserveKnockout002(Sample(66)));
        Assert.Equal(new long[] { 22, 23 }, new[] { first.Sequence, second.Sequence });
        foreach (var cue in new[] { first.Cue!, second.Cue! })
        {
            Assert.Equal("CRY_MODE_NORMAL", cue.Mode);
            Assert.Equal(10, cue.SourcePan);
            Assert.Equal((byte)120, cue.SourceVolume);
            Assert.True(cue.DucksBattleMusic);
        }
        Assert.Empty(boundary.ObserveKnockout002(Sample(66)));
        Assert.Empty(boundary.ObserveKnockout002(Sample(140)));
        Assert.Equal(new Sfc32State(11, 22, 33, 44, 1), clip.Before.RandomState);
    }

    [Fact]
    public void UnimplementedFrontFamilyIsExplicitAndWallyPlayerDoesNotLaunchTheGenericReaction()
    {
        var clip = Clip(2, actor: 0);
        var reaction = SourceKnockoutReaction002.For(clip with
        {
            Before = clip.Before with { Opponent = SpeciesId.Poochyena }
        })!;
        Assert.Equal("SOURCE_FAMILY_PENDING", reaction.AnimationStatus);
        Assert.Null(reaction.CallbackCompleteTick);
        Assert.Throws<NotSupportedException>(() => reaction.At(65));
        Assert.Null(SourceKnockoutReaction002.For(Clip(2, actor: 0, wally: true)));
        var both = Clip(2);
        Assert.Null(SourceKnockoutReaction002.For(both with { Before = both.Before with { PlayerHp = 0 } }));
    }
}
