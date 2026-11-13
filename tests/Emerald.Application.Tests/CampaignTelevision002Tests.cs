using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Emerald.Core;
using Emerald.Battle;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class CampaignTelevision002Tests
{
    private static void Tap(CampaignMenuSession001 menu,CampaignMenuCommand001 command)
    {
        for(int i=0;i<120;i++)menu.TickSourceUi005();
        Assert.True(menu.Handle(menu.Snapshot.Revision,command));
        for(int i=0;i<120;i++)menu.TickSourceUi005();
    }
    [Fact]
    public void FreshNewGameClearsTvWithoutAnotherRandomDrawAndRoundTripsExplicitV14()
    {
        var s=LegalNewGameTests.New();LegalNewGameTests.SettleTruck(s);
        Assert.NotNull(s.GameState.Television002);Assert.All(s.GameState.Television002.Shows,Assert.Null);
        Assert.Equal(0,s.WorldSnapshot.Vars[TraversalSession.TelevisionSteps002]);
        // Retained independent seed1 / R68 daily segment; TV clear uses no RNG.
        Assert.Equal(2116835178u,s.GameState.DailyState002!.DailySeed);
        var random=s.GameState.RandomState;
        var raw=GameSaveIdentityCodec001.Encode(s);var saved=GameSaveIdentityCodec001.Decode(raw);
        Assert.Equal(14,saved.SchemaVersion);Assert.NotNull(saved.Television002);
        using var document=JsonDocument.Parse(raw);
        Assert.Equal(13,document.RootElement.GetProperty("state").GetProperty("baseSave").GetProperty("schemaVersion").GetInt32());
        var clone=s.CreateGameSaveCandidate(saved,advanceBerryTime002:false);
        Assert.Equal(random,clone.GameState.RandomState);Assert.All(clone.GameState.Television002!.Shows,Assert.Null);
        Assert.Equal(s.GameState.PlayerIdentity,clone.GameState.PlayerIdentity);
    }
    [Theory]
    [InlineData("MAP_OLDALE_TOWN_MART",1)]
    [InlineData("MAP_PETALBURG_CITY_MART",7)]
    public void RealMartMenuRecordsCommittedPurchasesAndConsumesExactlyOnceOnQuit(string map,int location)
    {
        var state=new ApplicationGameState(new(),new(0xffff0000,0,0,0,1),new(20000),InventoryState.CreateSourcePockets133());
        state.RestorePlayerIdentity(new(0xaabb1234));state.Television002=TelevisionState002.NewGame();
        var menu=new CampaignMenuSession001(state,()=>true,hasFlag:_=>false,playerName:()=>"HOENN",currentMap:()=>map);
        Assert.False(menu.Execute("shop","Mart",[ItemId.Potion]));
        Tap(menu,CampaignMenuCommand001.Confirm); // BUY
        Tap(menu,CampaignMenuCommand001.Confirm); // Potion quantity
        for(int i=1;i<20;i++)Tap(menu,CampaignMenuCommand001.Up);
        Assert.Equal(20,menu.Snapshot.Quantity);
        Tap(menu,CampaignMenuCommand001.Confirm);Tap(menu,CampaignMenuCommand001.Confirm);
        Assert.Equal(20,state.Inventory.Count(ItemId.Potion));
        Assert.Equal(new Sfc32State(0xffff0000,0,0,0,1),state.RandomState);
        // Acknowledge source notices and return through BUY -> Mart -> QUIT.
        for(int i=0;i<8&&menu.Page!="Mart";i++)
            Tap(menu,menu.Page=="Buy"?CampaignMenuCommand001.Cancel:CampaignMenuCommand001.Confirm);
        Assert.Equal("Mart",menu.Page);Tap(menu,CampaignMenuCommand001.Cancel);
        Assert.False(menu.IsOpen);Assert.Equal(new Sfc32State(0,0,0xffff0000,1,1),state.RandomState);
        var show=state.Television002!.Shows[5]!;
        Assert.Equal((byte)22,show.Kind);Assert.Equal((byte)location,show.Shopping!.Location);
        Assert.Equal(new TvPurchase002[]{new((ushort)ItemId.Potion,20),new(0,0),new(0,0)},show.Shopping.Purchases);
        Assert.True(menu.Execute("shop","Mart",[ItemId.Potion]));
        Assert.False(menu.Handle(menu.Snapshot.Revision,CampaignMenuCommand001.Cancel));
        Assert.Equal(1u,state.RandomState.Counter);
    }
    [Fact]
    public void EmptyShopStillDrawsButHistoricalUnknownRecordsDoNotInventAStreamOrQueue()
    {
        var state=new ApplicationGameState(new(),new(0xffff0000,0,0,0,1));
        state.RestorePlayerIdentity(new(0xaabb1234));state.Television002=TelevisionState002.NewGame();
        var menu=new CampaignMenuSession001(state,()=>true,hasFlag:_=>false,playerName:()=>"HOENN",currentMap:()=>"MAP_OLDALE_TOWN_MART");
        menu.Execute("shop","Mart",[ItemId.Potion]);Tap(menu,CampaignMenuCommand001.Cancel);
        Assert.Equal(1u,state.RandomState.Counter);Assert.All(state.Television002.Shows,Assert.Null);
        state.Television002=null;var before=state.RandomState;
        Assert.True(menu.Execute("shop","Mart",[ItemId.Potion]));
        menu.Execute("legacy","Mart",[ItemId.Potion]);Tap(menu,CampaignMenuCommand001.Cancel);
        Assert.Equal(before,state.RandomState);Assert.NotNull(state.TelevisionRestriction002);Assert.Null(state.Television002);
    }
    [Fact]
    public void DailyKeepsTvRecordsBeforeClearingCountersAndDoesNotAddRngDraws()
    {
        long host=0;var s=DailyCalendar002Tests.AtMidnight(DailyCalendar002Tests.New(()=>host));
        var slots=new TvShow002?[25];slots[24]=new(25,0,"",0,Masters:new(20,261,0,252,17));
        s.GameState.Television002=TelevisionState002.Restore(slots);host=60;
        Assert.True(s.ProcessBerryTime002());
        var shows=s.GameState.Television002.Shows;
        Assert.Equal((byte)25,shows[5]!.Kind);Assert.Null(shows[24]);
        Assert.Equal(new TvNumberOne002(5,133),shows[6]!.NumberOne);
        Assert.Equal((ushort)s.GameState.PlayerIdentity!.OriginalTrainerId,shows[6]!.TrainerId);
        Assert.Equal(0,s.WorldSnapshot.Vars["VAR_DAILY_PICKED_BERRIES"]);
        Assert.Equal(new Sfc32State(1536843402,3954377179,2437523358,17,1),s.GameState.RandomState);
        var frozen=JsonSerializer.Serialize(shows);Assert.False(s.ProcessBerryTime002());
        Assert.Equal(frozen,JsonSerializer.Serialize(s.GameState.Television002.Shows));
        string folder=Path.Combine(Path.GetTempPath(),"Tv002",Guid.NewGuid().ToString("N"));var store=new GameSaveStore(folder);
        Assert.True(store.Save("tv.json",s).Success);var load=store.Load("tv.json",s);
        Assert.True(load.Success,load.Reason);Assert.Equal(frozen,JsonSerializer.Serialize(load.Candidate!.GameState.Television002!.Shows));
    }
    [Fact]
    public void V13WithUnknownTvHistoryBlocksDailyBeforeLosingItsCounterOrAnyRandom()
    {
        long host=0;var s=DailyCalendar002Tests.AtMidnight(DailyCalendar002Tests.New(()=>host));
        s.GameState.Television002=null;string before=JsonSerializer.Serialize(s.CaptureGameSave());host=60;
        Assert.False(s.ProcessBerryTime002());Assert.Contains("TV",s.TimeUpdateBlockedReason002);
        Assert.Equal(before,JsonSerializer.Serialize(s.CaptureGameSave()));
        var decoded=GameSaveIdentityCodec001.Decode(GameSaveIdentityCodec001.Encode(s));
        Assert.Equal(13,decoded.SchemaVersion);Assert.Null(decoded.Television002);
        Assert.Equal(133,decoded.Domain.World.Variables["VAR_DAILY_PICKED_BERRIES"]);
    }
    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void RealCapturePublishesOnlyAfterPartyOrPcPlacementAndOnceWithoutAnotherRandomDraw(bool full)
    {
        var (state,wild)=CampaignCapture006Tests.Fixture(full?6:1);
        state.Inventory.TryAdd(ItemId.MasterBall,1);
        var battle=new EncounterBattleSession067("tv-capture",state,wild,new(0,1),captureAllowed:true);
        Assert.Throws<InvalidOperationException>(()=>battle.CompleteTelevision002(65530,16,"HOENN"));
        var result=battle.Submit(new(battle.Id,battle.Revision,EncounterActionKind.Item,Item:ItemId.MasterBall));
        Assert.True(result.Accepted,result.Reason);Assert.True(result.Capture!.Value.Success);
        Assert.All(state.Television002!.Shows,Assert.Null);
        if(full)
        {
            Assert.Throws<InvalidOperationException>(()=>battle.CompleteTelevision002(65530,16,"HOENN"));
            var placed=battle.Submit(new(battle.Id,battle.Revision,EncounterActionKind.SendCapturedToPc));
            Assert.True(placed.Accepted,placed.Reason);Assert.NotNull(battle.CaughtPokemon006);
        }
        var random=state.RandomState;var party=JsonSerializer.Serialize(state.Party.Snapshot());
        battle.CompleteTelevision002(65530,16,"HOENN");
        Assert.Equal(new TvShow002(25,0,"",0,Masters:new(1,(ushort)SpeciesId.Zigzagoon,65530,(ushort)SpeciesId.Mudkip,16)),state.Television002.Shows[24]);
        Assert.Single(state.Television002.Shows,s=>s is not null);Assert.Equal(random,state.RandomState);
        battle.CompleteTelevision002(65531,17,"HOENN");Assert.Equal((ushort)1,state.Television002.Shows[24]!.Masters!.Caught);
        Assert.Equal(random,state.RandomState);Assert.Equal(party,JsonSerializer.Serialize(state.Party.Snapshot()));
    }
    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)] [InlineData(5)] [InlineData(6)] [InlineData(7)]
    public void InvalidV14CannotAdoptAnInventedOrPartiallyValidTvOwner(int mutation)
    {
        var s=LegalNewGameTests.New();LegalNewGameTests.SettleTruck(s);
        var node=JsonNode.Parse(GameSaveIdentityCodec001.Encode(s))!.AsObject();var state=node["state"]!.AsObject();
        switch(mutation)
        {
            case 0:state["television"]!["contract"]="invented";break;
            case 1:state["television"]!["shows"]!.AsArray().RemoveAt(0);break;
            case 2:state["television"]!["unexpected"]=1;break;
            case 3:state["baseSave"]!["schemaVersion"]=14;break;
            case 4:state["baseSave"]!["integritySha256"]=new string('0',64);break;
            case 5:state["television"]!["shows"]![0]=JsonSerializer.SerializeToNode(new TvShow002(37,1,"HOENN",2,NumberOne:new(5,20)),GameSaveJson.Options);break;
            case 6:state["television"]!["shows"]![5]=JsonSerializer.SerializeToNode(new TvShow002(37,
                unchecked((ushort)(s.GameState.PlayerIdentity!.OriginalTrainerId+1)),"HOENN",2,NumberOne:new(5,20)),GameSaveJson.Options);break;
            case 7:state["television"]!["shows"]![5]=JsonSerializer.SerializeToNode(new TvShow002(37,
                unchecked((ushort)s.GameState.PlayerIdentity!.OriginalTrainerId),"OTHER",2,NumberOne:new(5,20)),GameSaveJson.Options);break;
        }
        node["integritySha256"]=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(state,GameSaveJson.Options)));
        Assert.ThrowsAny<Exception>(()=>GameSaveIdentityCodec001.Decode(JsonSerializer.SerializeToUtf8Bytes(node,GameSaveJson.Options)));
        Assert.All(s.GameState.Television002!.Shows,Assert.Null);
    }
}
