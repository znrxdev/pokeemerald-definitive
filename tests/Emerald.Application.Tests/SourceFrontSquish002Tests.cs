using System.Text.Json;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class SourceFrontSquish002Tests
{
    private static SourceKnockoutReaction002 Reaction(ushort species, uint pid)
    {
        var view = new CampaignBattleSnapshot("front-squish", 1, "Message", 0, true, 0, 0, "Tackle!",
            SpeciesId.Ralts, (SpeciesId)species, 5, 5, 0, 20, 1, 20, [], null, new(11, 22, 33, 44, 1))
        {
            OpponentIdentity003 = pid
        };
        return SourceKnockoutReaction002.For(new(1, BattleVisualKind003.Faint, 0, 82, view, view))!;
    }

    [Fact]
    public void SourceVectorsPreserveBothTracksAndTheTaskBoundaryRegardlessOfNature()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Corpus", "front-squish-source-vectors002.json");
        using var document = JsonDocument.Parse(File.ReadAllBytes(path));
        var cases = document.RootElement.GetProperty("Cases").EnumerateArray().ToArray();
        Assert.Equal(9, cases.Length);
        foreach (var row in cases)
        {
            ushort species = row.GetProperty("Species").GetUInt16();
            int complete = row.GetProperty("Complete").GetInt32();
            foreach (uint pid in new uint[] { 2, 5, 1 })
            {
                var reaction = Reaction(species, pid);
                Assert.Equal(row.GetProperty("Family").GetString(), reaction.Family);
                Assert.Equal(complete, reaction.CallbackCompleteTick);
                Assert.Equal(complete + 1, reaction.WaitCompleteTick);
                foreach (var frame in row.GetProperty("Samples").EnumerateArray())
                {
                    int tick = frame[0].GetInt32();
                    int y = frame[1].GetInt32();
                    var expected = new SourceAffinePose002(0, y, frame[2].GetInt32(), frame[3].GetInt32(),
                        frame[4].GetBoolean());
                    Assert.Equal(expected, reaction.AffineAt(tick));
                    Assert.Equal(frame[5].GetInt32(), reaction.GraphicFrameAt(tick));
                    Assert.Equal(frame[6].GetBoolean(), reaction.GraphicEndedAt(tick));
                    Assert.Equal(new(0, y, frame[7].GetInt32(), tick >= complete), reaction.At(tick));
                }
            }
        }
    }

    [Fact]
    public void GulpinKeepsItsSexAndPaletteWhenTheImageChanges()
    {
        var reaction = Reaction(316, 5);
        Assert.Null(reaction.FrameResourceAt(79, false, true));
        Assert.EndsWith("316-normal-1.png", reaction.FrameResourceAt(80, false));
        Assert.EndsWith("316-shiny-1.png", reaction.FrameResourceAt(80, true));
        Assert.EndsWith("316-female-normal-1.png", reaction.FrameResourceAt(80, false, true));
        Assert.EndsWith("316-female-shiny-1.png", reaction.FrameResourceAt(80, true, true));
        Assert.Null(reaction.FrameResourceAt(94, true, true));
        Assert.EndsWith("252-shiny-1.png", Reaction(252, 5).FrameResourceAt(72, true, true));
    }
}
