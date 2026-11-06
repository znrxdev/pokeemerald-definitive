using System.Text.Json;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class OpeningSourceNpcs008Tests
{
    [Theory]
    [InlineData("MAP_OLDALE_TOWN",7,17,Facing.Up,0,"Common_EventScript_ShowPokemonCenterSign","gText_PokemonCenterSign")]
    [InlineData("MAP_OLDALE_TOWN",15,7,Facing.Up,0,"Common_EventScript_ShowPokemartSign","gText_PokemartSign")]
    [InlineData("MAP_LITTLEROOT_TOWN",15,10,Facing.Right,0,"LittlerootTown_EventScript_Twin","LittlerootTown_Text_IfYouGoInGrassPokemonWillJumpOut")]
    [InlineData("MAP_LITTLEROOT_TOWN",15,10,Facing.Right,1,"LittlerootTown_EventScript_Twin","LittlerootTown_Text_CanYouGoSeeWhatsHappening")]
    public void OriginalSignsAndTwinExecuteUsingExistingSharedServices(string map,int x,int y,Facing facing,int story,string script,string message)
    {
        var bundle=JsonSerializer.Deserialize<SourceEventBundle>(File.ReadAllText(
            Path.Combine(LegalNewGameTests.Root,"Events/opening-source-npcs008.json")),EventContentCatalog.JsonOptions)!;
        var content=new EventContentCatalog(bundle,movementEnabled:true,sourceObjectsEnabled:true,sceneServicesEnabled:true);
        var s=new TraversalSession(LegalNewGameTests.Content().Maps,map,(ushort)x,(ushort)y,facing,
            diagnosticVariables:new Dictionary<string,int>{{"VAR_LITTLEROOT_TOWN_STATE",story}},eventContent:content);
        var random=s.GameState.RandomState;
        Assert.True(EventProductCommands.Activate(s).Accepted);
        Assert.Equal(script,s.Events!.Snapshot.EventId);Assert.Equal(message,s.Events.Snapshot.Dialogue!.MessageId);
        for(int tick=0;tick<300&&s.Events.IsActive;tick++)
        {
            if(s.Events.Snapshot.Dialogue is not null)Assert.True(EventProductCommands.Activate(s).Accepted);
            s.Tick(null);
        }
        Assert.False(s.Events.IsActive);Assert.False(s.Events.Snapshot.LastResult.StartsWith("EventFailed"),s.Events.Snapshot.LastResult);
        Assert.Equal(random,s.GameState.RandomState);Assert.Empty(s.GameState.Inventory.Snapshot());
        Assert.Equal(story==1?2:story,s.WorldSnapshot.Vars["VAR_LITTLEROOT_TOWN_STATE"]);
    }
}
