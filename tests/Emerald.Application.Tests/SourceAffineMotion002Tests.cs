using System.Text.Json;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class SourceAffineMotion002Tests
{
    private sealed record Sample(int Tick,int X,int Y,int PA,int PD,bool DoubleSize,int Counter,bool Ended,int Frame,bool GraphicEnded);
    private sealed record Case(string Family,ushort Species,bool Player,uint Personality,int Duration,int Complete,Sample[] Samples);
    private sealed record Corpus(int Schema,string SourceSHA256,Case[] Cases);

    private static BattleVisualEvent003 Clip(ushort species,bool player,uint pid)
    {
        var view=new CampaignBattleSnapshot("affine-contract",1,"Message",0,true,0,0,"Tackle!",
            player?(SpeciesId)species:SpeciesId.Ralts,player?SpeciesId.Ralts:(SpeciesId)species,
            5,5,(ushort)(player?1:0),20,(ushort)(player?0:1),20,[],null,new(11,22,33,44,1))
            {PlayerIdentity003=pid,OpponentIdentity003=pid};
        return new(23,BattleVisualKind003.Faint,player?1:0,84,view,view);
    }

    [Fact]
    public void SourceWavesAndJoltMatchEveryIndependentMatrixAndLifecycleBoundary()
    {
        var corpus=JsonSerializer.Deserialize<Corpus>(File.ReadAllText(Path.Combine(
            AppContext.BaseDirectory,"Corpus","affine-source-vectors002.json")))!;
        Assert.Equal(1,corpus.Schema);
        Assert.Equal("ec9853a811004d088cba75b537fc8c3e09f2873bbe635dab8b2e9efce4cffda2",corpus.SourceSHA256);
        Assert.Equal(9,corpus.Cases.Length);
        foreach(var row in corpus.Cases)
        {
            var clip=Clip(row.Species,row.Player,row.Personality);
            var reaction=SourceKnockoutReaction002.For(clip)!;
            Assert.Equal("SOURCE_CALLBACK_AVAILABLE",reaction.AnimationStatus);
            Assert.Equal(row.Duration,new SourceAffineMotion002(row.Family,row.Personality).Duration);
            Assert.Equal(row.Complete,reaction.CallbackCompleteTick);
            Assert.Equal(row.Complete+1,reaction.WaitCompleteTick);
            foreach(var sample in row.Samples)
            {
                Assert.True(reaction.At(sample.Tick)==new SourceKnockoutReaction002.Pose(
                    sample.X,sample.Y,sample.Counter,sample.Ended),$"Pose {row.Family},PID{row.Personality},F{sample.Tick}");
                Assert.True(reaction.AffineAt(sample.Tick)==new SourceAffinePose002(
                    sample.X,sample.Y,sample.PA,sample.PD,sample.DoubleSize),$"Matrix {row.Family},PID{row.Personality},F{sample.Tick}");
                Assert.Equal(sample.Frame,reaction.GraphicFrameAt(sample.Tick));
                // The R88 corpus predates the explicit stable pre-launch state.
                Assert.Equal(sample.Tick < 65 || sample.GraphicEnded,reaction.GraphicEndedAt(sample.Tick));
            }
            Assert.Equal(SourceAffinePose002.Identity,reaction.AffineAt(row.Complete+50));
            Assert.Equal(new Sfc32State(11,22,33,44,1),clip.Before.RandomState);
        }
    }

    [Theory]
    [InlineData(265,"BACK_ANIM_V_STRETCH",99)]
    [InlineData(316,"BACK_ANIM_V_STRETCH",99)]
    [InlineData(100,"BACK_ANIM_JOLT_RIGHT",98)]
    public void SourceFamilyIsSharedAcrossSpeciesAndRetainsItsReset(ushort species,string family,int complete)
    {
        var reaction=SourceKnockoutReaction002.For(Clip(species,true,5))!;
        Assert.Equal(family,reaction.Family);
        Assert.Equal(complete,reaction.CallbackCompleteTick);
        Assert.True(reaction.AffineAt(66)!.Value.DoubleSize);
        Assert.Equal(SourceAffinePose002.Identity,reaction.AffineAt(complete-1));
        Assert.Equal(SourceAffinePose002.Identity,reaction.AffineAt(complete));
    }
}
