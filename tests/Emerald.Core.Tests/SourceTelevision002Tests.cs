using Xunit;

namespace Emerald.Core.Tests;

public sealed class SourceTelevision002Tests
{
    private const uint Otid=0xAABB1234;
    private static TvShow002 Number(byte action,ushort count,ushort tid=0x1234)=>new(37,tid,"HOENN",2,NumberOne:new(action,count));
    private static TvShow002 Master(ushort count,ushort steps=65530)=>new(25,0,"",0,Masters:new(count,261,steps,252,17));
    private static TelevisionState002 State(params (int Slot,TvShow002 Show)[] pairs)
    {
        var slots=new TvShow002?[25];foreach(var pair in pairs)slots[pair.Slot]=pair.Show;
        return TelevisionState002.Restore(slots);
    }
    [Fact]
    public void DailyResolvesMastersBeforeNumberOneAndUsesFirstThresholdWithoutRng()
    {
        var before=State((24,Master(20)));
        var after=SourceTelevisionRules002.Daily(before,[100,50,100,20,20,133,30],7,Otid,"HOENN");
        Assert.Equal(new TvShow002(25,0x1234,"HOENN",2,Masters:new(20,261,13,252,17)),after.Shows[5]);
        Assert.Equal(Number(0,100),after.Shows[6]);Assert.Null(after.Shows[24]);
        Assert.NotNull(before.Shows[24]);Assert.Null(before.Shows[5]);
    }
    [Fact]
    public void NumberOneReplacesOnlyFirstOwnLow16IdRecordAndCompactsBeforeFindingSlot()
    {
        var before=State((5,Number(1,50)),(6,Number(2,100,0x7777)),(8,Number(0,100)));
        var after=SourceTelevisionRules002.Daily(before,[0,0,0,0,0,133,0],0,Otid,"HOENN");
        Assert.Equal(Number(2,100,0x7777),after.Shows[5]);
        Assert.Equal(Number(0,100),after.Shows[6]);Assert.Equal(Number(5,133),after.Shows[7]);
        Assert.Equal(3,after.Shows.Count(p=>p is not null));
    }
    [Theory]
    [InlineData(0)] [InlineData(19)] [InlineData(20)]
    public void TemporaryMastersIsAlwaysRetiredAndDuplicateDoesNotReplaceExisting(int count)
    {
        var old=new TvShow002(25,0x1234,"HOENN",2,Masters:new(25,265,100,255,17));
        var after=SourceTelevisionRules002.Daily(State((5,old),(24,Master((ushort)count))),new ushort[7],0,Otid,"HOENN");
        Assert.Equal(old,after.Shows[5]);Assert.Null(after.Shows[24]);Assert.Single(after.Shows,p=>p is not null);
    }
    [Fact]
    public void FullQueueDropsMastersButReplacingNumberOneCreatesRoom()
    {
        var pairs=Enumerable.Range(5,19).Select(i=>(i,Number(0,100,(ushort)(i+100)))).Append((24,Master(20))).ToArray();
        var before=State(pairs);
        var full=SourceTelevisionRules002.Daily(before,[0,0,0,0,0,20,0],100,Otid,"HOENN");
        Assert.Null(full.Shows[24]);Assert.Equal(19,full.Shows.Count(p=>p is not null));
        Assert.DoesNotContain(full.Shows,p=>p?.Kind==25);
        pairs[0]=(5,Number(0,100));
        var replaced=SourceTelevisionRules002.Daily(State(pairs),[0,0,0,0,0,20,0],100,Otid,"HOENN");
        Assert.Equal(Number(5,20),replaced.Shows[23]);
    }
    [Fact]
    public void CaptureUsesNativeTemporaryCountAndDoesNotInventNicknamedShow()
    {
        var after=SourceTelevisionRules002.EndBattle(TelevisionState002.NewGame(),252,261,261,null,"Poochyena",4,1,7,17,100,Otid,"HOENN");
        Assert.Equal(Master(1,100),after.Shows[24]);Assert.Single(after.Shows,p=>p is not null);
        var named=SourceTelevisionRules002.EndBattle(after,252,265,265,"WORM","Wurmple",4,2,7,16,200,Otid,"HOENN");
        Assert.Equal(new TvShow002(21,0x1234,"HOENN",2,Caught:new(265,"WORM",4,2,2)),named.Shows[5]);
        Assert.Equal(new TvShow002(25,0,"",0,Masters:new(2,265,100,252,16)),named.Shows[24]);
        var overflow=SourceTelevisionRules002.EndBattle(State((24,Master(65535))),252,261,261,null,"Poochyena",4,1,7,17,100,Otid,"HOENN");
        Assert.Equal(0,overflow.Shows[24]!.Masters!.Caught);
    }
    [Theory]
    [InlineData(1,false)] [InlineData(2,false)] [InlineData(3,true)] [InlineData(6,true)] [InlineData(4,false)]
    public void FailedCaptureRequiresThreeBallsAndSourceOutcome(int outcome,bool expected)
    {
        int balls=outcome<=2?outcome:3;byte result=(byte)(outcome<=3?1:outcome);
        var after=SourceTelevisionRules002.EndBattle(TelevisionState002.NewGame(),252,261,null,null,"Poochyena",4,(ushort)balls,result,17,0,Otid,"HOENN");
        Assert.Equal(expected,after.Shows[5] is not null);Assert.Null(after.Shows[24]);
    }
    [Fact]
    public void PurchaseHistoryKeepsFirstThreeKindsAndUsesNativeRepeatClamp()
    {
        TvPurchase002[] history=[new(0,0),new(0,0),new(0,0)];
        history=SourceTelevisionRules002.RecordPurchase(history,4,999);
        history=SourceTelevisionRules002.RecordPurchase(history,4,1);
        history=SourceTelevisionRules002.RecordPurchase(history,13,20);
        history=SourceTelevisionRules002.RecordPurchase(history,18,20);
        var last=SourceTelevisionRules002.RecordPurchase(history,19,999);
        Assert.Equal(new TvPurchase002[]{new(4,255),new(13,20),new(18,20)},last);
    }
    [Fact]
    public void ShopChanceUsesLastBucketConsumesEvenEmptyAndSkipsOnlySourceExcludedMaps()
    {
        var r=new Sfc32Random();r.Restore(new Sfc32State(0xffff0000,0,0,0,1));
        var after=SourceTelevisionRules002.QuitShop(TelevisionState002.NewGame(),[new(4,20),new(13,20),new(18,30)],
            "MAP_OLDALE_TOWN_MART",10,Otid,"HOENN",ref r);
        Assert.Equal(new Sfc32State(0,0,0xffff0000,1,1),r.Capture());
        Assert.Equal(new TvPurchase002[]{new(18,30),new(13,20),new(4,20)},after.Shows[5]!.Shopping!.Purchases);
        var same=SourceTelevisionRules002.QuitShop(after,[new(0,0),new(0,0),new(0,0)],
            "MAP_PETALBURG_CITY_MART",1,Otid,"HOENN",ref r);
        Assert.Equal(2u,r.Capture().Counter);
        Assert.Equal(after.Shows[5]!.Shopping!.Purchases,same.Shows[5]!.Shopping!.Purchases);
        var before=r.Capture();SourceTelevisionRules002.QuitShop(same,[new(0,0),new(0,0),new(0,0)],
            "MAP_BATTLE_FRONTIER_MART",1,Otid,"HOENN",ref r);Assert.Equal(before,r.Capture());
    }
    [Fact]
    public void InvalidStateOrIdentityRejectsBeforeCommittingRandom()
    {
        Assert.Throws<InvalidDataException>(()=>State((0,Number(0,100))));
        Assert.Throws<InvalidDataException>(()=>State((24,Number(0,100))));
        var r=new Sfc32Random();r.Restore(new Sfc32State(0xffff0000,0,0,0,1));var before=r.Capture();
        Assert.Throws<InvalidDataException>(()=>SourceTelevisionRules002.QuitShop(TelevisionState002.NewGame(),
            [new(4,20),new(0,0),new(0,0)],"MAP_OLDALE_TOWN_MART",10,Otid,"",ref r));
        Assert.Equal(before,r.Capture());
    }
}
