using System.Text.Json;
using Emerald.Core;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class OldaleEmployee008Tests
{
    private static TraversalSession Session(int x,int y,Facing facing,bool full=false)
    {
        var bundle=JsonSerializer.Deserialize<SourceEventBundle>(File.ReadAllText(
            Path.Combine(LegalNewGameTests.Root,"Events/oldale-employee008.json")),EventContentCatalog.JsonOptions)!;
        var entry=JsonSerializer.Deserialize<SourceEventBundle>(File.ReadAllText(
            Path.Combine(LegalNewGameTests.Root,"Events/oldale-entrance-001.json")),EventContentCatalog.JsonOptions)!;
        var content=new EventContentCatalog(new(1,bundle.Events.Concat(entry.Events).ToArray(),
            bundle.Dialogues.Concat(entry.Dialogues).ToArray(),bundle.MacroSourceSha256),
            movementEnabled:true,sourceObjectsEnabled:true,sceneServicesEnabled:true);
        var state=new ApplicationGameState(new(),new Sfc32Random(1).Capture(),inventory:new InventoryState(full?1:30));
        if(full)Assert.True(state.Inventory.TryAdd(ItemId.PokeBall,1));
        var initial=LegalNewGameTests.Content();
        var s=new TraversalSession(initial.Maps,"MAP_OLDALE_TOWN",(ushort)x,(ushort)y,facing,
            eventContent:content,gameState:state,mapScripts:initial.Scripts.Where(map=>map.Map=="MAP_OLDALE_TOWN").ToArray());
        for(int tick=0;tick<8;tick++)s.Tick(null);
        Assert.Equal((13,14),s.Actors.Where(a=>a.LocalId=="LOCALID_OLDALE_MART_EMPLOYEE").Select(a=>((int)a.X,(int)a.Y)).Single());
        return s;
    }

    private static string[] Talk(TraversalSession s)
    {
        var messages=new List<string>();
        var start=EventProductCommands.Activate(s);
        Assert.True(start.Accepted,JsonSerializer.Serialize(start));
        for(int tick=0;tick<3000&&s.Events!.IsActive;tick++)
        {
            if(s.Events.Snapshot.Dialogue is {} d)
            {
                if(messages.Count==0||messages[^1]!=d.MessageId)messages.Add(d.MessageId);
                if(s.Events.CanConfirmDialogue)Assert.True(EventProductCommands.Activate(s).Accepted);
            }
            s.Tick(null);
        }
        Assert.False(s.Events!.IsActive,s.Events.Snapshot.LastResult);
        Assert.False(s.Events.Snapshot.LastResult.StartsWith("EventFailed"),s.Events.Snapshot.LastResult);
        for(int tick=0;tick<4;tick++)s.Tick(null);
        return messages.ToArray();
    }

    // Independent source movement literals from OldaleTown/scripts.inc:
    // OnTransition sets employee(13,14); all three approaches end at
    // player(13,8), employee(13,7). The source map template alone is not enough.
    [Theory]
    [InlineData(13,13,Facing.Down)]
    [InlineData(13,15,Facing.Up)]
    [InlineData(12,14,Facing.Right)]
    public void SourceGuideAndPotionGiftExecuteFromAllThreeOriginalApproaches(int x,int y,Facing facing)
    {
        var s=Session(x,y,facing);var random=s.GameState.RandomState;
        Assert.Equal(new[]{"OldaleTown_Text_IWorkAtPokemonMart","OldaleTown_Text_ThisIsAPokemonMart",
            "gText_ObtainedTheItem","gText_PutItemInPocket","OldaleTown_Text_PotionExplanation"},Talk(s));
        Assert.Equal((13,8),((int)s.Snapshot.X,(int)s.Snapshot.Y));
        var employee=s.Actors.Single(actor=>actor.LocalId=="LOCALID_OLDALE_MART_EMPLOYEE");
        Assert.Equal((13,7),((int)employee.X,(int)employee.Y));
        Assert.Equal(1,s.GameState.Inventory.Count(ItemId.Potion));
        Assert.Contains("FLAG_RECEIVED_POTION_OLDALE",s.WorldSnapshot.Flags);
        Assert.Contains("story:oldale-potion",s.CaptureGameSave().World.ItemLedger);
        Assert.Equal(random,s.GameState.RandomState);
        Assert.Equal(new[]{"OldaleTown_Text_PotionExplanation"},Talk(s));
        Assert.Equal(1,s.GameState.Inventory.Count(ItemId.Potion));
        Assert.Equal(random,s.GameState.RandomState);
        Assert.Single(s.CaptureGameSave().World.ItemLedger);
    }

    [Fact]
    public void FullBagTakesTheOriginalFailureBranchAndDoesNotClaimTheGift()
    {
        var s=Session(13,15,Facing.Up,full:true);var random=s.GameState.RandomState;
        Assert.Equal(new[]{"OldaleTown_Text_IWorkAtPokemonMart","OldaleTown_Text_ThisIsAPokemonMart","gText_TooBadBagIsFull"},Talk(s));
        Assert.Equal(0,s.GameState.Inventory.Count(ItemId.Potion));
        Assert.Equal(1,s.GameState.Inventory.Count(ItemId.PokeBall));
        Assert.DoesNotContain("FLAG_RECEIVED_POTION_OLDALE",s.WorldSnapshot.Flags);
        Assert.Contains("FLAG_TEMP_1",s.WorldSnapshot.Flags);
        Assert.Empty(s.CaptureGameSave().World.ItemLedger);
        Assert.Equal(new[]{"OldaleTown_Text_PotionExplanation"},Talk(s));
        Assert.Equal(random,s.GameState.RandomState);
    }

    [Theory][InlineData("quantity")][InlineData("map")][InlineData("story")][InlineData("legacy-alias")]
    public void SharedGiftRejectsUnreviewedOperandsBeforeMutation(string mutation)
    {
        var maps=LegalNewGameTests.Content().Maps;
        var world=new WorldState("MAP_OLDALE_TOWN",13,1,Facing.Up,maps);
        world.SetFlag("FLAG_TEMP_1");world.SetVar("VAR_0x8000",28);world.SetVar("VAR_0x8001",1);
        if(mutation=="quantity")world.SetVar("VAR_0x8001",2);
        if(mutation=="map")world.SetPosition("MAP_ROUTE103",11,10);
        if(mutation=="story")world.ClearFlag("FLAG_TEMP_1");
        var state=new ApplicationGameState(new(),new Sfc32Random(1).Capture());
        var clock=new WorldClock();
        var special=new SourceSceneSpecials(world,new(clock),clock,new(world,state),state,new(),new(),new());
        Assert.Throws<NotSupportedException>(()=>special.Execute("source",mutation=="legacy-alias"?"AddSourcePokeBalls006":"AddSourceGift008"));
        Assert.Empty(state.Inventory.Snapshot());Assert.Empty(world.CapturePersistentState().ItemLedger);
    }
}
