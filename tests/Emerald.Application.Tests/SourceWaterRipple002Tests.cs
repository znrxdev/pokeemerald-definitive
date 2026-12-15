using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class SourceWaterRipple002Tests
{
    [Fact]
    public void TheSourceSineWrapsAndAmplitudeStopsAtThirtyThreePixels()
    {
        // Literal values calculated from Ripple_Main and the original Q8.8 trig.c table.
        (int Tick, int Line, int Offset)[] samples =
        [
            (0,0,0), (0,53,0), (1,47,0), (2,21,2), (7,13,9), (10,106,-15),
            (21,0,27), (21,112,-4), (22,0,27), (22,32,-7), (22,159,32),
            (41,110,32), (64,96,-13), (79,63,-20), (80,0,33), (94,159,19)
        ];
        foreach (var (tick, line, offset) in samples)
            Assert.Equal(offset, SourceWaterRipple.VerticalOffset(tick, line));
        var offsets = from tick in Enumerable.Range(0, 95)
                      from line in Enumerable.Range(0, 160)
                      select SourceWaterRipple.VerticalOffset(tick, line);
        Assert.Equal(-33, offsets.Min());
        Assert.Equal(33, offsets.Max());
    }

    [Fact]
    public void FadeStartsOnTimerEightyOneAndAlternatesTheNativeBanks()
    {
        // RunTasks starts the fade with the BG update. UpdatePaletteFade
        // processes OBJ in that same game loop, then adds four every pair.
        (int Background, int Sprites)[] expected =
        [
            (0,0), (0,0), (4,0), (4,4), (8,4), (8,8), (12,8), (12,12),
            (16,12), (16,16), (16,16), (16,16), (16,16), (16,16), (16,16), (16,16)
        ];
        Assert.Equal(expected, Enumerable.Range(79, 16).Select(SourceWaterRipple.Palette));
        Assert.Equal(143, SourceWaterRipple.Duration);
    }

    [Theory]
    [InlineData(CampaignBattleTerrain.Pond, 10, false, true, BattleTransition.Ripple)]
    [InlineData(CampaignBattleTerrain.Water, 11, false, true, BattleTransition.Ripple)]
    [InlineData(CampaignBattleTerrain.Pond, 9, false, true, BattleTransition.Wave)]
    [InlineData(CampaignBattleTerrain.Pond, 10, false, false, BattleTransition.WhiteBars)]
    [InlineData(CampaignBattleTerrain.Pond, 10, true, true, BattleTransition.AngledWipes)]
    [InlineData(CampaignBattleTerrain.Grass, 10, false, true, BattleTransition.WhiteBars)]
    public void PlaybackUsesRippleForOrdinaryWaterWhenItsFieldPlanesAreAvailable(
        CampaignBattleTerrain terrain, byte enemyLevel, bool trainer, bool ripple, BattleTransition expected)
    {
        var before = new CampaignBattleSnapshot("ripple", 0, "Actions", 0, true, 0, 0, "",
            SpeciesId.Treecko, SpeciesId.Wingull, 10, enemyLevel, 20, 20, 20, 20, [], null,
            new Sfc32Random(5).Capture()) { Terrain = terrain };
        var playback = new BattleVisualPlayback();
        playback.Observe(before, trainer, worldRipple: ripple);
        Assert.Equal(expected, playback.Sample.Transition);
        if (expected == BattleTransition.Ripple) Assert.Equal(143, playback.Sample.Event!.Duration);
        Assert.Equal(before.RandomState, playback.Sample.Snapshot!.RandomState);
    }
}
