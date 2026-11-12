using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Emerald.Core;
using Emerald.World;
using Emerald.Battle;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class CampaignBerrySave002Tests
{
    private static TraversalSession New(Func<long> seconds)
    {
        var c=LegalNewGameTests.Content();
        var s=NewGameSessionFactory.Create(c.Maps,c.Events,new("HOENN",PlayerAvatar.Brendan),c.Reset,c.Scripts,c.Doors,
            _=>new(true,"Imported test corpus"),new(TextSpeed.Instant),1,new(seconds));
        LegalNewGameTests.SettleTruck(s); return s;
    }
    private static TraversalSession WithPlot(TraversalSession template,BerryTreeState002 tree,int index=1)
    {
        var domain=template.CaptureGameSave();
        domain=domain with{World=domain.World with{Flags=domain.World.Flags.Append("FLAG_SYS_CLOCK_SET").Distinct().ToArray()}};
        var state=template.CaptureCampaignStateV2();
        var plots=state.Scene.BerryPlots.ToArray(); plots[index]=tree;
        return template.CreateGameSaveCandidate(domain,template.GameState.PlayerIdentity,
            services:template.CaptureCampaignServices005(),acquisition:template.GameState.CampaignServices005!.Acquisition006!.Capture(),
            stacks008:template.GameState.Inventory.StackSnapshot008().ToArray(),
            campaignBerries002:state with{Scene=state.Scene with{BerryPlots=plots}},advanceBerryTime002:false,
            lastBerryUpdateSeconds002:template.Events!.ClockState.LastBerryUpdateSeconds002);
    }
    // PECHA, source GEN3: 180 minutes/stage; ripe=720, min yield2.
    // These scalar expectations do not call the growth engine under test.
    private static readonly BerryTreeState002 Planted=new(3,BerryStage002.Planted,180,0,0,0,false,100,0);
    private static TraversalSession AtMap(TraversalSession s,string map,ushort x,ushort y,EventContentCatalog? events=null)
    {
        var shell=new TraversalSession(s.Catalogue,map,x,y,Facing.Down,eventContent:events??LegalNewGameTests.Content().Events,
            warpResources:_=>new(true,"Test resources"),trainers:TrainerCampaignConfiguration098.SemanticV1(),
            options:new(TextSpeed.Instant),deferLifecycle:true,clockState:s.Events!.ClockState.Fork002());
        var domain=s.CaptureGameSave(); var target=shell.CaptureGameSave();
        domain=domain with{World=target.World with{PlayerName=domain.World.PlayerName,PlayerGender=domain.World.PlayerGender,
            Variables=domain.World.Variables,Flags=target.World.Flags.Append("FLAG_SYS_CLOCK_SET").Append("FLAG_SYS_POKEMON_GET").ToArray()},Actors=target.Actors};
        return shell.CreateGameSaveCandidate(domain,s.GameState.PlayerIdentity,services:s.CaptureCampaignServices005(),
            acquisition:s.GameState.CampaignServices005!.Acquisition006!.Capture(),stacks008:s.GameState.Inventory.StackSnapshot008().ToArray(),
            campaignBerries002:s.CaptureCampaignStateV2(),advanceBerryTime002:false,
            lastBerryUpdateSeconds002:s.Events.ClockState.LastBerryUpdateSeconds002);
    }

    [Fact]
    public void PokemonCenterDefersTheSameClockAndPlotsUntilReturningToTheField()
    {
        long host=100; var s=New(()=>host); s.Events!.ClockState.Configure(0,0); s=WithPlot(s,Planted);
        var center=AtMap(s,"MAP_OLDALE_TOWN_POKEMON_CENTER_1F",7,8);
        host+=181*60; Assert.False(center.ProcessBerryTime002());
        var bytes=GameSaveIdentityCodec001.Encode(center);
        var copy=center.CreateGameSaveCandidate(GameSaveIdentityCodec001.Decode(bytes));
        Assert.Equal(Planted,copy.BerryPlots002[1]); Assert.Equal(0,copy.Events!.ClockState.LastBerryUpdateMinute002);
        var outside=AtMap(copy,"MAP_OLDALE_TOWN",8,8);
        Assert.True(outside.ProcessBerryTime002()); Assert.Equal(BerryStage002.Sprouted,outside.BerryPlots002[1].Stage);
        Assert.Equal(179,outside.BerryPlots002[1].MinutesUntilNextStage);
        Assert.Equal(181,outside.Events!.ClockState.LastBerryUpdateMinute002);
    }

    [Fact]
    public void ATrainerBattleDefersFieldYieldDrawsAndCursorDuringItsCommittedActions()
    {
        long host=0; var s=New(()=>host); s.Events!.ClockState.Configure(0,0);
        var pokemon=new PersistentPokemon(SpeciesId.Mudkip,20,ExperienceTables.For(SpeciesCatalog.Get(SpeciesId.Mudkip).GrowthRate,20),
            NatureId.Hardy,IndividualValues.Max,new(),67);
        s.Party.Add(PartyPokemon.Create(100,pokemon,[new((int)MoveId.Tackle,35,35)]) with{OriginalTrainerId=s.GameState.PlayerIdentity!.OriginalTrainerId});
        s.Party.SelectActive(0);
        s=WithPlot(s,Planted with{Stage=BerryStage002.Flowering,MinutesUntilNextStage=1,Watered=3});
        var bundle=JsonSerializer.Deserialize<SourceEventBundle>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Corpus/route102-trainers002.json")),EventContentCatalog.JsonOptions)!;
        var content=new EventContentCatalog(bundle,movementEnabled:true,trainerBattlesEnabled:true,sourceObjectsEnabled:true,sceneServicesEnabled:true);
        s=AtMap(s,"MAP_ROUTE102",33,17,content);
        Assert.True(s.Events!.TryTrainerSight002());
        for(int i=0;i<300 && s.Events.TrainerBattles!.Phase!=TrainerCampaignPhase098.Active;i++)
        {
            if(s.Events.Snapshot.Dialogue is {} dialogue) s.Events.Confirm(dialogue.ExecutionId,dialogue.Revision);
            s.Tick(null);
        }
        Assert.Equal(TrainerCampaignPhase098.Active,s.Events.TrainerBattles!.Phase);
        var rng=s.GameState.RandomState; var plots=s.BerryPlots002; host+=60;
        Assert.False(s.ProcessBerryTime002());
        for(int i=0;i<8200;i++) s.Tick(null);
        Assert.Equal(rng,s.GameState.RandomState); Assert.Equal(plots,s.BerryPlots002);
        Assert.Equal(0,s.Events.ClockState.LastBerryUpdateMinute002);
    }

    [Fact]
    public void WateredFloweringPlotsConsumeTheExistingApplicationStreamInIndexedOrder()
    {
        long host=0; var s=New(()=>host); s.Events!.ClockState.Configure(0,0); s=WithPlot(s,Planted);
        var domain=s.CaptureGameSave(); var saved=s.CaptureCampaignStateV2(); var plots=saved.Scene.BerryPlots.ToArray();
        // Independent SFC32 arithmetic: draws44273,18693, then7604 from this
        // explicit state. Pomeg min2/max6, watercount1 => yields3 and3.
        plots[1]=new(21,BerryStage002.Flowering,1,0,1,0,false,100,0);
        plots[127]=plots[1];
        domain=domain with{WorldRandom=new(0x12345678,0x9abcdef0,0x13579bdf,17,1)};
        s=s.CreateGameSaveCandidate(domain,s.GameState.PlayerIdentity,services:s.CaptureCampaignServices005(),
            acquisition:s.GameState.CampaignServices005!.Acquisition006!.Capture(),stacks008:s.GameState.Inventory.StackSnapshot008().ToArray(),
            campaignBerries002:saved with{Scene=saved.Scene with{BerryPlots=plots}},advanceBerryTime002:false);
        host+=60; var result=GameSaveIdentityCodec001.Decode(GameSaveIdentityCodec001.Encode(s));
        Assert.Equal((byte)3,result.CampaignBerries002!.Scene.BerryPlots[1].Yield);
        Assert.Equal((byte)3,result.CampaignBerries002.Scene.BerryPlots[127].Yield);
        Assert.Equal(new Sfc32State(2923655402,1869652940,1451955708,19,1),s.GameState.RandomState);
        var actual=s.GameState.Random; Assert.Equal((ushort)7604,actual.Next16());
        Assert.Equal(new SavedRandomV1(2923655402,1869652940,1451955708,19,1),result.Domain.WorldRandom);
    }

    [Fact]
    public void AbsoluteClockPreservesSecondsDaysAndBackwardCatchupAcrossASeparateOwner()
    {
        long host=10000; var clock=new WorldClock(()=>host); clock.Configure(23,59);
        host+=59; var saved=clock.Capture002();
        Assert.Equal(86399,saved.AbsoluteSeconds); Assert.Equal(1439,saved.LastBerryUpdateMinute);
        host+=2; var copy=clock.Fork002(); copy.Restore002(saved);
        Assert.Equal(0,copy.MinutesOfDay); Assert.Equal(86401,copy.Capture002().AbsoluteSeconds);
        Assert.Equal(1439,copy.LastBerryUpdateMinute002);
        host-=120; Assert.Equal(1438,copy.MinutesOfDay);
        Assert.Equal(1439,copy.LastBerryUpdateMinute002);
        Assert.Equal(1439,clock.LastBerryUpdateMinute002); // No mutable clock sharing.
    }

    [Fact]
    public void AnOverflowingClockRestoreDoesNotPartiallyReplaceTheExistingClock()
    {
        long host=1; var clock=new WorldClock(()=>host); clock.Configure(3,4); var before=clock.Capture002();
        Assert.Throws<InvalidDataException>(()=>clock.Restore002(new(true,315537897599,0,0)));
        Assert.Equal(before,clock.Capture002());
    }

    [Fact]
    public void SavingCommitsElapsedPlotsAndRngBeforeTheSnapshotAndRestoresExactlyOnce()
    {
        long host=1000; var s=New(()=>host); s.Events!.ClockState.Configure(0,0); s=WithPlot(s,Planted);
        var beforeRandom=s.GameState.RandomState; host+=181*60+17;
        var bytes=GameSaveIdentityCodec001.Encode(s); var d=GameSaveIdentityCodec001.Decode(bytes);
        Assert.Equal(11,d.SchemaVersion); Assert.Null(d.Campaign); Assert.NotNull(d.CampaignBerries002);
        Assert.Equal(BerryStage002.Sprouted,d.CampaignBerries002.Scene.BerryPlots[1].Stage);
        Assert.Equal(179,d.CampaignBerries002.Scene.BerryPlots[1].MinutesUntilNextStage);
        Assert.Equal(61,d.CampaignBerries002.Scene.BerryPlots[1].MoistureClock);
        Assert.Equal(10877,d.CampaignBerries002.Clock.AbsoluteSeconds);
        Assert.Equal(181,d.CampaignBerries002.Clock.LastBerryUpdateMinute);
        Assert.Equal(10877,d.LastBerryUpdateSeconds002);
        Assert.Equal(beforeRandom,s.GameState.RandomState);
        host+=60;
        var readback=s.CreateGameSaveCandidate(d,advanceBerryTime002:false);
        Assert.Equal(179,readback.BerryPlots002[1].MinutesUntilNextStage);
        var loaded=s.CreateGameSaveCandidate(d);
        Assert.Equal(178,loaded.BerryPlots002[1].MinutesUntilNextStage);
        Assert.Equal(62,loaded.BerryPlots002[1].MoistureClock);
        Assert.Equal(182,loaded.Events!.ClockState.LastBerryUpdateMinute002);
        Assert.Equal(10937,loaded.Events.ClockState.LastBerryUpdateSeconds002);
        Assert.Equal(179,s.BerryPlots002[1].MinutesUntilNextStage);
        Assert.Equal(loaded.BerryPlots002,GameSaveIdentityCodec001.Decode(GameSaveIdentityCodec001.Encode(loaded)).CampaignBerries002!.Scene.BerryPlots);
    }

    [Fact]
    public void BackwardHostClockLeavesPlotAndCursorUntouchedUntilItPassesTheOldMinute()
    {
        long host=20000; var s=New(()=>host); s.Events!.ClockState.Configure(1,0); s=WithPlot(s,Planted);
        var bytes=GameSaveIdentityCodec001.Encode(s); host-=120;
        var loaded=s.CreateGameSaveCandidate(GameSaveIdentityCodec001.Decode(bytes));
        Assert.Equal(Planted,loaded.BerryPlots002[1]); Assert.Equal(60,loaded.Events!.ClockState.LastBerryUpdateMinute002);
        Assert.False(loaded.ProcessBerryTime002()); host+=120;
        Assert.False(loaded.ProcessBerryTime002()); Assert.Equal(Planted,loaded.BerryPlots002[1]);
        host+=60; Assert.True(loaded.ProcessBerryTime002());
        Assert.Equal(179,loaded.BerryPlots002[1].MinutesUntilNextStage); Assert.Equal(61,loaded.Events.ClockState.LastBerryUpdateMinute002);
    }

    [Fact]
    public void CrossingTheClockMinuteDoesNotAdvanceGrowthUntilSixtySecondsHaveElapsed()
    {
        long host=20000;
        var original=New(()=>host);
        original.Events!.ClockState.Configure(0,0);
        host+=17;
        original.Events.ClockState.InitializeBerryTime002();
        var session=WithPlot(original,Planted with { MinutesUntilNextStage=1 });
        var clock=session.Events!.ClockState;
        var rng=session.GameState.RandomState;

        host+=59;
        Assert.Equal(1,clock.MinutesOfDay);
        Assert.False(session.ProcessBerryTime002());
        Assert.Equal(17,clock.LastBerryUpdateSeconds002);
        Assert.Equal(1,session.BerryPlots002[1].MinutesUntilNextStage);

        host++;
        Assert.True(session.ProcessBerryTime002());
        Assert.Equal(77,clock.LastBerryUpdateSeconds002);
        Assert.Equal(BerryStage002.Sprouted,session.BerryPlots002[1].Stage);
        Assert.Equal(180,session.BerryPlots002[1].MinutesUntilNextStage);

        host-=78;
        Assert.False(session.ProcessBerryTime002());
        host+=137;
        Assert.False(session.ProcessBerryTime002());
        Assert.Equal(77,clock.LastBerryUpdateSeconds002);
        host+=11;
        Assert.True(session.ProcessBerryTime002());
        Assert.Equal(147,clock.LastBerryUpdateSeconds002);
        Assert.Equal(179,session.BerryPlots002[1].MinutesUntilNextStage);
        Assert.Equal(rng,session.GameState.RandomState);
    }

    [Fact]
    public void HistoricalV6RemainsMinuteOnlyUntilAnActualGrowthUpdate()
    {
        long host=150;
        var original=New(()=>host);
        original.Events!.ClockState.Configure(0,0);
        var session=WithPlot(original,Planted);
        host+=17;
        var legacy=GameSaveIdentityCodec001.Decode(CampaignBerrySaveCodec002.Encode(session));
        var loaded=session.CreateGameSaveCandidate(legacy);
        Assert.Null(legacy.LastBerryUpdateSeconds002);
        Assert.Null(loaded.Events!.ClockState.LastBerryUpdateSeconds002);
        Assert.Equal(6,GameSaveIdentityCodec001.Decode(GameSaveIdentityCodec001.Encode(loaded)).SchemaVersion);

        host+=50;
        Assert.True(loaded.ProcessBerryTime002());
        Assert.Equal(179,loaded.BerryPlots002[1].MinutesUntilNextStage);
        var upgraded=GameSaveIdentityCodec001.Decode(GameSaveIdentityCodec001.Encode(loaded));
        Assert.Equal(11,upgraded.SchemaVersion);
        Assert.Equal(67,upgraded.LastBerryUpdateSeconds002);
        host+=53;
        Assert.False(loaded.ProcessBerryTime002());
        Assert.Equal(67,loaded.Events.ClockState.LastBerryUpdateSeconds002);
        Assert.Equal(179,loaded.BerryPlots002[1].MinutesUntilNextStage);
    }

    [Fact]
    public void ExactCursorAndRegistrationSurviveDiskLoadBeforeAndAfterTheGrowthBoundary()
    {
        long host=700;
        var original=New(()=>host);
        original.Events!.ClockState.Configure(0,0);
        host+=17;
        original.Events.ClockState.InitializeBerryTime002();
        var session=WithPlot(original,Planted with { MinutesUntilNextStage=1 });
        session.GameState.Inventory.TryAdd(ItemId.WailmerPail,1);
        session.GameState.ToggleRegisteredKeyItem002(ItemId.WailmerPail);
        var store=new GameSaveStore(Path.Combine(Path.GetTempPath(),"BerryTimeV11",Guid.NewGuid().ToString("N")));
        Assert.True(store.Save("clock.json",session).Success);
        host+=59;
        var early=store.Load("clock.json",New(()=>host));
        Assert.True(early.Success,early.Reason);
        Assert.Equal(17,early.Candidate!.Events!.ClockState.LastBerryUpdateSeconds002);
        Assert.Equal(BerryStage002.Planted,early.Candidate.BerryPlots002[1].Stage);
        Assert.Equal(ItemId.WailmerPail,early.Candidate.GameState.RegisteredKeyItem002);
        host++;
        var grown=store.Load("clock.json",New(()=>host));
        Assert.True(grown.Success,grown.Reason);
        Assert.Equal(77,grown.Candidate!.Events!.ClockState.LastBerryUpdateSeconds002);
        Assert.Equal(BerryStage002.Sprouted,grown.Candidate.BerryPlots002[1].Stage);
        Assert.Equal(180,grown.Candidate.BerryPlots002[1].MinutesUntilNextStage);
        Assert.Equal(ItemId.WailmerPail,grown.Candidate.GameState.RegisteredKeyItem002);
        Assert.Equal(session.GameState.PlayerIdentity,grown.Candidate.GameState.PlayerIdentity);
        Assert.Equal(session.GameState.RandomState,grown.Candidate.GameState.RandomState);
    }

    [Theory]
    [InlineData("base-schema")]
    [InlineData("missing-cursor")]
    [InlineData("wrong-minute")]
    [InlineData("overflow-cursor")]
    [InlineData("base-digest")]
    [InlineData("outer-digest")]
    public void InvalidExactCursorEnvelopeCannotReplaceAValidSession(string mutation)
    {
        long host=100;
        var original=New(()=>host);
        original.Events!.ClockState.Configure(0,0);
        var session=WithPlot(original,Planted);
        byte[] before=GameSaveIdentityCodec001.Encode(session);
        var root=JsonNode.Parse(before)!;
        var payload=root["state"]!;
        var baseSave=payload["baseSave"]!;
        switch(mutation)
        {
            case "base-schema": baseSave["schemaVersion"]=11; break;
            case "missing-cursor": payload.AsObject().Remove("lastBerryUpdateSeconds"); break;
            case "wrong-minute": payload["lastBerryUpdateSeconds"]=60; break;
            case "overflow-cursor": payload["lastBerryUpdateSeconds"]=long.MinValue; break;
            case "base-digest": baseSave["integritySha256"]=new string('0',64); break;
        }
        root["integritySha256"]=mutation=="outer-digest"?new string('0',64):Convert.ToHexString(
            SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(payload,GameSaveJson.Options)));
        string directory=Path.Combine(Path.GetTempPath(),"BadBerryTimeV11",Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory,"bad.json"),root.ToJsonString(GameSaveJson.Options));
        var load=new GameSaveStore(directory).Load("bad.json",session);
        Assert.False(load.Success,load.Reason);
        Assert.Null(load.Candidate);
        Assert.Equal(before,GameSaveIdentityCodec001.Encode(session));
    }

    [Fact]
    public void LegacySnapshotsStartTheirOfflineAnchorNowAndPreserveOnlyKnownInitialTrees()
    {
        long host=999999; var s=New(()=>host); s.Events!.ClockState.Configure(12,34);
        var old=CampaignSaveCodec.Encode(s,s.CaptureGameSave()); var d=GameSaveIdentityCodec001.Decode(old);
        Assert.Equal(2,d.SchemaVersion); var rows=d.Campaign!.Scene.BerryTrees;
        host+=50000000; var loaded=s.CreateGameSaveCandidate(d);
        Assert.Null(loaded.GameState.CampaignServices005);
        Assert.Equal(rows.Length,loaded.BerryPlots002.Count(p=>p.Berry!=0));
        Assert.All(loaded.BerryPlots002.Where(p=>p.Berry!=0),p=>Assert.True(p.StopGrowth));
        Assert.Equal(JsonSerializer.Serialize(rows),JsonSerializer.Serialize(loaded.CaptureCampaignState()!.Scene.BerryTrees));
        Assert.Equal(754,loaded.Events!.ClockState.LastBerryUpdateMinute002);
        var upgraded=GameSaveIdentityCodec001.Decode(GameSaveIdentityCodec001.Encode(loaded));
        Assert.Equal(6,upgraded.SchemaVersion); Assert.Null(upgraded.Services); Assert.Null(upgraded.Acquisition);
        Assert.Equal(host,upgraded.CampaignBerries002!.Clock.HostUtcSeconds);
        Assert.Equal(45240,upgraded.CampaignBerries002.Clock.AbsoluteSeconds);
        Assert.Equal(s.GameState.RandomState,loaded.GameState.RandomState);
    }

    [Fact]
    public void V6PreservesPhysicalPilesWaldaHistoryIdentityAndSourceEmptyTimerWithoutLegacyProjection()
    {
        long host=0; var s=New(()=>host); s.GameState.Inventory.TryAdd(ItemId.PokeBall,1000);
        s.GameState.Inventory.ReorderSourceStacks008("POCKET_POKE_BALLS",[1,0]);
        var services=s.GameState.CampaignServices005!;
        services.Walda=WaldaWallpaper005.Initial with{Phrase="PEEKABOO!"};
        var saved=s.CaptureCampaignStateV2(); var plots=saved.Scene.BerryPlots.ToArray();
        plots[127]=BerryTreeState002.Empty with{MinutesUntilNextStage=180};
        var copy=s.CreateGameSaveCandidate(s.CaptureGameSave(),s.GameState.PlayerIdentity,
            services:s.CaptureCampaignServices005(),acquisition:services.Acquisition006!.Capture(),
            stacks008:s.GameState.Inventory.StackSnapshot008().ToArray(),campaignBerries002:saved with{Scene=saved.Scene with{BerryPlots=plots}});
        Assert.Throws<InvalidOperationException>(()=>copy.CaptureCampaignState());
        var next=copy.CreateGameSaveCandidate(GameSaveIdentityCodec001.Decode(GameSaveIdentityCodec001.Encode(copy)));
        Assert.Equal(plots,next.BerryPlots002); Assert.Equal(s.GameState.Inventory.StackSnapshot008(),next.GameState.Inventory.StackSnapshot008());
        Assert.Equal(services.Walda,next.GameState.CampaignServices005!.Walda);
        Assert.Equal(JsonSerializer.Serialize(services.Acquisition006.Capture()),JsonSerializer.Serialize(next.GameState.CampaignServices005.Acquisition006!.Capture()));
        Assert.Equal(s.GameState.PlayerIdentity,next.GameState.PlayerIdentity); Assert.Equal(s.GameState.RandomState,next.GameState.RandomState);
    }

    [Fact]
    public void WorldPlotRestorationValidatesAllRowsBeforeReplacingTheSingleOwner()
    {
        var world=new WorldState("UNIMPORTED_TEST_MAP",0,0);
        world.SetBerryPlot002(1,Planted); var snapshot=world.BerryPlots002.ToArray();
        var invalid=snapshot.ToArray(); invalid[127]=Planted with{Watered=16};
        Assert.Throws<InvalidDataException>(()=>world.RestoreBerryPlots002(invalid));
        Assert.Equal(snapshot,world.BerryPlots002);
        var external=world.BerryPlots002.ToArray(); external[1]=BerryTreeState002.Empty;
        Assert.Equal(Planted,world.BerryPlot002(1));
    }

    [Theory]
    [InlineData("missing-plots")][InlineData("127-plots")][InlineData("duplicate-field")]
    [InlineData("missing-clock-field")][InlineData("bad-stage")][InlineData("bad-clock")]
    [InlineData("missing-piles")][InlineData("piles-total")][InlineData("missing-walda")]
    [InlineData("wrong-compatibility")][InlineData("bad-digest")]
    [InlineData("null-flags")][InlineData("null-graphics")][InlineData("null-metatile")]
    public void CorruptV6CannotReplaceAValidSessionEvenWithRecomputedIntegrity(string mutation)
    {
        long host=0; var s=New(()=>host); s.GameState.Inventory.TryAdd(ItemId.Potion,2);
        var before=CampaignBerrySaveCodec002.Encode(s); var root=JsonNode.Parse(before)!;
        var state=root["state"]!; var campaign=state["campaign"]!;
        switch(mutation)
        {
            case "missing-plots": campaign["scene"]!.AsObject().Remove("berryPlots"); break;
            case "127-plots": campaign["scene"]!["berryPlots"]!.AsArray().RemoveAt(127); break;
            case "missing-clock-field": campaign["clock"]!.AsObject().Remove("hostUtcSeconds"); break;
            case "bad-stage": campaign["scene"]!["berryPlots"]![1]!["stage"]=6; break;
            case "bad-clock": campaign["clock"]!["lastBerryUpdateMinute"]=7; break;
            case "missing-piles": state["bagStacks"]=null; break;
            case "piles-total": state["bagStacks"]![0]!["quantity"]=1; break;
            case "missing-walda": state["services"]!.AsObject().Remove("walda"); break;
            case "null-flags": state["domain"]!["world"]!["flags"]=null; break;
            case "null-graphics": campaign["scene"]!["sourceGraphics"]!["VAR_OBJ_GFX_ID_0"]=null; break;
            case "null-metatile": campaign["scene"]!["sourceMetatiles"]=new JsonArray((JsonNode?)null); break;
            case "wrong-compatibility": root["compatibility"]="canonical-domain-v5-campaign-physical-bag-v1"; break;
        }
        if(mutation!="bad-digest") root["integritySha256"]=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(state,GameSaveJson.Options)));
        else root["integritySha256"]=new string('0',64);
        string json=root.ToJsonString(GameSaveJson.Options);
        if(mutation=="duplicate-field") json=json.Replace("\"hostUtcSeconds\":0","\"hostUtcSeconds\":0,\"hostUtcSeconds\":0",StringComparison.Ordinal);
        string dir=Path.Combine(Path.GetTempPath(),"BerryV6Invalid",Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir,"invalid.json"),json);
        var result=new GameSaveStore(dir).Load("invalid.json",s);
        Assert.False(result.Success,result.Reason); Assert.Null(result.Candidate);
        Assert.Equal(before,CampaignBerrySaveCodec002.Encode(s));
    }
}
