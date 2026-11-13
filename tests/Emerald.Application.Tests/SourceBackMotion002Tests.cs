using System.Text.Json;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class SourceBackMotion002Tests
{
    private sealed record Sample(int Tick, int X, int Y, int Counter, bool Ended);
    private sealed record Case(string Family, uint Personality, int Duration, int Complete, Sample[] Samples);
    private sealed record Corpus(int Schema, string SourceSHA256, Case[] Cases);

    private static BattleVisualEvent003 Clip(ushort species, uint personality)
    {
        var view = new CampaignBattleSnapshot("back-contract", 1, "Message", 0, true, 0, 0, "Tackle!",
            (SpeciesId)species, SpeciesId.Ralts, 5, 5, 10, 20, 0, 20, [], null, new(11, 22, 33, 44, 1))
            { PlayerIdentity003 = personality };
        return new(17, BattleVisualKind003.Faint, 1, 84, view, view);
    }

    [Fact]
    public void AllThreeFamiliesMatchTheIndependentSourceTrajectoryAndTaskBoundaries()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Corpus", "back-motion-source-vectors002.json");
        var corpus = JsonSerializer.Deserialize<Corpus>(File.ReadAllText(path))!;
        Assert.Equal(1, corpus.Schema);
        Assert.Equal("2f653ee5615065dd91bc3552fea395aa9db4c148d20daf00590477abfd1015d5", corpus.SourceSHA256);
        Assert.Equal(9, corpus.Cases.Length);
        foreach (var row in corpus.Cases)
        {
            ushort species = row.Family switch
            {
                "BACK_ANIM_CONCAVE_ARC_LARGE" => 252,
                "BACK_ANIM_CONCAVE_ARC_SMALL" => 255,
                "BACK_ANIM_H_SLIDE" => 258,
                _ => throw new InvalidDataException("Unexpected source oracle family.")
            };
            var clip = Clip(species, row.Personality);
            var motion = new SourceBackMotion002(row.Family, row.Personality);
            var reaction = SourceKnockoutReaction002.For(clip)!;
            Assert.Equal(row.Duration, motion.Duration);
            Assert.Equal(row.Complete, reaction.CallbackCompleteTick);
            Assert.Equal(row.Complete + 1, reaction.WaitCompleteTick);
            foreach (var point in row.Samples)
            {
                var actual = reaction.At(point.Tick);
                Assert.True(actual == new SourceKnockoutReaction002.Pose(point.X, point.Y, point.Counter, point.Ended),
                    $"{row.Family}, PID{row.Personality}, F{point.Tick}: expected {point}, actual {actual}");
            }
            Assert.Equal(new(0, 0, 0, true), reaction.At(row.Complete + 50));
            Assert.Equal(new Sfc32State(11, 22, 33, 44, 1), clip.Before.RandomState);
        }
    }

    [Theory]
    [InlineData(252, "BACK_ANIM_CONCAVE_ARC_LARGE", 111)]
    [InlineData(183, "BACK_ANIM_CONCAVE_ARC_SMALL", 111)]
    [InlineData(255, "BACK_ANIM_CONCAVE_ARC_SMALL", 111)]
    [InlineData(259, "BACK_ANIM_CONCAVE_ARC_SMALL", 111)]
    [InlineData(261, "BACK_ANIM_CONCAVE_ARC_SMALL", 111)]
    [InlineData(276, "BACK_ANIM_CONCAVE_ARC_SMALL", 111)]
    [InlineData(72, "BACK_ANIM_H_SLIDE", 109)]
    [InlineData(258, "BACK_ANIM_H_SLIDE", 109)]
    [InlineData(270, "BACK_ANIM_H_SLIDE", 109)]
    public void TheSharedFamilyUnlocksEachSourceSpeciesWithoutPerNpcRules(ushort species, string family, int complete)
    {
        var reaction = SourceKnockoutReaction002.For(Clip(species, 5))!;
        Assert.Equal(family, reaction.Family);
        Assert.Equal("SOURCE_CALLBACK_AVAILABLE", reaction.AnimationStatus);
        Assert.Equal(complete, reaction.CallbackCompleteTick);
    }

    [Fact]
    public void UnimplementedFamiliesStayExplicitAndSignedShiftNegationIsPreserved()
    {
        Assert.Throws<NotSupportedException>(() => new SourceBackMotion002("BACK_ANIM_V_STRETCH", 2));
        var large = new SourceBackMotion002("BACK_ANIM_CONCAVE_ARC_LARGE", 5);
        Assert.Equal((2, 0), large.At(42)); // phase252, -Sin after the arithmetic shift.
        Assert.Equal((0, 0), large.At(43));
        var small = new SourceBackMotion002("BACK_ANIM_CONCAVE_ARC_SMALL", 2);
        Assert.Equal((1, 0), small.At(32)); // hold after the last phase248 sample.
        Assert.Equal((0, 0), small.At(33)); // restart of the second cycle.
    }
}
