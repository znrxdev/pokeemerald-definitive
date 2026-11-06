using Xunit;

namespace Emerald.Application.Tests;

public sealed class PokemonCenterHealEffect005Tests
{
    private static void Until(PokemonCenterHealEffect005 effect,int tick,bool inactive=true)
    {
        for(int i=effect.Snapshot.ElapsedTick+1;i<=tick;i++)effect.Advance(i,inactive);
    }

    [Theory]
    [InlineData(1,33,186)][InlineData(2,58,211)][InlineData(3,83,236)]
    [InlineData(4,108,261)][InlineData(5,133,286)][InlineData(6,158,311)]
    public void PartySizesUseIndependentSourcePlacementAndCompletionBoundaries(int count,int fanfareTick,int completeTick)
    {
        var effect=new PokemonCenterHealEffect005("nurse","MAP_OLDALE_TOWN_POKEMON_CENTER_1F",count);
        var expected=new[]{(93,36),(99,36),(93,40),(99,40),(93,44),(99,44)};
        Assert.Empty(effect.Snapshot.Balls);
        for(int i=0;i<count;i++)
        {
            int at=1+i*25;Until(effect,at);
            Assert.Equal(i+1,effect.Snapshot.Balls.Count);
            var ball=effect.Snapshot.Balls[i];Assert.Equal(expected[i],(ball.CenterX,ball.CenterY));Assert.Equal(at,ball.PlacedAtTick);
        }
        Until(effect,fanfareTick-1);Assert.DoesNotContain(effect.Cues,c=>c.Fanfare);
        Until(effect,fanfareTick);Assert.Single(effect.Cues,c=>c.Fanfare);
        Assert.Equal("MUS_HEAL",effect.Cues.Last().Identity);Assert.Equal(fanfareTick,effect.Cues.Last().ElapsedTick);
        Until(effect,completeTick-1);Assert.False(effect.Complete);
        Until(effect,completeTick);Assert.True(effect.Complete);Assert.False(effect.Active);
        Assert.Empty(effect.Snapshot.Balls);Assert.False(effect.Snapshot.MonitorVisible);
        Assert.Equal(count,effect.Cues.Count(c=>c.Identity=="SE_BALL"));
        Assert.Equal(Enumerable.Range(1,count+1).Select(i=>(long)i),effect.Cues.Select(c=>c.Sequence));
        Assert.All(effect.Cues,c=>Assert.Equal("nurse",c.ExecutionId));
    }

    [Theory]
    [InlineData(34,true,0)][InlineData(49,true,0)][InlineData(50,true,1)]
    [InlineData(66,true,0)][InlineData(161,true,1)][InlineData(162,true,1)][InlineData(163,false,1)]
    public void MonitorUsesEightSixteenTickPicturesThenCallbackCleanup(int tick,bool visible,int frame)
    {
        var effect=new PokemonCenterHealEffect005("nurse","MAP_OLDALE_TOWN_POKEMON_CENTER_1F",1);Until(effect,tick);
        Assert.Equal(visible,effect.Snapshot.MonitorVisible);Assert.Equal(frame,effect.Snapshot.MonitorFrame);
        Assert.Equal(124,effect.Snapshot.MonitorCenterX);Assert.Equal(24,effect.Snapshot.MonitorCenterY);
    }

    [Theory]
    [InlineData(34,1,0,16,12,8,0)][InlineData(41,1,1,12,8,0,16)]
    [InlineData(129,1,0,16,12,8,0)][InlineData(130,2,0,16,16,16,16)]
    [InlineData(137,2,1,12,12,12,12)][InlineData(153,2,3,0,0,0,0)]
    public void PaletteWaveAndTogetherStagesPreserveSourcePhaseOrder(int tick,int mode,int counter,int entry3,int entry2,int entry6,int entry8)
    {
        var effect=new PokemonCenterHealEffect005("nurse","MAP_OLDALE_TOWN_POKEMON_CENTER_1F",1);Until(effect,tick);
        Assert.Equal(mode,effect.Snapshot.PaletteMode);Assert.Equal(counter,effect.Snapshot.PaletteCounter);
        Assert.Equal(entry3,PokemonCenterHealEffect005.BallPaletteIntensity(3,mode,counter));
        Assert.Equal(entry2,PokemonCenterHealEffect005.BallPaletteIntensity(2,mode,counter));
        Assert.Equal(entry6,PokemonCenterHealEffect005.BallPaletteIntensity(6,mode,counter));
        Assert.Equal(entry8,PokemonCenterHealEffect005.BallPaletteIntensity(8,mode,counter));
        Assert.Equal(entry3,PokemonCenterHealEffect005.BallPaletteIntensity(5,mode,counter));
        Assert.Equal(0,PokemonCenterHealEffect005.BallPaletteIntensity(7,mode,counter));
    }

    [Fact]public void BallsDisappearBeforeWaitingForExternalFanfareAndEffectCannotFinishEarly()
    {
        var effect=new PokemonCenterHealEffect005("nurse","MAP_OLDALE_TOWN_POKEMON_CENTER_1F",1);
        Until(effect,182,false);Assert.Single(effect.Snapshot.Balls);
        Until(effect,183,false);Assert.Empty(effect.Snapshot.Balls);Assert.False(effect.Complete);
        Until(effect,230,false);Assert.Equal(PokemonCenterHealPhase005.WaitingForFanfare,effect.Snapshot.Phase);
        effect.Advance(231,true);Assert.False(effect.Complete);
        effect.Advance(232,true);Assert.True(effect.Complete);
        Assert.Single(effect.Cues,c=>c.Fanfare);
    }

    [Fact]public void DuplicateRenderDoesNotAdvanceAndNonconsecutiveTicksRejectWithoutChangingCues()
    {
        var effect=new PokemonCenterHealEffect005("nurse","MAP_OLDALE_TOWN_POKEMON_CENTER_1F",1);
        effect.Advance(800,false);var first=effect.Snapshot;
        effect.Advance(800,true);Assert.Equal(first.ElapsedTick,effect.Snapshot.ElapsedTick);Assert.Equal(first.Balls,effect.Snapshot.Balls);
        Assert.Throws<InvalidOperationException>(()=>effect.Advance(802,true));
        Assert.Throws<InvalidOperationException>(()=>effect.Advance(799,true));
        Assert.Single(effect.Cues);Assert.Equal(1,effect.Snapshot.ElapsedTick);
        effect.Advance(801,false);Assert.Equal(2,effect.Snapshot.ElapsedTick);
    }

    [Fact]public void CancellationRequiresOwnerAndLeavesNoRenderableEffect()
    {
        var effect=new PokemonCenterHealEffect005("nurse","MAP_OLDALE_TOWN_POKEMON_CENTER_1F",2);Until(effect,30);
        Assert.Throws<InvalidOperationException>(()=>effect.Cancel("another-event"));Assert.True(effect.Active);
        effect.Cancel("nurse");Assert.False(effect.Active);Assert.False(effect.Complete);
        Assert.Equal(PokemonCenterHealPhase005.Cancelled,effect.Snapshot.Phase);Assert.Empty(effect.Snapshot.Balls);
        int cues=effect.Cues.Count;effect.Advance(31,false);Assert.Equal(cues,effect.Cues.Count);
    }

    [Theory][InlineData(0)][InlineData(7)][InlineData(-1)]
    public void UnsupportedZeroOrUnrepresentedNonEggCountsReject(int count)
        =>Assert.Throws<ArgumentOutOfRangeException>(()=>new PokemonCenterHealEffect005("nurse","MAP_OLDALE_TOWN_POKEMON_CENTER_1F",count));

    [Theory][InlineData(0,0)][InlineData(7,0)][InlineData(8,9)][InlineData(39,9)][InlineData(40,0)][InlineData(49,0)][InlineData(50,0)]
    public void NurseBowUsesOriginalPictureNineOnlyInTheThirtyTwoTickMiddle(int elapsed,int frame)
    {Assert.Equal(50,PokemonCenterHealEffect005.NurseBowHeldDuration);Assert.Equal(frame,PokemonCenterHealEffect005.NurseBowSourceFrame(elapsed));}
}
