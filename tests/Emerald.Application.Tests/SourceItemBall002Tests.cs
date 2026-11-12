using System.Text.Json;
using System.Text.Json.Nodes;
using Emerald.Core;
using Emerald.MapImport;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class SourceItemBall002Tests
{
    private static TraversalSession Create(string symbol="ITEM_POTION",byte amount=0,string mapId="MAP_ROUTE102",
        InventoryState? bag=null,string flag="FLAG_ITEM_ROUTE_102_POTION")
    {
        var imported=JsonSerializer.Deserialize<ImportedMap>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Corpus/route102.json")))!;
        var map=ImportedWorldAdapter.Adapt(imported);
        var item=map.Objects.Single(row=>row.LocalId=="LOCALID_6");
        var raw=JsonNode.Parse(item.RawJson)!;
        raw["trainer_sight_or_berry_tree_id"]=symbol;
        raw["movement_range_x"]=amount;
        raw["flag"]=flag;
        item=item with { RawJson=raw.ToJsonString(),MovementRangeX=amount,Flag=flag };
        var header=JsonNode.Parse(map.OriginalHeaderJson)!;
        header["id"]=mapId;
        header["object_events"]=new JsonArray(raw.DeepClone());
        map=map with { Id=mapId,Objects=[item],OriginalHeaderJson=header.ToJsonString() };
        var source=JsonSerializer.Deserialize<SourceEventBundle>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Corpus/item-balls002.json")),EventContentCatalog.JsonOptions)!;
        var content=new EventContentCatalog(source,movementEnabled:true,sourceObjectsEnabled:true,sceneServicesEnabled:true);
        // Explicit component party, never a New Game or campaign acceptance seed.
        var party=new PartyState();
        var pokemon=new PersistentPokemon(SpeciesId.Mudkip,5,
            ExperienceTables.For(SpeciesCatalog.Get(SpeciesId.Mudkip).GrowthRate,5),NatureId.Hardy,IndividualValues.Max,new(),67);
        party.Add(PartyPokemon.Create(123,pokemon,[new(33,35,35)]));party.SelectActive(0);
        var owner=new ApplicationGameState(party,new Sfc32Random(17).Capture(),new(2700),bag??InventoryState.CreateSourcePockets133());
        var session=new TraversalSession(new([map]),map.Id,11,14,Facing.Down,eventContent:content,gameState:owner,options:new(TextSpeed.Instant));
        session.Events!.Sounds!.ReadPlayback=()=>new(false,false); // explicit headless playback input, runtime is validated separately.
        return session;
    }

    private static Dictionary<string,string> Run(TraversalSession session)
    {
        var events=session.Events!;
        Assert.True(EventProductCommands.Activate(session).Accepted,events.Snapshot.LastResult);
        return Drain(session);
    }

    private static Dictionary<string,string> Drain(TraversalSession session)
    {
        var events=session.Events!;
        var messages=new Dictionary<string,string>();
        for(int tick=0;tick<1200&&events.IsActive;tick++)
        {
            if(events.Snapshot.Dialogue is { TextComplete:true } text)
                messages[text.MessageId]=Assert.IsType<string>(text.VisibleText);
            if(events.CanConfirmDialogue)Assert.True(EventProductCommands.Activate(session).Accepted);
            session.Tick(null);
        }
        Assert.False(events.IsActive);
        Assert.Equal("EventCompleted",events.Snapshot.LastResult);
        Assert.Equal(events.Snapshot.LockCount,events.Snapshot.ReleaseCount);
        return messages;
    }

    [Theory]
    [InlineData("MAP_ROUTE102","ITEM_POTION",0,ItemId.Potion,1,"Potion","ITEMS")]
    [InlineData("MAP_PICKUP_TEST2","ITEM_POKE_BALL",2,ItemId.PokeBall,2,"Poké Balls","POKé BALLS")]
    [InlineData("MAP_PICKUP_TEST3","ITEM_ORAN_BERRY",3,ItemId.OranBerry,3,"Oran Berries","BERRIES")]
    public void SelectedTemplateDrivesSharedInventoryActorFlagAndOriginalMessages(string map,string symbol,byte rawAmount,
        ItemId item,ushort quantity,string name,string pocket)
    {
        var s=Create(symbol,rawAmount,map);
        var random=s.GameState.RandomState;
        var messages=Run(s);
        Assert.Equal(quantity,s.GameState.Inventory.Count(item));
        Assert.Contains("FLAG_ITEM_ROUTE_102_POTION",s.WorldSnapshot.Flags);
        Assert.DoesNotContain(s.Actors,actor=>actor.LocalId=="LOCALID_6");
        Assert.Equal(2700u,s.GameState.Wallet.Money);
        Assert.Equal(random,s.GameState.RandomState);
        string found=quantity==1?s.PlayerName+" found one "+name+"!":s.PlayerName+" found "+quantity+" "+name+"!";
        Assert.Equal(found,messages[quantity==1?"gText_PlayerFoundOneItem":"gText_PlayerFoundItems"]);
        Assert.Equal(s.PlayerName+" put away the "+name+"\nin the "+pocket+" POCKET.",messages["gText_PutItemInPocket"]);
        Assert.Contains(s.Events!.Snapshot.Trace,trace=>trace.Code==EventOpCode.PlayFanfare&&trace.Argument=="MUS_OBTAIN_ITEM");
        Assert.Equal(quantity,s.WorldSnapshot.Vars["VAR_0x8009"]);
        Assert.Equal(1,s.WorldSnapshot.Vars["VAR_0x8007"]);
        Assert.Equal(0,s.WorldSnapshot.Vars["VAR_0x8008"]);
        Assert.Equal(0,s.WorldSnapshot.Vars["VAR_RESULT"]);
        s.Tick(null);
        Assert.False(EventProductCommands.Activate(s).Accepted);
        Assert.Equal(quantity,s.GameState.Inventory.Count(item));
        Assert.Single(s.CaptureGameSave().World.ItemLedger,key=>key=="item-ball:"+map+":LOCALID_6");
    }

    [Fact]
    public void FullBagKeepsActorFlagPilesAndRngAndRunsTheOriginalFailureBranch()
    {
        var bag=InventoryState.CreateSourcePockets133();
        Assert.True(bag.TryAdd(ItemId.Potion,29970)); // source30 physical ITEM slots,999 each.
        var before=JsonSerializer.Serialize(bag.CaptureCheckpoint104());
        var s=Create(bag:bag);var random=s.GameState.RandomState;
        var messages=Run(s);
        Assert.Equal("Obtained the Potion!",messages["gText_ObtainedTheItem"]);
        Assert.Equal("Too bad!\nThe BAG is full…",messages["gText_TooBadBagIsFull"]);
        Assert.Equal(before,JsonSerializer.Serialize(bag.CaptureCheckpoint104()));
        Assert.DoesNotContain("FLAG_ITEM_ROUTE_102_POTION",s.WorldSnapshot.Flags);
        Assert.Contains(s.Actors,actor=>actor.LocalId=="LOCALID_6"&&!actor.IsInvisible);
        Assert.Empty(s.CaptureGameSave().World.ItemLedger);
        Assert.Equal(random,s.GameState.RandomState);
        Assert.DoesNotContain(s.Events!.Snapshot.Trace,trace=>trace.Code==EventOpCode.PlayFanfare);
        Assert.Equal(0,s.WorldSnapshot.Vars["VAR_0x8007"]);
        Assert.Equal(0,s.WorldSnapshot.Vars["VAR_RESULT"]);
        Assert.True(bag.TryRemove(ItemId.Potion,1));
        s.Tick(null);Run(s);
        Assert.Equal(29970,bag.Count(ItemId.Potion));
        Assert.Contains("FLAG_ITEM_ROUTE_102_POTION",s.WorldSnapshot.Flags);
    }

    [Theory]
    [InlineData("ITEM_NONE",0,"FLAG_ITEM_ROUTE_102_POTION","MAP_ROUTE102")]
    [InlineData("ITEM_NOT_REAL",1,"FLAG_ITEM_ROUTE_102_POTION","MAP_ROUTE102")]
    [InlineData("ITEM_POTION",1,"0","MAP_ROUTE102")]
    [InlineData("ITEM_POTION",1,"FLAG_ITEM_ROUTE_102_POTION","MAP_BATTLE_PYRAMID_FLOOR")]
    public void UnrepresentedTemplateIsRejectedBeforeItemsFlagsOrFanfare(string item,byte amount,string flag,string map)
    {
        var s=Create(item,amount,map,flag:flag);
        var before=JsonSerializer.Serialize(s.GameState.Inventory.CaptureCheckpoint104());
        Assert.False(EventProductCommands.Activate(s).Accepted);
        Assert.Equal(before,JsonSerializer.Serialize(s.GameState.Inventory.CaptureCheckpoint104()));
        s.Tick(null);
        Assert.Empty(s.CaptureGameSave().World.ItemLedger);
        Assert.DoesNotContain("FLAG_ITEM_ROUTE_102_POTION",s.WorldSnapshot.Flags);
        Assert.Single(s.Actors);
        Assert.False(s.Events!.Snapshot.InputLocked);
        Assert.DoesNotContain(s.Events.Snapshot.Trace,trace=>trace.Code==EventOpCode.PlayFanfare);
    }

    [Fact]
    public void PendingSelectSoundDelaysPickupWithoutGrantingOrRemovingAnything()
    {
        var s=Create();bool effectsBusy=true;
        s.Events!.Sounds!.ReadPlayback=()=>new(effectsBusy,false);
        Assert.True(EventProductCommands.Activate(s).Accepted);
        for(int tick=0;tick<10;tick++)s.Tick(null);
        Assert.Equal("SuspendedForSound",s.Events.Snapshot.Phase);
        Assert.Empty(s.GameState.Inventory.Snapshot());
        Assert.DoesNotContain("FLAG_ITEM_ROUTE_102_POTION",s.WorldSnapshot.Flags);
        Assert.Single(s.Actors);
        effectsBusy=false;Drain(s);
        Assert.Equal(1,s.GameState.Inventory.Count(ItemId.Potion));
    }

    [Fact]
    public void ExistingSaveContractRetainsPickupAndDoesNotGrantAgainAfterLoading()
    {
        var s=Create();Run(s);
        string folder=Path.Combine(Path.GetTempPath(),"item-ball002",Guid.NewGuid().ToString("N"));
        var store=new GameSaveStore(folder);
        var save=store.Save("component.json",s);
        Assert.True(save.Success,save.Reason);
        var bytes=File.ReadAllBytes(Path.Combine(folder,"component.json"));
        var read=store.Load("component.json",s);
        Assert.True(read.Success,read.Reason);
        var copy=read.Candidate!;
        Assert.Equal(s.GameState.RandomState,copy.GameState.RandomState);
        Assert.Equal(1,copy.GameState.Inventory.Count(ItemId.Potion));
        Assert.Contains("FLAG_ITEM_ROUTE_102_POTION",copy.WorldSnapshot.Flags);
        Assert.DoesNotContain(copy.Actors,actor=>actor.LocalId=="LOCALID_6");
        copy.Tick(null);
        Assert.False(EventProductCommands.Activate(copy).Accepted);
        Assert.Equal(1,copy.GameState.Inventory.Count(ItemId.Potion));
        Assert.Single(copy.CaptureGameSave().World.ItemLedger);
        Assert.Equal(bytes,File.ReadAllBytes(Path.Combine(folder,"component.json")));
    }

    [Fact]
    public void UnknownLegacyPocketHistoryIsNotInventedToPermitAPickup()
    {
        var s=Create(bag:new InventoryState());
        Assert.False(EventProductCommands.Activate(s).Accepted);
        s.Tick(null);
        Assert.Empty(s.GameState.Inventory.Snapshot());
        Assert.False(s.GameState.Inventory.UsesSourcePockets133);
        Assert.DoesNotContain("FLAG_ITEM_ROUTE_102_POTION",s.WorldSnapshot.Flags);
        Assert.Single(s.Actors);
        Assert.Empty(s.CaptureGameSave().World.ItemLedger);
    }
}
