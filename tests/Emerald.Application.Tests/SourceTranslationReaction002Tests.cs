using System.Text.Json;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class SourceTranslationReaction002Tests
{
    private sealed record Sample(int Tick, int X, int Y, int Counter, bool Ended, int Frame, bool GraphicEnded);
    private sealed record Case(string Family, bool Player, ushort Species, uint Personality, int Duration,
        int Complete, Sample[] Samples);
    private sealed record Corpus(int Schema, string SourceSHA256, Case[] Cases);

    private static BattleVisualEvent003 Clip(bool player, ushort species, uint pid)
    {
        var view = new CampaignBattleSnapshot("translation-contract", 1, "Message", 0, true, 0, 0, "Tackle!",
            player ? (SpeciesId)species : SpeciesId.Treecko, player ? SpeciesId.Ralts : (SpeciesId)species,
            5, 5, (ushort)(player ? 10 : 0), 20, (ushort)(player ? 0 : 10), 20, [], null, new(11, 22, 33, 44, 1))
            { PlayerIdentity003 = pid, OpponentIdentity003 = pid };
        return new(19, BattleVisualKind003.Faint, player ? 1 : 0, 84, view, view);
    }

    [Fact]
    public void ConvexArcsAndFrontTrackMatchAllIndependentSourcePointsAndTaskBoundaries()
    {
        var corpus = JsonSerializer.Deserialize<Corpus>(File.ReadAllText(Path.Combine(
            AppContext.BaseDirectory, "Corpus", "translation-source-vectors002.json")))!;
        Assert.Equal(1, corpus.Schema);
        Assert.Equal("3765605845de42b1ff125e63caf814f65c0e3f5d959b85f62b13aa7f2be0f3f9", corpus.SourceSHA256);
        Assert.Equal(6, corpus.Cases.Length);
        Assert.Equal(490, corpus.Cases.Sum(row => row.Samples.Length));
        foreach (var row in corpus.Cases)
        {
            var clip = Clip(row.Player, row.Species, row.Personality);
            var reaction = SourceKnockoutReaction002.For(clip)!;
            Assert.Equal(row.Family, reaction.Family);
            Assert.Equal("SOURCE_CALLBACK_AVAILABLE", reaction.AnimationStatus);
            Assert.Equal(row.Complete, reaction.CallbackCompleteTick);
            Assert.Equal(row.Complete + 1, reaction.WaitCompleteTick);
            if (row.Player) Assert.Equal(row.Duration, new SourceBackMotion002(row.Family, row.Personality).Duration);
            foreach (var point in row.Samples)
            {
                var actual = reaction.At(point.Tick);
                Assert.True(actual == new SourceKnockoutReaction002.Pose(point.X, point.Y, point.Counter, point.Ended),
                    $"{row.Family},PID{row.Personality},F{point.Tick}: expected {point}, actual {actual}");
                Assert.Equal(point.Frame, reaction.GraphicFrameAt(point.Tick));
                Assert.Equal(point.Tick < 65 || point.GraphicEnded, reaction.GraphicEndedAt(point.Tick));
            }
            Assert.Equal(new(0, 0, 0, true), reaction.At(row.Complete + 50));
            Assert.Equal(0, reaction.GraphicFrameAt(row.Complete + 50));
            Assert.Equal(new Sfc32State(11, 22, 33, 44, 1), clip.Before.RandomState);
        }
    }

    [Theory]
    [InlineData(118)]
    [InlineData(278)]
    [InlineData(279)]
    [InlineData(313)]
    public void ConvexSourceFamilyIsSharedAcrossAllFourSpecies(ushort species)
    {
        var reaction = SourceKnockoutReaction002.For(Clip(true, species, 2))!;
        Assert.Equal("BACK_ANIM_CONVEX_DOUBLE_ARC", reaction.Family);
        Assert.Equal(169, reaction.CallbackCompleteTick);
        Assert.Equal(new(-16, 0, 2, false), reaction.At(83));
        Assert.Equal(new(16, 0, 2, false), reaction.At(117));
        Assert.Equal(new(-16, 0, 2, false), reaction.At(151));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(5)]
    [InlineData(1)]
    public void FrontMovementCompletionDoesNotFinishTheStillRunningImageTrack(uint pid)
    {
        var reaction = SourceKnockoutReaction002.For(Clip(false, 263, pid))!;
        Assert.Equal(new(0, 0, 2, false), reaction.At(108));
        Assert.Equal(1, reaction.GraphicFrameAt(108));
        Assert.False(reaction.GraphicEndedAt(111));
        Assert.True(reaction.GraphicEndedAt(112));
        Assert.Equal(new(0, 0, 2, false), reaction.At(112));
        Assert.Equal(new(0, 0, 0, true), reaction.At(113));
        Assert.Equal(114, reaction.WaitCompleteTick);
        Assert.EndsWith("263-normal-1.png", reaction.FrameResourceAt(93, false));
        Assert.EndsWith("263-shiny-1.png", reaction.FrameResourceAt(105, true));
        Assert.Null(reaction.FrameResourceAt(99, false));
        Assert.Null(reaction.FrameResourceAt(114, true));
    }

    [Fact]
    public void FrontTranslationVectorsPreserveTheTwoRequestsAndTheSeparateGraphicWait()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Corpus", "front-translation-source-vectors002.json");
        using var document = JsonDocument.Parse(File.ReadAllBytes(path));
        var cases = document.RootElement.GetProperty("Cases").EnumerateArray().ToArray();
        Assert.Equal(5, cases.Length);
        foreach (var row in cases)
        {
            ushort species = row.GetProperty("Species").GetUInt16();
            int complete = row.GetProperty("Complete").GetInt32();
            var reaction = SourceKnockoutReaction002.For(Clip(false, species, 2))!;
            Assert.Equal(row.GetProperty("Family").GetString(), reaction.Family);
            Assert.Equal(complete, reaction.CallbackCompleteTick);
            Assert.Equal(complete + 1, reaction.WaitCompleteTick);
            foreach (var frame in row.GetProperty("Samples").EnumerateArray())
            {
                int tick = frame[0].GetInt32();
                Assert.Null(reaction.AffineAt(tick));
                Assert.Equal(new(frame[1].GetInt32(), frame[2].GetInt32(), frame[5].GetInt32(), tick >= complete),
                    reaction.At(tick));
                Assert.Equal(frame[3].GetInt32(), reaction.GraphicFrameAt(tick));
                Assert.Equal(frame[4].GetBoolean(), reaction.GraphicEndedAt(tick));
            }
        }
        var duskull = SourceKnockoutReaction002.For(Clip(false, 355, 2))!;
        Assert.Equal(new(-1, -1, 2, false), duskull.At(66));
        Assert.Equal(new(-2, -2, 2, false), duskull.At(67));
        Assert.Equal(new(-1, -1, 0, true), duskull.At(143));
        var seedot = SourceKnockoutReaction002.For(Clip(false, 273, 2))!;
        Assert.Equal(new(1, 0, 2, false), seedot.At(131));
        Assert.Equal(new(0, 0, 2, false), seedot.At(132));
    }

    [Fact]
    public void AnAffineOrUnreviewedFamilyDoesNotBecomeAnApproximateTranslation()
    {
        var reaction = SourceKnockoutReaction002.For(Clip(false, 258, 2))!;
        Assert.Equal("ANIM_CIRCULAR_STRETCH_TWICE", reaction.Family);
        Assert.NotNull(reaction.AffineAt(68));
        Assert.Throws<NotSupportedException>(() => new SourceFrontMotion002(reaction.Family));
        Assert.Throws<NotSupportedException>(() => new SourceBackMotion002(reaction.Family, 2));
        Assert.Throws<NotSupportedException>(() => new SourceAffineMotion002("ANIM_CIRCLE_C_CLOCKWISE", 2));
    }
}
