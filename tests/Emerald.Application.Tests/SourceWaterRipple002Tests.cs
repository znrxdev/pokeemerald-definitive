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
            Assert.Equal(offset, SourceWaterRipple002.VerticalOffset(tick, line));
        var offsets = from tick in Enumerable.Range(0, 95)
                      from line in Enumerable.Range(0, 160)
                      select SourceWaterRipple002.VerticalOffset(tick, line);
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
        Assert.Equal(expected, Enumerable.Range(79, 16).Select(SourceWaterRipple002.Palette));
        Assert.Equal(143, SourceWaterRipple002.Duration);
    }

    [Theory]
    [InlineData(CampaignBattleTerrain002.Pond, 10, false, true, BattleTransition003.Ripple)]
    [InlineData(CampaignBattleTerrain002.Water, 11, false, true, BattleTransition003.Ripple)]
    [InlineData(CampaignBattleTerrain002.Pond, 9, false, true, BattleTransition003.Wave)]
    [InlineData(CampaignBattleTerrain002.Pond, 10, false, false, BattleTransition003.WhiteBars)]
    [InlineData(CampaignBattleTerrain002.Pond, 10, true, true, BattleTransition003.AngledWipes)]
    [InlineData(CampaignBattleTerrain002.Grass, 10, false, true, BattleTransition003.WhiteBars)]
    public void PlaybackUsesRippleForOrdinaryWaterWhenItsFieldPlanesAreAvailable(
        CampaignBattleTerrain002 terrain, byte enemyLevel, bool trainer, bool ripple, BattleTransition003 expected)
    {
        var before = new CampaignBattleSnapshot("ripple", 0, "Actions", 0, true, 0, 0, "",
            SpeciesId.Treecko, SpeciesId.Wingull, 10, enemyLevel, 20, 20, 20, 20, [], null,
            new Sfc32Random(5).Capture()) { Terrain002 = terrain };
        var playback = new BattleVisualPlayback003();
        playback.Observe(before, trainer, worldRipple002: ripple);
        Assert.Equal(expected, playback.Sample.Transition);
        if (expected == BattleTransition003.Ripple) Assert.Equal(143, playback.Sample.Event!.Duration);
        Assert.Equal(before.RandomState, playback.Sample.Snapshot!.RandomState);
    }
}
