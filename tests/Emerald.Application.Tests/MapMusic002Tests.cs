using System.Text.Json;
using Emerald.Core;
using Emerald.MapImport;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class MapMusic002Tests
{
    private static WorldMap Map(string file)=>ImportedWorldAdapter.Adapt(JsonSerializer.Deserialize<ImportedMap>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Petalburg002",file)))!);
    private static EventContentCatalog Content(params DataDrivenEventOperation[] ops)
    {
        var p=new DataDrivenEventProgram(1,"MusicBoundary","test/music","test/music",1,new('a',64),[],ops);
        return new(new(1,[new(p.Label,p,null)],[],new('b',64)),sceneServicesEnabled:true);
    }
    [Fact]
    public void FadeDefaultUsesMapHeaderRatherThanTheTemporarySavedEscortMusic()
    {
        var city=Map("City.json");
        var session=new TraversalSession(new([city]),city.Id,15,9,eventContent:Content(
            new(EventOpCode.SaveBgm,"MUS_FOLLOW_ME"),new(EventOpCode.FadeDefaultBgm),new(EventOpCode.End)),
            gameState:ApplicationGameState.Empty(41));
        var rng=session.GameState.RandomState;
        Assert.True(session.Events!.RunMapCallback(city.Id,"MusicBoundary").Accepted);
        Assert.Equal("MUS_FOLLOW_ME",session.SourceMapMusic005);
        var cue=Assert.Single(session.Events.Sounds!.Requests);
        Assert.Equal(("BGM_FADE_TO_DEFAULT","MUS_PETALBURG"),(cue.Kind,cue.Identity));
        Assert.Equal(rng,session.GameState.RandomState);
    }
    [Fact]
    public void MapTransitionClearsSavedMusicBeforeApplyingTheNewMapContract()
    {
        var city=Map("City.json");var gym=Map("Gym.json");
        var session=new TraversalSession(new([city,gym]),city.Id,15,9,Facing.Up,
            eventContent:Content(new(EventOpCode.SaveBgm,"MUS_FOLLOW_ME"),new(EventOpCode.End)),
            startup:new(0,["FLAG_HIDE_PETALBURG_GYM_WALLY"],"music-component",[]),
            gameState:ApplicationGameState.Empty(41),warpResources:_=>WarpResourceStatus.Available,
            doors:LegalNewGameTests.Content().Doors);
        Assert.True(session.Events!.RunMapCallback(city.Id,"MusicBoundary").Accepted);
        Assert.Equal("MUS_FOLLOW_ME",session.SourceMapMusic005);
        session.Tick(null);
        for(int tick=0;tick<160&&session.Snapshot.Map==city.Id;tick++)session.Tick(Facing.Up);
        Assert.True(session.Snapshot.Map==gym.Id,JsonSerializer.Serialize(new{session.Snapshot,Warp=session.WarpSnapshot,Events=session.Events.Snapshot.LastResult}));
        Assert.Equal("MUS_GYM",session.SourceMapMusic005);
    }
}
