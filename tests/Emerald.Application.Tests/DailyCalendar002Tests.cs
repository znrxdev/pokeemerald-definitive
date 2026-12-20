using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Emerald.Core;
using Emerald.Battle;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class DailyCalendar002Tests
{
    private static CampaignDailyState Tied()=>CampaignDailyState.Restore(42,3,
        Enumerable.Range(0,5).Select(i=>new DewfordTrendState(30,30,false,(ushort)i,5120,6656)).ToArray());
    [Fact]
    public void FirstTrendProposalPreservesRankAndDuplicateDoesNotConsumeRandom()
    {
        var daily = Tied();
        var rng = new Sfc32Random(8);
        var before = rng;
        var proposed = daily.ProposeTrend(5121, 6656, true, ref rng);
        Assert.True(proposed.Accepted);
        Assert.Equal((ushort)5121, proposed.State.Trends[0].FirstWord);
        Assert.Equal(daily.Trends[0].Trendiness, proposed.State.Trends[0].Trendiness);
        Assert.Equal(before, rng);
        var duplicate = proposed.State.ProposeTrend(5121, 6656, false, ref rng);
        Assert.False(duplicate.Accepted);
        Assert.Equal(proposed.State.Trends, duplicate.State.Trends);
        Assert.Equal(before, rng);
        var later = proposed.State.ProposeTrend(5122, 6656, false, ref rng);
        Assert.Contains(later.State.Trends, trend => trend.FirstWord == 5122);
        Assert.NotEqual(before, rng);
    }

    internal static TraversalSession New(Func<long> seconds,uint seed=0)
    {
        var data=LegalNewGameTests.Content();
        var s=NewGameSessionFactory.Create(data.Maps,data.Events,new("HOENN",PlayerAvatar.Brendan),data.Reset,
            data.Scripts,data.Doors,_=>new(true,"Component corpus"),new(TextSpeed.Instant),seed,new WorldClock(seconds));
        LegalNewGameTests.SettleTruck(s);
        // Retained V13 component corpus: the later TV envelope is not inferred.
        s.GameState.Television=null;return s;
    }
    internal static TraversalSession AtMidnight(TraversalSession s,bool legacy=false,byte? pokerus=null,bool member=false,
        string map="MAP_OLDALE_TOWN")
    {
        s.Events!.ClockState.Configure(23,59);
        var domain=s.CaptureGameSave();
        var shell=new TraversalSession(s.Catalogue,map,8,8,Facing.Down,eventContent:LegalNewGameTests.Content().Events,
            gameState:ApplicationGameState.Empty(0),deferLifecycle:true,clockState:s.Events.ClockState.Fork());
        var at=shell.CaptureGameSave();
        var variables=new Dictionary<string,int>(domain.World.Variables){["VAR_DAYS"]=0,["VAR_BIRCH_STATE"]=65535,
            ["VAR_FRONTIER_MANIAC_FACILITY"]=65535,["VAR_FRONTIER_GAMBLER_CHALLENGE"]=65535,
            ["VAR_DAILY_PICKED_BERRIES"]=133,["VAR_MIRAGE_RND_H"]=0,["VAR_MIRAGE_RND_L"]=0};
        domain=domain with{World=at.World with{PlayerName=domain.World.PlayerName,PlayerGender=domain.World.PlayerGender,
            Variables=variables,Flags=at.World.Flags.Append("FLAG_SYS_CLOCK_SET").Append("FLAG_DAILY_FLOWER_SHOP_RECEIVED_BERRY")
                .Append("FLAG_NATIVE_BIT_2336").ToArray(),DynamicObjects=at.World.DynamicObjects,Metatiles=at.World.Metatiles},Actors=at.Actors,
            WorldRandom=new(1,2,3,4,1)};
        var campaign=s.CaptureCampaignTimeline();var plots=campaign.Scene.BerryPlots.ToArray();
        // PECHA flower, one minute left, watered in all four stages: min2,
        // range1, independent roll6367 -> (3+1)/4 => yield3.
        plots[1]=new(3,BerryStage.Flowering,1,0,15,0,false,100,0);
        var result=shell.CreateGameSaveCandidate(domain,s.GameState.PlayerIdentity,services:s.CaptureCampaignServices(),
            acquisition:s.GameState.CampaignServices!.Acquisition!.Capture(),stacks:s.GameState.Inventory.StackSnapshot().ToArray(),
            campaignBerries:campaign with{Scene=campaign.Scene with{BerryPlots=plots}},advanceBerryTime:false,
            lastBerryUpdateSeconds:s.Events.ClockState.LastBerryUpdateSeconds,dailyState:legacy?null:Tied(),
            television:legacy?null:TelevisionState.NewGame());
        if(member)
        {
            var pokemon=new PersistentPokemon(SpeciesId.Mudkip,5,135,NatureId.Hardy,IndividualValues.Max,new(),67);
            result.Party.Add(PartyPokemon.Create(123,pokemon,[new((int)MoveId.Tackle,35,35)]) with{
                OriginalTrainerId=s.GameState.PlayerIdentity!.OriginalTrainerId,Pokerus=pokerus});
            result.Party.SelectActive(0);
        }
        return result;
    }
    [Fact]
    public void NewGameUsesIndependentDailySegmentAfterIdentityAndWritesOneExplicitV13Owner()
    {
        var s=New(()=>0);
        Assert.Equal(2491562112u,s.GameState.PlayerIdentity!.OriginalTrainerId);
        Assert.Equal(new Sfc32State(2725650939,1238749131,1526257089,19,1),s.GameState.NewGameTrace!.AfterIdentity);
        Assert.Equal(new Sfc32State(2448790887,3456450115,590227026,57,1),s.GameState.RandomState);
        Assert.Equal(1169785522u,s.GameState.DailyState!.DailySeed);
        Assert.Equal(1591410876u,(uint)((s.WorldSnapshot.Vars["VAR_POKELOT_RND2"]<<16)|s.WorldSnapshot.Vars["VAR_POKELOT_RND1"]));
        var raw=GameSaveSerializer.Encode(s);
        var decoded=GameSaveSerializer.Decode(raw);
        Assert.NotNull(decoded.Campaign);
        Assert.Equal(s.GameState.DailyState.Trends,decoded.Campaign.DailyState!.Trends);
        var clone=s.CreateGameSaveCandidate(decoded);
        Assert.Equal(s.GameState.RandomState,clone.GameState.RandomState);
        Assert.Equal(s.GameState.DailyState.Trends,clone.GameState.DailyState!.Trends);
    }
    [Fact]
    public void DailySeedTenTiesLotteryAndBerryYieldUseOneStreamAndCommitTogether()
    {
        long host=0;var s=AtMidnight(New(()=>host));host=60;
        Assert.True(s.ProcessBerryTime());Assert.Null(s.TimeUpdateBlockedReason);
        Assert.Equal(7u,s.GameState.DailyState!.DailySeed);
        Assert.Equal((byte)0,s.GameState.DailyState.WeatherCycle);
        Assert.All(s.GameState.DailyState.Trends,t=>Assert.Equal((byte)25,t.Trendiness));
        Assert.Equal(new Sfc32State(1536843402,3954377179,2437523358,17,1),s.GameState.RandomState);
        Assert.Equal(1,s.WorldSnapshot.Vars["VAR_DAYS"]);
        Assert.Equal(12345,s.WorldSnapshot.Vars["VAR_MIRAGE_RND_L"]);
        Assert.Equal(0,s.WorldSnapshot.Vars["VAR_MIRAGE_RND_H"]);
        uint lottery=(uint)((s.WorldSnapshot.Vars["VAR_POKELOT_RND2"]<<16)|s.WorldSnapshot.Vars["VAR_POKELOT_RND1"]);
        Assert.Equal(3173421724u,lottery);
        foreach(string name in new[]{"VAR_BIRCH_STATE","VAR_FRONTIER_MANIAC_FACILITY","VAR_FRONTIER_GAMBLER_CHALLENGE","VAR_DAILY_PICKED_BERRIES"})
            Assert.Equal(0,s.WorldSnapshot.Vars[name]);
        Assert.DoesNotContain("FLAG_DAILY_FLOWER_SHOP_RECEIVED_BERRY",s.WorldSnapshot.Flags);
        Assert.DoesNotContain("FLAG_NATIVE_BIT_2336",s.WorldSnapshot.Flags);
        Assert.Contains("FLAG_SYS_SHOAL_ITEM",s.WorldSnapshot.Flags);
        Assert.Equal(BerryStage.Ripe,s.BerryPlots[1].Stage);Assert.Equal((byte)3,s.BerryPlots[1].Yield);
        Assert.Equal(86400,s.Events!.ClockState.LastBerryUpdateSeconds);
        var rng=s.GameState.RandomState;Assert.False(s.ProcessBerryTime());Assert.Equal(rng,s.GameState.RandomState);
        host=20;Assert.False(s.ProcessBerryTime());Assert.Equal(rng,s.GameState.RandomState);
    }
    [Theory]
    [InlineData(true,false)] [InlineData(false,true)]
    public void UnknownHistoricalOwnersGateBeforeRngFlagsPlotsOrEitherCursor(bool legacy,bool unknownPokerus)
    {
        long host=0;var s=AtMidnight(New(()=>host),legacy,pokerus:null,member:unknownPokerus);
        var domain=JsonSerializer.Serialize(s.CaptureGameSave());var plots=s.BerryPlots.ToArray();
        var time=s.Events!.ClockState.LastBerryUpdateSeconds;host=60;
        Assert.False(s.ProcessBerryTime());Assert.NotNull(s.TimeUpdateBlockedReason);
        Assert.Equal(domain,JsonSerializer.Serialize(s.CaptureGameSave()));Assert.Equal(plots,s.BerryPlots);
        Assert.Equal(time,s.Events.ClockState.LastBerryUpdateSeconds);
        var stored=GameSaveSerializer.Decode(GameSaveSerializer.Encode(s));
        Assert.Equal(legacy,stored.Campaign!.DailyState is null);
        Assert.Equal(0,stored.Domain.World.Variables["VAR_DAYS"]);
    }
    [Theory]
    [InlineData(0x00,0x00)] [InlineData(0x01,0x10)] [InlineData(0x21,0x20)] [InlineData(0x35,0x34)]
    public void PokerusDailyExpiryUsesExplicitBytesAndPreservesTheStrain(byte input,byte expected)
    {
        long host=0;var s=AtMidnight(New(()=>host),pokerus:input,member:true);host=60;
        Assert.True(s.ProcessBerryTime());Assert.Equal(expected,s.Party.Active!.Pokerus);
    }
    [Fact]
    public void CenterDefersDailyAndMinuteUpdatesAndV13PreservesThemAcrossDisk()
    {
        long host=0;var s=AtMidnight(New(()=>host),map:"MAP_OLDALE_TOWN_POKEMON_CENTER_1F");host=60;
        Assert.False(s.ProcessBerryTime());Assert.Equal(4u,s.GameState.RandomState.Counter);
        string directory=Path.Combine(Path.GetTempPath(),"DailyCalendar002",Guid.NewGuid().ToString("N"));
        var store=new GameSaveStore(directory);Assert.True(store.Save("clock.json",s).Success);
        var load=store.Load("clock.json",s);Assert.True(load.Success,load.Reason);
        Assert.Equal(s.GameState.DailyState!.Trends,load.Candidate!.GameState.DailyState!.Trends);
        Assert.Equal(0,load.Candidate.WorldSnapshot.Vars["VAR_DAYS"]);
        Assert.Equal(86340,load.Candidate.Events!.ClockState.LastBerryUpdateSeconds);
    }
    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)] [InlineData(5)]
    public void InvalidV13NeverAdoptsPartialOwnersEvenWithAnOuterRehash(int mutation)
    {
        var s=New(()=>0);var before=s.GameState.RandomState;
        var node=JsonNode.Parse(HistoricalSaveFixtures.EncodeHistorical(s))!.AsObject();var state=node["state"]!.AsObject();
        switch(mutation)
        {
            case 0:state["daily"]!["weatherCycle"]=4;break;
            case 1:state["daily"]!["trends"]!.AsArray().RemoveAt(0);break;
            case 2:state["daily"]!["contract"]="invented";break;
            case 3:state["daily"]!["trends"]![0]!["maximum"]=0;break;
            case 4:state["baseSave"]!["schemaVersion"]=13;break;
            case 5:state["baseSave"]!["integritySha256"]=new string('0',64);break;
        }
        node["integritySha256"]=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(state,GameSaveJson.Options)));
        Assert.ThrowsAny<Exception>(()=>GameSaveSerializer.Decode(JsonSerializer.SerializeToUtf8Bytes(node,GameSaveJson.Options)));
        Assert.Equal(before,s.GameState.RandomState);Assert.NotNull(s.GameState.DailyState);
    }

    [Fact]
    public void LegacyDailyEnvelopeRetainsQuestionnaireAndExactBerryCursorWithoutFlatteningEitherContract()
    {
        var s=New(()=>0);s.Events!.ClockState.Configure(23,59);
        s.GameState.CampaignServices!.Questionnaire=new(521,5131,4144,4138);
        var raw=HistoricalSaveFixtures.EncodeHistorical(s);using var document=JsonDocument.Parse(raw);
        var questionnaire=document.RootElement.GetProperty("state").GetProperty("baseSave");
        Assert.Equal(12,questionnaire.GetProperty("schemaVersion").GetInt32());
        Assert.Equal(11,questionnaire.GetProperty("state").GetProperty("baseSave").GetProperty("schemaVersion").GetInt32());
        var saved=GameSaveSerializer.Decode(raw);var clone=s.CreateGameSaveCandidate(saved,advanceBerryTime:false);
        Assert.Equal(new QuestionnaireAnswer(521,5131,4144,4138),clone.GameState.CampaignServices!.Questionnaire);
        Assert.Equal(86340,clone.Events!.ClockState.LastBerryUpdateSeconds);
        Assert.Equal(s.GameState.DailyState!.Trends,clone.GameState.DailyState!.Trends);
        Assert.Equal(s.GameState.RandomState,clone.GameState.RandomState);
    }

    [Fact]
    public void PreviousDayAboveSignedRtcRangeDoesNotWrapIntoAnInventedPositiveCatchUp()
    {
        long host=0;var s=AtMidnight(New(()=>host));
        // RTC stores s16 days; at day32768 its value is negative. The native
        // comparison against the u16 VAR_DAYS must therefore decline daily work.
        host=32768L*86400-86340;
        var random=s.GameState.RandomState;
        Assert.True(s.ProcessBerryTime()); // minute growth can still occur
        Assert.Equal(0,s.WorldSnapshot.Vars["VAR_DAYS"]);
        Assert.Equal(random,s.GameState.RandomState); // tree expires by cutoff without yield
        Assert.Equal(42u,s.GameState.DailyState!.DailySeed);
    }
}
