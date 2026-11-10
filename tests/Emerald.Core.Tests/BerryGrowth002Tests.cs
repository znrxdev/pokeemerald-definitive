using System.Text.Json;
using Emerald.Core;
using Xunit;

namespace Emerald.Core.Tests;

public sealed class BerryGrowth002Tests
{
    private static byte Berry(string name)=>SourceBerryCatalog002.Berries.Single(b=>b.Symbol=="BERRY_ID_"+name).Id;
    private static JsonDocument Oracle()=>JsonDocument.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"Corpus/berry-independent-002.json")));
    [Fact]
    public void AllOrdinaryBerriesAndNamedHoennPlotsKeepSourceIdentitiesAndConfiguredGrowth()
    {
        var data=SourceBerryCatalog002.Berries;
        Assert.Equal(67,data.Count);Assert.Equal(128,SourceBerryCatalog002.PlotCount);
        Assert.Equal(89,SourceBerryCatalog002.Plots.Count);
        Assert.Equal(1,SourceBerryCatalog002.Plots["BERRY_TREE_ROUTE_102_PECHA"]);
        Assert.Equal(2,SourceBerryCatalog002.Plots["BERRY_TREE_ROUTE_102_ORAN"]);
        Assert.Equal((byte)3,Berry("PECHA"));Assert.Equal((byte)7,Berry("ORAN"));
        Assert.Equal((ushort)514,SourceBerryCatalog002.Get(1).ItemId);
        Assert.Equal("BERRY_ID_ROSELI",SourceBerryCatalog002.ForItem((ItemId)566)!.Symbol);
        // Source FOREACH order differs from the item enum's Roseli insertion.
        Assert.Equal((ushort)566,SourceBerryCatalog002.Get(Berry("ROSELI")).ItemId);
        using var independent=Oracle();
        foreach(var expected in independent.RootElement.GetProperty("Berries").EnumerateArray())
        {
            var berry=SourceBerryCatalog002.Get(Berry(expected.GetProperty("Berry").GetString()!));
            Assert.Equal(expected.GetProperty("minYield").GetInt32(),berry.MinimumYield);
            Assert.Equal(expected.GetProperty("maxYield").GetInt32(),berry.MaximumYield);
            Assert.Equal(expected.GetProperty("StageMinutes").GetInt32(),berry.StageMinutes);
        }
        Assert.Equal(67,data.Select(b=>b.ItemId).Distinct().Count());
        Assert.Throws<NotSupportedException>(()=>SourceBerryCatalog002.Get(0));
        Assert.Throws<NotSupportedException>(()=>SourceBerryCatalog002.Get(68));
        Assert.Throws<NotSupportedException>(()=>SourceBerryCatalog002.Get(255));
    }
    [Fact]
    public void YieldMatchesTheExistingIndependentSourceCorpusWithoutTheProductionGeneratorAsOracle()
    {
        using var independent=Oracle();
        int compared=0;
        foreach(var row in independent.RootElement.GetProperty("YieldVectors").EnumerateArray())
        {
            int count=row.GetProperty("WateredStages").GetInt32();
            ushort? roll=row.GetProperty("Random16").ValueKind==JsonValueKind.Null?null:row.GetProperty("Random16").GetUInt16();
            byte actual=BerryGrowthRules002.YieldFromSourceRoll(Berry(row.GetProperty("Berry").GetString()!),0,(byte)((1<<count)-1),roll);
            Assert.Equal(row.GetProperty("ExpectedYield").GetInt32(),actual);
            Assert.Equal(row.GetProperty("ExpectedRngDraws").GetInt32(),roll is null?0:1);
            compared++;
        }
        Assert.True(compared>=100);
    }
    [Theory]
    [InlineData("PECHA",180,2)][InlineData("ORAN",180,2)][InlineData("LEPPA",240,2)]
    [InlineData("SITRUS",360,2)][InlineData("POMEG",180,2)][InlineData("NANAB",60,3)][InlineData("LIECHI",1440,1)]
    public void FourExactStageBoundariesAndRipeDurationUseTheirOwnBerryData(string name,int stage,int minimum)
    {
        var random=new Sfc32Random(1);var initialRandom=random.Capture();
        var tree=BerryGrowthRules002.Plant(Berry(name));
        tree=BerryGrowthRules002.Advance(tree,stage-1,ref random);
        Assert.Equal(BerryStage002.Planted,tree.Stage);Assert.Equal((ushort)1,tree.MinutesUntilNextStage);
        for(int next=2;next<=5;next++)
        {
            tree=BerryGrowthRules002.Advance(tree,next==2?1:stage,ref random);
            Assert.Equal((BerryStage002)next,tree.Stage);
            Assert.Equal(stage*(next==5?4:1),tree.MinutesUntilNextStage);
        }
        Assert.Equal(minimum,tree.Yield);
        tree=BerryGrowthRules002.Advance(tree,stage*4-1,ref random);
        Assert.Equal(BerryStage002.Ripe,tree.Stage);Assert.Equal((ushort)1,tree.MinutesUntilNextStage);
        tree=BerryGrowthRules002.Advance(tree,1,ref random);
        Assert.Equal(BerryStage002.Sprouted,tree.Stage);Assert.Equal((byte)1,tree.RegrowthCount);
        Assert.Equal(stage,tree.MinutesUntilNextStage);Assert.Equal((byte)0,tree.Yield);
        Assert.Equal(initialRandom,random.Capture());
    }
    [Fact]
    public void StopGrowthProtectsTheSourceInitialTreeEvenBeyondTheExpiryShortcutUntilSeen()
    {
        var random=new Sfc32Random(17);var before=random.Capture();
        var tree=BerryGrowthRules002.Plant(Berry("PECHA"),allowGrowth:false,ripe:true);
        Assert.Equal((ushort)720,tree.MinutesUntilNextStage);Assert.Equal((byte)2,tree.Yield);
        Assert.Equal(tree,BerryGrowthRules002.Advance(tree,long.MaxValue,ref random));
        var seen=BerryGrowthRules002.Seen(tree);Assert.False(seen.StopGrowth);
        Assert.Equal(BerryTreeState002.Empty,BerryGrowthRules002.Advance(seen,12780,ref random));
        Assert.Equal(before,random.Capture());
    }
    [Fact]
    public void WateringBitsAreStageSpecificRepeatableAndDoNotInventAnExtraMoistureModel()
    {
        var random=new Sfc32Random(11);var tree=BerryGrowthRules002.Plant(Berry("ORAN"));
        for(int stage=1;stage<=4;stage++)
        {
            var first=BerryGrowthRules002.Water(tree);Assert.True(first.Applied);tree=first.Tree;
            Assert.Equal((byte)((1<<stage)-1),tree.Watered);
            var second=BerryGrowthRules002.Water(tree);Assert.True(second.Applied);Assert.Equal(tree,second.Tree);
            Assert.Equal((byte)100,tree.Moisture);
            tree=BerryGrowthRules002.Advance(tree,180,ref random);
        }
        Assert.Equal(BerryStage002.Ripe,tree.Stage);Assert.False(BerryGrowthRules002.Water(tree).Applied);
        Assert.False(BerryGrowthRules002.Water(BerryTreeState002.Empty).Applied);
    }
    [Fact]
    public void OneExistingStreamDrawOccursAtFlowerToRipeAndNoDrawOccursAtOtherBoundaries()
    {
        var random=new Sfc32Random(1);var expected=random;ushort roll=expected.Next16();
        // Independent SFC32 seed1 first result is checked by Sfc32RandomTests;
        // yield arithmetic here uses the direct source expression, no rule call.
        int value=4*3+roll%5;byte yield=(byte)(2+value/4+(value%4>=2?1:0));
        var tree=BerryGrowthRules002.Plant(Berry("POMEG")) with{Stage=BerryStage002.Flowering,MinutesUntilNextStage=1,Watered=15};
        var next=BerryGrowthRules002.Advance(tree,1,ref random);
        Assert.Equal(yield,next.Yield);Assert.Equal(expected.Capture(),random.Capture());
        var after=random.Capture();next=BerryGrowthRules002.Advance(next,720,ref random);
        Assert.Equal((byte)0,next.Watered);Assert.Equal(after,random.Capture());
        Assert.Equal((byte)6,BerryGrowthRules002.YieldFromSourceRoll(Berry("POMEG"),31,15,null));
        Assert.Throws<ArgumentException>(()=>BerryGrowthRules002.YieldFromSourceRoll(Berry("POMEG"),31,15,1));
        Assert.Throws<ArgumentException>(()=>BerryGrowthRules002.YieldFromSourceRoll(Berry("POMEG"),0,15,null));
    }
    [Theory][InlineData(720,0)][InlineData(721,180)]
    public void TenthRegrowthPreservesTheNativeBlankTimerEdgeRatherThanNormalizingIt(int elapsed,int timer)
    {
        var random=new Sfc32Random(5);var before=random.Capture();
        var tree=BerryGrowthRules002.Plant(Berry("PECHA"),ripe:true) with{RegrowthCount=9};
        var next=BerryGrowthRules002.Advance(tree,elapsed,ref random);
        Assert.Equal(BerryTreeState002.Empty with{MinutesUntilNextStage=(ushort)timer},next);
        Assert.Equal(next,BerryGrowthRules002.Advance(next,5000,ref random));
        Assert.Equal(before,random.Capture());
    }
    [Fact]
    public void ClearedLiechiUsesTheSourceCheriFallbackTimerAndRawNonreachableClocksAreExplicitlyRejected()
    {
        var random=new Sfc32Random(7);var before=random.Capture();
        var ripe=BerryGrowthRules002.Plant(Berry("LIECHI"),ripe:true) with{RegrowthCount=9,MinutesUntilNextStage=1,MoistureClock=119};
        Assert.Equal(BerryTreeState002.Empty,BerryGrowthRules002.Advance(ripe,1,ref random));
        Assert.Equal(BerryTreeState002.Empty with{MinutesUntilNextStage=180},BerryGrowthRules002.Advance(ripe,2,ref random));
        Assert.Equal(before,random.Capture());
        foreach(byte raw in new byte[]{120,127,128,255})
            Assert.Throws<InvalidDataException>(()=>BerryGrowthRules002.Advance(ripe with{MoistureClock=raw},1,ref random));
        Assert.Equal(before,random.Capture());
    }
    [Fact]
    public void EntryStageMoistureClockMakesBatchedAndSplitUpdatesIntentionallyDifferent()
    {
        var a=new Sfc32Random(0);var b=a;
        var flower=BerryGrowthRules002.Plant(Berry("PECHA")) with{Stage=BerryStage002.Flowering,MinutesUntilNextStage=1,MoistureClock=119};
        var combined=BerryGrowthRules002.Advance(flower,2,ref a);
        var split=BerryGrowthRules002.Advance(BerryGrowthRules002.Advance(flower,1,ref b),1,ref b);
        Assert.Equal((BerryStage002.Ripe,(ushort)719,(byte)1),(combined.Stage,combined.MinutesUntilNextStage,combined.MoistureClock));
        Assert.Equal((BerryStage002.Ripe,(ushort)719,(byte)0),(split.Stage,split.MinutesUntilNextStage,split.MoistureClock));
        Assert.Equal(a.Capture(),b.Capture());
        var ripe=combined with{MinutesUntilNextStage=1,MoistureClock=119};
        var sprout=BerryGrowthRules002.Advance(ripe,2,ref a);
        Assert.Equal(BerryStage002.Sprouted,sprout.Stage);Assert.Equal((byte)119,sprout.MoistureClock);
        Assert.Equal((ushort)179,sprout.MinutesUntilNextStage);
    }
    [Fact]
    public void SourceCutoffOccursAtSeventyOneStagesBeforeAnyGrowthOrRng()
    {
        var random=new Sfc32Random(0);var before=random.Capture();
        var tree=BerryGrowthRules002.Plant(Berry("NANAB")) with{Watered=15};
        Assert.NotEqual(BerryStage002.Empty,BerryGrowthRules002.Advance(tree,4259,ref random).Stage);
        random.Restore(before);
        Assert.Equal(BerryTreeState002.Empty,BerryGrowthRules002.Advance(tree,4260,ref random));
        Assert.Equal(before,random.Capture());
    }
    [Fact]
    public void PlotBatchCommitsInAscendingSourceOrderAndRejectsMalformedDataAtomically()
    {
        var random=new Sfc32Random(3);var expected=random;
        ushort first=expected.Next16(),second=expected.Next16();
        var trees=Enumerable.Repeat(BerryTreeState002.Empty,128).ToArray();
        trees[2]=BerryGrowthRules002.Plant(Berry("POMEG")) with{Stage=BerryStage002.Flowering,MinutesUntilNextStage=1,Watered=15};
        trees[1]=BerryGrowthRules002.Plant(Berry("NANAB")) with{Stage=BerryStage002.Flowering,MinutesUntilNextStage=1,Watered=3};
        var next=BerryGrowthRules002.AdvanceAll(trees,1,ref random);
        int r1=3+first%4,r2=12+second%5;
        Assert.Equal(3+r1/4+(r1%4>=2?1:0),next[1].Yield);
        Assert.Equal(2+r2/4+(r2%4>=2?1:0),next[2].Yield);
        Assert.Equal(expected.Capture(),random.Capture());
        Assert.Equal(BerryStage002.Flowering,trees[1].Stage);
        var before=random.Capture();trees[127]=trees[2] with{Watered=16};
        Assert.Throws<InvalidDataException>(()=>BerryGrowthRules002.AdvanceAll(trees,1,ref random));
        Assert.Equal(before,random.Capture());Assert.Equal(BerryStage002.Flowering,trees[2].Stage);
        Assert.Throws<ArgumentException>(()=>BerryGrowthRules002.AdvanceAll(trees[..127],1,ref random));
        Assert.Throws<ArgumentOutOfRangeException>(()=>BerryGrowthRules002.Advance(trees[2],-1,ref random));
        Assert.Equal(before,random.Capture());
    }
}
