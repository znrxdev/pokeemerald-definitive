using Emerald.Battle;
using Emerald.Core;
using System.Text.Json;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class SourceTackle104Tests
{
    private static readonly Sfc32State Random=new(11,22,33,44,1);
    private static readonly ActionResult None=new(false,false,null,null,null);
    private static CampaignBattleSnapshot Snapshot()=>new("native-tackle104",1,"Actions",0,true,0,0,"Choose an action.",
        SpeciesId.Mudkip,SpeciesId.Treecko,20,20,60,60,60,60,[new(MoveId.Tackle,"Tackle",35,35)],null,Random)
        {PlayerIdentity003=100,OpponentIdentity003=200,PlayerName="MUDKIP",OpponentName="TREECKO"};
    private static (BattleVisualPlayback003 Visual,CampaignBattleSnapshot Before,CampaignBattleSnapshot After) Commit(
        int actor,bool hit,double effectiveness,bool scenes)
    {
        var before=Snapshot();var after=before with{Revision=2,PlayerHp=(ushort)(actor==1&&hit&&effectiveness>0?50:60),
            OpponentHp=(ushort)(actor==0&&hit&&effectiveness>0?50:60)};
        var action=new ActionResult(true,hit,MoveId.Tackle,hit?new DamageResult(
            (uint)(effectiveness>0?10:0),100,false,effectiveness,(11,22,33,44)):null,null);
        var turn=new TurnResult(actor==0?action:None,actor==1?action:None,BattleStatus.AwaitingAction,
            after.PlayerHp,after.OpponentHp,(11,22,33,44)){PlayerActionOrder003=[actor==0]};
        var visual=new BattleVisualPlayback003();
        visual.Observe(before,false,battleScenes:scenes);visual.CompleteForTest();
        visual.Commit(before,after,turn);
        return(visual,before,after);
    }

    [Theory]
    [InlineData(0)][InlineData(1)]
    public void EveryFrameMatchesIndependentStaticCallbackOracle(int actor)
    {
        using var oracle=JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Corpus","tackle-timeline104.json")));
        var rows=oracle.RootElement.GetProperty("Side"+actor);
        Assert.Equal(SourceTacklePresentation104.Duration,rows.GetArrayLength());
        foreach(var row in rows.EnumerateArray())
        {
            int tick=row.GetProperty("Frame").GetInt32();var frame=SourceTacklePresentation104.At(tick,actor);
            Assert.Equal(row.GetProperty("AttackerX").GetInt32(),frame.AttackerX);
            Assert.Equal(row.GetProperty("TargetBackgroundX").GetInt32(),frame.TargetX);
            Assert.Equal(row.GetProperty("HitSplatVisible").GetBoolean(),frame.SplatVisible);
            Assert.Equal(row.GetProperty("TargetBackgroundActive").GetBoolean(),frame.MonBackground);
            Assert.Equal(row.GetProperty("BlendEva").GetInt32()!=0,frame.BlendEnabled);
        }
        Assert.Equal(11,SourceTacklePresentation104.SoundTick);
        Assert.Equal(372,SourceTacklePresentation104.Matrix);
    }

    [Theory]
    [InlineData(0,1,"SE_EFFECTIVE")][InlineData(1,1,"SE_EFFECTIVE")]
    [InlineData(0,.5,"SE_NOT_EFFECTIVE")][InlineData(1,2,"SE_SUPER_EFFECTIVE")]
    public void OneNativeClipAndSeparateEffectiveHitFeedbackBeforeHp(int actor,double multiplier,string cue)
    {
        var (visual,before,after)=Commit(actor,true,multiplier,true);
        var clips=visual.Pending.ToArray();
        var move=Assert.Single(clips,c=>c.NativeTackle104);
        Assert.Equal(38,move.Duration);Assert.Equal(SourceTacklePresentation104.Sound,move.Sound.Cue);
        Assert.Equal(BattleSoundAvailability003.SourceMidiRendered,move.Sound.Availability);
        Assert.DoesNotContain(clips,c=>c.Kind==BattleVisualKind003.Impact);
        var feedback=Assert.Single(clips,c=>c.Kind==BattleVisualKind003.HitFeedback104);
        Assert.Equal(cue,feedback.Sound.Cue);Assert.True(move.Id<feedback.Id);
        Assert.True(feedback.Id<Assert.Single(clips,c=>c.Kind==BattleVisualKind003.Hp).Id);
        Assert.Equal(before.OpponentHp,visual.Sample.Snapshot!.OpponentHp);
        visual.CompleteForTest();Assert.Equal(after,visual.Sample.Snapshot);
        Assert.Equal(Random,after.RandomState);Assert.Equal(35,Assert.Single(after.Moves).Pp);
    }

    [Theory]
    [InlineData(false,1)][InlineData(true,0)]
    public void MissAndImmunityHaveNoSplatOrMoveSound(bool hit,double multiplier)
    {
        var (visual,_,after)=Commit(0,hit,multiplier,true);
        Assert.DoesNotContain(visual.Pending,c=>c.NativeTackle104||c.Kind is BattleVisualKind003.Impact or BattleVisualKind003.HitFeedback104 or BattleVisualKind003.Hp);
        Assert.Equal(32,visual.Pending[0].Duration);
        visual.CompleteForTest();Assert.Equal(after,visual.Sample.Snapshot);
    }

    [Fact]
    public void DisabledScenesUseTheSourceShortWaitAndKeepDamageFeedback()
    {
        var (visual,_,after)=Commit(0,true,1,false);
        Assert.DoesNotContain(visual.Pending,c=>c.Kind==BattleVisualKind003.Move);
        Assert.Equal(32,visual.Pending[0].Duration);
        Assert.Single(visual.Pending,c=>c.Kind==BattleVisualKind003.HitFeedback104);
        visual.CompleteForTest();Assert.Equal(after,visual.Sample.Snapshot);
    }

    [Fact]
    public void HitFeedbackHasOriginalFourFrameBlinkAndTwentyOneCallbacksForHealthbox()
    {
        int[] visible=[0,5,6,7,8,13,14,15,16,21,22,23,24,29,30,31,32,33];
        Assert.Equal(visible,Enumerable.Range(0,34).Where(SourceTacklePresentation104.TargetVisibleDuringHitFeedback));
        Assert.Equal(new[]{1,-1,1,-1,1,-1,1,-1,1,-1,1,-1,1,-1,1,-1,1,-1,1,-1,0,0},
            Enumerable.Range(0,22).Select(SourceTacklePresentation104.HealthboxYDuringHitFeedback));
    }

    [Theory]
    [InlineData(255,255,12,8,255)]
    [InlineData(128,64,12,8,132)]
    [InlineData(0,255,12,8,123)]
    [InlineData(255,0,12,8,189)]
    public void Rgb5BlendSaturatesIndependentCoefficients(byte first,byte second,int a,int b,byte expected)
        =>Assert.Equal(expected,SourceRgb5Blend104.Channel(first,second,a,b));
}

