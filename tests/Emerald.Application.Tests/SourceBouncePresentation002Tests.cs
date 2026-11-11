using Emerald.Battle;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class SourceBouncePresentation002Tests
{
    [Theory]
    [InlineData(0,4096,256)]
    [InlineData(6,256,256)]
    [InlineData(11,256,682)]
    [InlineData(18,564,682)]
    [InlineData(23,4096,-16384)]
    [InlineData(24,4096,-16384)]
    public void LiteralNativeAffineCommandsHaveTheirExpectedMatrices(int tick,int x,int y)
    {
        var frame=SourceBouncePresentation002.Charge(tick);
        Assert.True(frame.BallVisible);Assert.False(frame.PokemonVisible);
        Assert.Equal(x,frame.MatrixX);Assert.Equal(y,frame.MatrixY);
        Assert.Equal(0,frame.Y);Assert.Equal(25,SourceBouncePresentation002.ChargeTicks);
    }

    [Theory]
    [InlineData(0,-32,true)]
    [InlineData(8,48,true)]
    [InlineData(16,-32,true)]
    [InlineData(17,-42,false)]
    public void LandingReturnsOnlyAfterCrossingTheOriginalStrictUpperBoundary(int tick,int y,bool ball)
    {
        var frame=SourceBouncePresentation002.Strike(tick,48);
        Assert.Equal(y,frame.Y);Assert.Equal(ball,frame.BallVisible);
        Assert.Equal(!ball,frame.PokemonVisible);
        Assert.Equal(409,frame.MatrixX);Assert.Equal(256,frame.MatrixY);
    }

    [Fact]
    public void LowerTargetPreservesNativeTenPixelOvershootAndShakeTiming()
    {
        Assert.Equal(88,SourceBouncePresentation002.Strike(12,80).Y);
        Assert.True(SourceBouncePresentation002.Strike(24,80).BallVisible);
        Assert.False(SourceBouncePresentation002.Strike(25,80).BallVisible);
        Assert.Equal(new[]{5,0,0,5,5},Enumerable.Range(7,5).Select(t=>SourceBouncePresentation002.Strike(t,80).ShakeY));
        Assert.Equal(0,SourceBouncePresentation002.Strike(28,80).ShakeY);
        Assert.Equal(29,SourceBouncePresentation002.StrikeTicks);
    }

    [Fact]
    public void SourceSoundSequenceAndRenderingSamplesHaveNoBattleRngOwnership()
    {
        Assert.Equal(new[]{new BounceSoundCue002(0,"SE_M_TELEPORT")},SourceBouncePresentation002.SoundCues(true));
        Assert.Equal(new[]{new BounceSoundCue002(0,"SE_M_SWAGGER"),new BounceSoundCue002(7,"SE_M_MEGA_KICK2")},SourceBouncePresentation002.SoundCues(false));
        var random=new Sfc32Random(2);var before=random.Capture();
        for(int t=0;t<60;t++){_=SourceBouncePresentation002.Charge(t);_=SourceBouncePresentation002.Strike(t,80);}
        Assert.Equal(before,random.Capture());
    }

    [Fact]
    public void PowerHerbPresentsChargeItemAndStrikeThroughTheExistingQueue()
    {
        var state=new Sfc32Random(2).Capture();
        var before=new CampaignBattleSnapshot("herb",1,"Actions",0,true,0,0,"",
            SpeciesId.Mudkip,SpeciesId.Treecko,30,30,79,79,79,79,
            [new(MoveId.Bounce,"Bounce",5,5)],null,state)
            {PlayerIdentity003=1,OpponentIdentity003=2,PlayerName="Mudkip",OpponentName="Treecko"};
        var after=before with{OpponentHp=69};
        var turn=new TurnResult(new(true,true,MoveId.Bounce,new(10,100,false,1,(1,2,3,4)),null,
            TwoTurn002:new(false,true)),new(false,false,null,null,null),BattleStatus.AwaitingAction,79,69,(1,2,3,4));
        var visual=new BattleVisualPlayback003();visual.Observe(before,false);visual.CompleteForTest();
        visual.Commit(before,after,turn);
        var kinds=visual.Pending.Select(c=>c.Kind).ToArray();
        var charge=Assert.Single(visual.Pending,c=>c.Kind==BattleVisualKind003.BounceCharge002);
        var item=Assert.Single(visual.Pending,c=>c.MessageTag008=="PowerHerb");
        var strike=Assert.Single(visual.Pending,c=>c.Kind==BattleVisualKind003.BounceStrike002);
        var hp=Assert.Single(visual.Pending,c=>c.Kind==BattleVisualKind003.Hp);
        Assert.Equal(25,charge.Duration);Assert.Equal(29,strike.Duration);
        Assert.Equal("Mudkip used Bounce!",charge.After.Message);
        Assert.Equal(BattleSoundAvailability003.SourceMidiRendered,charge.Sound.Availability);
        Assert.True(charge.Id<item.Id&&item.Id<strike.Id&&strike.Id<hp.Id);
        Assert.DoesNotContain(BattleVisualKind003.Impact,kinds); // native move owns the one impact
        visual.CompleteForTest();Assert.True(visual.Sample.PlayerVisible);
        Assert.Equal(after,visual.Sample.Snapshot);
    }
}
