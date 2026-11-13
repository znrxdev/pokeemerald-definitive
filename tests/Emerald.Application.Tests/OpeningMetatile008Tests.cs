using System.Text.Json;
using Emerald.MapImport;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class OpeningMetatile008Tests
{
    [Theory]
    [InlineData(1,0xE0,"EventScript_PictureBookShelf","Text_PictureBookShelf","There's a set of POKéMON picture books.")]
    [InlineData(8,0xE1,"EventScript_BookShelf","Text_BookShelf","It's filled with all sorts of books.")]
    [InlineData(9,0xE1,"EventScript_BookShelf","Text_BookShelf","It's filled with all sorts of books.")]
    public void PetalburgShelvesDispatchByImportedMetatileAndShowTheOriginalSign(
        ushort x,int behavior,string script,string message,string originalText)
    {
        string corpus=Path.Combine(AppContext.BaseDirectory,"Petalburg002");
        var map=ImportedWorldAdapter.Adapt(JsonSerializer.Deserialize<ImportedMap>(
            File.ReadAllText(Path.Combine(corpus,"House2.json")))!);
        var bundle=JsonSerializer.Deserialize<SourceEventBundle>(File.ReadAllText(Path.Combine(corpus,
            "FurnitureEvents.json")),EventContentCatalog.JsonOptions)!;
        var content=new EventContentCatalog(bundle,sceneServicesEnabled:true);
        var session=new TraversalSession(new([map]),map.Id,x,2,Facing.Up,eventContent:content);
        var before=session.CaptureGameSave();
        Assert.Equal(behavior,session.EffectiveCell(x,1)!.Behavior);
        Assert.True(EventProductCommands.Activate(session).Accepted);
        Assert.Equal(script,session.Events!.Snapshot.EventId);
        var dialogue=session.Events.Snapshot.Dialogue!;
        Assert.Equal(message,dialogue.MessageId);
        Assert.Equal(originalText,dialogue.Text);
        Assert.Equal(1,session.Events.Snapshot.LockCount);
        for(int tick=0;tick<300 && session.Events.IsActive;tick++)
        {
            if(session.Events.CanConfirmDialogue) Assert.True(EventProductCommands.Activate(session).Accepted);
            session.Tick(null);
        }
        Assert.False(session.Events.IsActive);
        Assert.Equal(1,session.Events.Snapshot.ReleaseCount);
        var after=session.CaptureGameSave();
        Assert.Equal(JsonSerializer.Serialize(before),JsonSerializer.Serialize(after));
    }

    [Theory]
    [InlineData("MAP_OLDALE_TOWN_POKEMON_CENTER_1F",2,2,Facing.Up,2,1,0xE2,"EventScript_PokemonCenterBookShelf","Text_PokemonCenterBookShelf","POKéMON magazines!\nPOKéMON PAL…")]
    [InlineData("MAP_OLDALE_TOWN_POKEMON_CENTER_1F",3,2,Facing.Up,3,1,0xE2,"EventScript_PokemonCenterBookShelf","Text_PokemonCenterBookShelf","POKéMON magazines!\nPOKéMON PAL…")]
    [InlineData("MAP_OLDALE_TOWN_MART",5,4,Facing.Right,6,4,0xE5,"EventScript_ShopShelf","Text_ShopShelf","The shelves brim with all sorts of\nPOKéMON merchandise.")]
    [InlineData("MAP_OLDALE_TOWN_MART",3,2,Facing.Up,3,1,0xE5,"EventScript_ShopShelf","Text_ShopShelf","The shelves brim with all sorts of\nPOKéMON merchandise.")]
    public void RealFurnitureBehaviorUsesTheOriginalDialogueWithoutAnExplicitMapEvent(string map,int x,int y,Facing facing,
        int tileX,int tileY,int behavior,string script,string message,string text)
    {
        var content=LegalNewGameTests.Content();
        var s=new TraversalSession(content.Maps,map,(ushort)x,(ushort)y,facing,eventContent:content.Events);
        Assert.Equal(behavior,s.EffectiveCell(tileX,tileY)!.Behavior);
        var rng=s.GameState.RandomState;var position=s.Snapshot;
        Assert.True(EventProductCommands.Activate(s).Accepted);
        Assert.Equal(script,s.Events!.Snapshot.EventId);
        Assert.Equal(message,s.Events.Snapshot.Dialogue!.MessageId);Assert.Equal(text,s.Events.Snapshot.Dialogue.Text);
        for(int tick=0;tick<300&&s.Events.IsActive;tick++)
        {
            if(s.Events.Snapshot.Dialogue is not null)Assert.True(EventProductCommands.Activate(s).Accepted);
            s.Tick(null);
        }
        Assert.False(s.Events.IsActive);Assert.Equal(rng,s.GameState.RandomState);
        Assert.Equal((position.Map,position.X,position.Y),(s.Snapshot.Map,s.Snapshot.X,s.Snapshot.Y));
        Assert.Empty(s.GameState.Inventory.Snapshot());
    }
}
