using System.Text.Json;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class SourceRemainingBackMotion002Tests
{
    private sealed record Sample(int Tick,int X,int Y,int PA,int PB,int PC,int PD,bool DoubleSize,int Counter,bool Ended);
    private sealed record Case(string Family,ushort Species,uint Personality,int Complete,int Duration,bool HasAffine,Sample[] Samples);
    private sealed record Corpus(int Schema,string SourceSHA256,Case[] Cases);
    private static SourceKnockoutReaction002 Reaction(ushort species,uint pid)
    {
        var view=new CampaignBattleSnapshot("remaining-back",1,"Message",0,true,0,0,"Tackle!",(SpeciesId)species,
            SpeciesId.Ralts,5,5,1,20,0,20,[],null,new(11,22,33,44,1)){PlayerIdentity003=pid};
        return SourceKnockoutReaction002.For(new(29,BattleVisualKind003.Faint,1,84,view,view))!;
    }

    [Fact]
    public void AllFourCallbacksMatchTheIndependentPublishedSourceVectorsAndTasks()
    {
        var corpus=JsonSerializer.Deserialize<Corpus>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,
            "Corpus","remaining-back-source-vectors002.json")))!;
        Assert.Equal(1,corpus.Schema);
        Assert.Equal("eb449c650fd098bde6ebd32a8f400c5c12d0fb7e7c8d0d87dda5434f14a2d39f",corpus.SourceSHA256);
        Assert.Equal(12,corpus.Cases.Length);
        foreach(var row in corpus.Cases)
        {
            var reaction=Reaction(row.Species,row.Personality);
            Assert.Equal("SOURCE_CALLBACK_AVAILABLE",reaction.AnimationStatus);
            Assert.Equal(row.Family,reaction.Family);
            Assert.Equal(row.Complete,reaction.CallbackCompleteTick);
            Assert.Equal(row.Complete+1,reaction.WaitCompleteTick);
            foreach(var sample in row.Samples)
            {
                Assert.True(reaction.At(sample.Tick)==new SourceKnockoutReaction002.Pose(sample.X,sample.Y,sample.Counter,sample.Ended),
                    $"{row.Family},PID{row.Personality},F{sample.Tick} pose");
                if(row.HasAffine)
                    Assert.True(reaction.AffineAt(sample.Tick)==new SourceAffinePose002(sample.X,sample.Y,sample.PA,sample.PD,sample.DoubleSize)
                        {PB=sample.PB,PC=sample.PC},$"{row.Family},PID{row.Personality},F{sample.Tick} matrix");
                else Assert.Null(reaction.AffineAt(sample.Tick));
            }
            Assert.Equal(new(0,0,0,true),reaction.At(row.Complete+50));
        }
    }

    [Fact]
    public void PublicationOrderSignedDivisionAndTheDipSecondCycleKeepTheirDistinctBoundaries()
    {
        var spring=Reaction(318,2);
        Assert.Equal(256,spring.AffineAt(66)!.Value.PA);
        Assert.Equal(256,spring.AffineAt(67)!.Value.PA);
        Assert.Equal(346,spring.AffineAt(68)!.Value.PA);
        Assert.Equal(304,spring.AffineAt(131)!.Value.PA);
        Assert.Equal(SourceAffinePose002.Identity,spring.AffineAt(132));
        var shrink=Reaction(280,5);
        Assert.Equal((254,0),(shrink.AffineAt(88)!.Value.PA,shrink.At(88).Y));
        var dip=Reaction(273,2);
        Assert.True(dip.AffineAt(98)!.Value.DoubleSize);
        Assert.Equal(130,dip.CallbackCompleteTick);
        Assert.Equal(131,dip.WaitCompleteTick);
        Assert.Equal(130,Reaction(285,2).CallbackCompleteTick);
    }
}
