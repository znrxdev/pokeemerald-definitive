using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class OpeningMetatile008Tests
{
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
