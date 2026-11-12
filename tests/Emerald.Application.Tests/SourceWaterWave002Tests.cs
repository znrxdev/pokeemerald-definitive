using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class SourceWaterWave002Tests
{
    [Fact]
    public void TheWipeClampsAndFinishesOnTheNativeScanline()
    {
        // Literal values from battle_transition.c Wave_Main and the original trig.c table.
        (int Tick, int Line, int X)[] samples =
        [
            (0,0,8), (0,16,48), (0,48,0), (0,159,11), (1,0,31), (10,40,128),
            (16,15,175), (20,100,131), (33,44,232), (33,12,240), (34,40,240), (34,159,240)
        ];
        foreach (var (tick, line, x) in samples)
            Assert.Equal(x, SourceWaterWave002.LeftBoundary(tick, line));
        Assert.All(Enumerable.Range(0, 160), line => Assert.Equal(240, SourceWaterWave002.LeftBoundary(34, line)));
        Assert.Equal(84, SourceWaterWave002.Duration);
    }

    [Fact]
    public void TheSharedIntroUsesThreeCompleteGrayBlends()
    {
        int[] pulse = [2,4,6,8,10,12,14,16,14,12,10,8,6,4,2,0];
        Assert.Equal(pulse.Concat(pulse).Concat(pulse),
            Enumerable.Range(0, 48).Select(SourceWaterWave002.GrayBlend));
        Assert.Equal((byte)90, SourcePaletteFade005.BlendChannel(255, 16, 11));
        Assert.Equal((byte)173, SourcePaletteFade005.BlendChannel(255, 8, 11));
        Assert.Equal((byte)123, SourcePaletteFade005.BlendChannel(255, 8));
    }

    [Theory]
    [InlineData(CampaignBattleTerrain002.Pond, 9, false, true)]
    [InlineData(CampaignBattleTerrain002.Water, 9, false, true)]
    [InlineData(CampaignBattleTerrain002.Pond, 10, false, false)]
    [InlineData(CampaignBattleTerrain002.Water, 11, false, false)]
    [InlineData(CampaignBattleTerrain002.Pond, 9, true, false)]
    [InlineData(CampaignBattleTerrain002.Grass, 9, false, false)]
    public void PlaybackUsesWaveOnlyForAnOrdinaryWeakerWaterOpponent(
        CampaignBattleTerrain002 terrain, byte enemyLevel, bool trainer, bool wave)
    {
        var before = new CampaignBattleSnapshot("wave", 0, "Actions", 0, true, 0, 0, "",
            SpeciesId.Treecko, SpeciesId.Wingull, 10, enemyLevel, 20, 20, 20, 20, [], null,
            new Sfc32Random(5).Capture()) { Terrain002 = terrain };
        var playback = new BattleVisualPlayback003();
        playback.Observe(before, trainer);
        Assert.Equal(wave, playback.Sample.Transition == BattleTransition003.Wave);
        if (wave) Assert.Equal(84, playback.Sample.Event!.Duration);
        Assert.Equal(before.RandomState, playback.Sample.Snapshot!.RandomState);
    }
}
