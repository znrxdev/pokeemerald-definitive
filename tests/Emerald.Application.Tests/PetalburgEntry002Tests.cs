using System.Text.Json;
using Emerald.Core;
using Emerald.MapImport;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class PetalburgEntry002Tests
{
    private static string Corpus(string name)=>Path.Combine(AppContext.BaseDirectory,"Petalburg002",name);
    private static WorldMap City=>ImportedWorldAdapter.Adapt(JsonSerializer.Deserialize<ImportedMap>(File.ReadAllText(Corpus("City.json")))!);
    private static EventContentCatalog Content()
    {
        var city=JsonSerializer.Deserialize<SourceEventBundle>(File.ReadAllText(Corpus("WorldEvents.json")),EventContentCatalog.JsonOptions)!;
        return new(city,movementEnabled:true,sourceObjectsEnabled:true,sceneServicesEnabled:true);
    }

    [Fact]
    public void Route102EdgeUsesSourceOffsetsAndInitialCityCallbackBeforeReturningControls()
    {
        var route=LegalNewGameTests.Content().Maps.Find("MAP_ROUTE102")!;
        var city=City;
        var scripts=JsonSerializer.Deserialize<SourceMapScriptDefinition[]>(File.ReadAllText(Corpus("CityLifecycle.json")))!;
        var owner=ApplicationGameState.Empty(7);
        var random=owner.RandomState;
        var session=new TraversalSession(new([route,city]),route.Id,0,6,Facing.Left,
            eventContent:Content(),gameState:owner,mapScripts:scripts);
        for(int tick=0;tick<TraversalSession.WalkTicks;tick++)session.Tick(Facing.Left);
        for(int tick=0;tick<5;tick++)session.Tick(null);
        Assert.Equal((city.Id,29,16),(session.Snapshot.Map,(int)session.Snapshot.X,(int)session.Snapshot.Y));
        Assert.Equal("Ready",session.Lifecycle!.Phase);
        Assert.Equal("EventCompleted",session.Events!.Snapshot.LastResult);
        Assert.Contains("FLAG_VISITED_PETALBURG_CITY",session.WorldSnapshot.Flags);
        var guide=Assert.Single(session.Actors,a=>a.LocalId=="LOCALID_GYM_BOY");
        Assert.Equal((5,11),((int)guide.X,(int)guide.Y));
        Assert.Equal(random,owner.RandomState);
        Assert.False(session.Lifecycle.InputLocked);
    }

    [Theory]
    [InlineData(0)][InlineData(1)][InlineData(2)][InlineData(3)]
    public void SourceGymGuideRunsItsEntireBranchAndReturnsControls(int row)
    {
        var city=City;
        var scripts=JsonSerializer.Deserialize<SourceMapScriptDefinition[]>(File.ReadAllText(Corpus("CityLifecycle.json")))!;
        var session=new TraversalSession(new([city]),city.Id,8,(ushort)(10+row),Facing.Left,
            eventContent:Content(),gameState:ApplicationGameState.Empty(7),mapScripts:scripts);
        for(int tick=0;tick<4;tick++)session.Tick(null);
        var events=session.Events!;
        Assert.True(events.RunMapCallback(city.Id,"PetalburgCity_EventScript_ShowGymToPlayer"+row).Accepted);
        int messages=0;
        for(int tick=0;tick<1800 && events.IsActive;tick++)
        {
            session.Tick(null);
            if(events.Snapshot.Dialogue is {} dialogue)
            {
                int pc=events.ProgramCounter;
                var phase=events.Snapshot.Phase;
                var result=events.Confirm(dialogue.ExecutionId,dialogue.Revision);
                if(phase=="SuspendedForMovement")
                {
                    Assert.False(result.Accepted);
                    Assert.Equal("SourceWaitOwnsInput",result.Reason);
                    Assert.Equal(pc,events.ProgramCounter);
                    Assert.Equal(dialogue,events.Snapshot.Dialogue);
                }
                else {Assert.True(result.Accepted,result.Reason+" pc="+events.ProgramCounter);messages++;}
            }
        }
        Assert.Equal("Completed",events.Snapshot.Phase);
        Assert.Equal("EventCompleted",events.Snapshot.LastResult);
        Assert.False(events.IsActive);
        Assert.True(messages>=3);
        Assert.Contains(events.Sounds!.Requests,cue=>cue.Identity=="SE_PIN");
        Assert.False(session.Lifecycle!.InputLocked);
        Assert.Equal(0,session.WorldSnapshot.Vars.GetValueOrDefault("VAR_PETALBURG_CITY_STATE"));
    }
}
