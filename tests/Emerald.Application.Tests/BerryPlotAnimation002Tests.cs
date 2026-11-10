using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class BerryPlotAnimation002Tests
{
    [Fact]
    public void ChangedStageWaitsForTheOriginalAnimationEndAndUsesTwoSourcePhases()
    {
        var sprout=new BerryTreeState002(3,BerryStage002.Sprouted,1,0,0,0,false,100,0);
        var tall=sprout with{Stage=BerryStage002.Taller,MinutesUntilNextStage=180};
        var animation=new BerryPlotAnimation002(sprout);
        for(int i=0;i<63;i++) animation.Tick(tall);
        Assert.Equal(BerryStage002.Sprouted,animation.Snapshot.Stage);
        Assert.False(animation.Snapshot.Sparkling);
        animation.Tick(tall);
        Assert.Equal(0,animation.Snapshot.EffectTick);
        Assert.True(animation.Snapshot.Sparkling);
        for(int i=0;i<63;i++) animation.Tick(tall);
        Assert.Equal(BerryStage002.Sprouted,animation.Snapshot.Stage);
        animation.Tick(tall);
        Assert.Equal(BerryStage002.Taller,animation.Snapshot.Stage);
        Assert.Equal(64,animation.Snapshot.EffectTick);
        Assert.True(animation.Snapshot.Sparkling);
        for(int i=0;i<64;i++) animation.Tick(tall);
        Assert.False(animation.Snapshot.Sparkling);
        Assert.Equal(128,animation.Snapshot.EffectTick);
        for(int i=0;i<63;i++) animation.Tick(tall);
        Assert.Equal(191,animation.Snapshot.EffectTick);
        animation.Tick(tall);
        Assert.Null(animation.Snapshot.EffectTick);
    }

    [Fact]
    public void NaturalWitherSparklesWhileHarvestKeepsTheSoilWithoutTheWitherEffect()
    {
        var ripe=new BerryTreeState002(7,BerryStage002.Ripe,1,2,0,9,false,100,0);
        var expired=new BerryPlotAnimation002(ripe);
        var harvested=new BerryPlotAnimation002(ripe);
        harvested.JustPicked();
        for(int i=0;i<192;i++)
        {
            expired.Tick(BerryTreeState002.Empty);
            harvested.Tick(BerryTreeState002.Empty);
        }
        Assert.False(expired.Snapshot.Visible);
        Assert.False(harvested.Snapshot.Visible);
        Assert.Equal(0,expired.Snapshot.EffectTick);
        Assert.Null(harvested.Snapshot.EffectTick);
        harvested.Tick(new(7,BerryStage002.Planted,180,0,0,0,false,100,0));
        Assert.True(harvested.Snapshot.Sparkling);
    }
}
