using System.Text.Json;
using Emerald.Core;
using Emerald.MapImport;
using Emerald.World;
using Xunit;
using MapPosition=Emerald.World.MapPosition;

namespace Emerald.Application.Tests;

public sealed class WallyHouse002Tests
{
    private const string House="MAP_PETALBURG_CITY_WALLYS_HOUSE";
    private static string Corpus(string name)=>Path.Combine(AppContext.BaseDirectory,"Petalburg002",name);
    private static WorldMap Map(string name)=>ImportedWorldAdapter.Adapt(
        JsonSerializer.Deserialize<ImportedMap>(File.ReadAllText(Corpus(name)))!);
    private static SourceEventBundle Bundle=>JsonSerializer.Deserialize<SourceEventBundle>(
        File.ReadAllText(Corpus("WallyHouseEvents.json")),EventContentCatalog.JsonOptions)!;
    private static TraversalSession AtParent(ushort x,ushort y,Facing facing,int cityState=3)=>
        new(new([Map("City.json"),Map("WallyHouse.json")]),House,x,y,facing,
            eventContent:new(Bundle,movementEnabled:true,sourceObjectsEnabled:true,sceneServicesEnabled:true),
            gameState:ApplicationGameState.Empty(7),options:new(TextSpeed.Instant),
            mapScripts:JsonSerializer.Deserialize<SourceMapScriptDefinition[]>(File.ReadAllText(Corpus("WallyHouseLifecycle.json")))!,
            diagnosticVariables:new Dictionary<string,int>{{"VAR_PETALBURG_CITY_STATE",cityState}});

    private static string[] Speak(TraversalSession session)
    {
        session.Tick(null);
        Assert.True(session.Interact().Accepted);
        var text=new HashSet<string>();
        for(int tick=0;tick<1200 && session.Events!.IsActive;tick++)
        {
            if(session.Events.Snapshot.Dialogue is {} dialogue)
            {
                text.Add(dialogue.Text);
                if(session.Events.CanConfirmDialogue) session.Events.Confirm(dialogue.ExecutionId,dialogue.Revision);
            }
            session.Tick(null);
        }
        Assert.False(session.Events!.IsActive,session.Events.Snapshot.LastResult);
        Assert.Equal("EventCompleted",session.Events.Snapshot.LastResult);
        session.Tick(null);
        return text.ToArray();
    }

    [Fact]
    public void FatherUsesTheSourceFirstAndRepeatedDialogueAndPersistsTheOneFlag()
    {
        var s=AtParent(4,4,Facing.Left);
        var rng=s.GameState.RandomState;
        Assert.Contains(Speak(s),text=>text.Contains("Thank you for playing with WALLY",StringComparison.Ordinal));
        Assert.Contains("FLAG_THANKED_FOR_PLAYING_WITH_WALLY",s.WorldSnapshot.Flags);
        Assert.DoesNotContain("FLAG_RECEIVED_HM_SURF",s.WorldSnapshot.Flags);
        Assert.Contains(Speak(s),text=>text.Contains("I wonder how our WALLY is doing?",StringComparison.Ordinal));
        string directory=Path.Combine(Path.GetTempPath(),"WallyHouse002",Guid.NewGuid().ToString("N"));
        var store=new GameSaveStore(directory);
        Assert.True(store.Save("house.json",s).Success);
        var loaded=store.Load("house.json",s);
        Assert.True(loaded.Success,loaded.Reason);
        Assert.Contains(Speak(loaded.Candidate!),text=>text.Contains("I wonder how our WALLY is doing?",StringComparison.Ordinal));
        Assert.Equal(rng,loaded.Candidate!.GameState.RandomState);
        Assert.Empty(s.GameState.Inventory.Snapshot());
        Assert.Equal(0u,s.GameState.Wallet.Money);
    }

    [Theory]
    [InlineData(0)][InlineData(1)][InlineData(2)][InlineData(3)]
    public void MotherHasHerOriginalDialogueWithoutGivingTheFutureHm(int cityState)
    {
        var s=AtParent(7,6,Facing.Up,cityState);
        var rng=s.GameState.RandomState;
        var flags=s.WorldSnapshot.Flags;
        Assert.Contains(Speak(s),text=>text.Contains("WALLY was really happy",StringComparison.Ordinal));
        Assert.Equal(flags,s.WorldSnapshot.Flags);
        Assert.Equal(rng,s.GameState.RandomState);
        Assert.Empty(s.GameState.Inventory.Snapshot());
        Assert.Equal(cityState,s.WorldSnapshot.Vars["VAR_PETALBURG_CITY_STATE"]);
    }

    [Fact]
    public void BothOriginalExitTilesResolveToTheSameOutdoorDoor()
    {
        var house=Map("WallyHouse.json");
        var maps=new WorldMapCatalogue([Map("City.json"),house]);
        var inside=WorldWarpResolver.Resolve(maps,new("MAP_PETALBURG_CITY",7,5),3,Facing.Up,null);
        Assert.True(inside.Accepted,inside.Reason);
        Assert.Equal(new MapPosition(House,3,7),inside.Warp!.ArrivalPosition);
        foreach(ushort x in new ushort[]{3,4})
        {
            var outside=WorldWarpResolver.Resolve(maps,new(House,x,7),3,Facing.Down,null);
            Assert.True(outside.Accepted,outside.Reason);
            Assert.Equal(new MapPosition("MAP_PETALBURG_CITY",7,6),outside.Warp!.ArrivalPosition);
        }
    }
}
