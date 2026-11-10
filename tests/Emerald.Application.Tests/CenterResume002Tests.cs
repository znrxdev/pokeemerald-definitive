using System.Text.Json;
using Emerald.Core;
using Emerald.MapImport;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class CenterResume002Tests
{
    [Theory]
    [InlineData(false)][InlineData(true)]
    public void EntryRunsSourceTransitionThenResumeOnceWithoutRngOrWirelessTasks(bool petalburg)
    {
        var original=LegalNewGameTests.Content();
        string folder=Path.Combine(AppContext.BaseDirectory,"Petalburg002");
        var cityCenter=ImportedWorldAdapter.Adapt(JsonSerializer.Deserialize<ImportedMap>(File.ReadAllText(Path.Combine(folder,"Center.json")))!);
        var map=petalburg?cityCenter:original.Maps.Find("MAP_OLDALE_TOWN_POKEMON_CENTER_1F")!;
        var extra=JsonSerializer.Deserialize<SourceEventBundle>(File.ReadAllText(Path.Combine(folder,"CenterEvents.json")),EventContentCatalog.JsonOptions)!;
        var resume=JsonSerializer.Deserialize<SourceEventBundle>(File.ReadAllText(Path.Combine(LegalNewGameTests.Root,"Events/center-resume-002.json")),EventContentCatalog.JsonOptions)!;
        var old=JsonSerializer.Deserialize<SourceEventBundle>(File.ReadAllText(Path.Combine(LegalNewGameTests.Root,"Events/oldale-healing-005.json")),EventContentCatalog.JsonOptions)!;
        var content=new EventContentCatalog(new(1,old.Events.Concat(extra.Events).Concat(resume.Events)
            .GroupBy(e=>e.Id).Select(g=>g.Last()).ToArray(),old.Dialogues.Concat(extra.Dialogues).GroupBy(d=>d.Id).Select(g=>g.Last()).ToArray(),old.MacroSourceSha256),
            movementEnabled:true,sourceObjectsEnabled:true,sceneServicesEnabled:true);
        string transition=(petalburg?"PetalburgCity":"OldaleTown")+"_PokemonCenter_1F_OnTransition";
        var scripts=new SourceMapScriptDefinition(map.Id,"source",new('a',64),
            [new("MAP_SCRIPT_ON_TRANSITION",transition),new("MAP_SCRIPT_ON_RESUME","CableClub_OnResume")],[]);
        var owner=ApplicationGameState.Empty(7);var random=owner.RandomState;
        var session=new TraversalSession(new([map]),map.Id,7,4,Facing.Up,eventContent:content,gameState:owner,mapScripts:[scripts]);
        for(int tick=0;tick<12;tick++)session.Tick(null);
        Assert.Equal("Ready",session.Lifecycle!.Phase);
        Assert.Equal("EventCompleted",session.Events!.Snapshot.LastResult);
        Assert.Equal("CableClub_OnResume",session.Events.Snapshot.EventId);
        Assert.Equal(new[]{EventOpCode.Special,EventOpCode.End},session.Events.Snapshot.Trace.Select(t=>t.Code));
        Assert.Equal(2,session.Events.Signals.Count(s=>s.Kind=="EventCompleted"));
        Assert.Equal(random,owner.RandomState);
        Assert.Equal(petalburg?"HEAL_LOCATION_PETALBURG_CITY":"HEAL_LOCATION_OLDALE_TOWN",session.Respawn);
        Assert.False(session.Events.IsActive);
    }

    [Fact]
    public void NonPortableOrChangedSourceResumeConfigurationIsNotSilentlyAccepted()
    {
        string root=Path.Combine(Path.GetTempPath(),"center-resume002",Guid.NewGuid().ToString("N"));
        foreach(string path in new[]{"data/maps/LittlerootTown","data/scripts","src","include/config"})Directory.CreateDirectory(Path.Combine(root,path));
        File.WriteAllText(Path.Combine(root,"data/maps/LittlerootTown/scripts.inc"),"Dummy::\n end\n");
        File.WriteAllText(Path.Combine(root,"data/scripts/cable_club.inc"),"CableClub_OnResume:\n special InitUnionRoom\n.if OW_FLAG_MOVE_UNION_ROOM_CHECK != 0\n return\n.else\n end\n.endif\n");
        string config=Path.Combine(root,"include/config/overworld.h"),link=Path.Combine(root,"src/link.c");
        File.WriteAllText(config,"#define OW_FLAG_MOVE_UNION_ROOM_CHECK 0\n");
        File.WriteAllText(link,"bool32 ShouldCheckForUnionRoom(void)\n{\n#ifdef PORTABLE\n return FALSE;\n#endif\n return TRUE;\n}\n");
        Assert.True(NativeSourceControlFlowCompiler.Compile("CableClub_OnResume",root).IsSupported);
        File.WriteAllText(config,"#define OW_FLAG_MOVE_UNION_ROOM_CHECK 1\n");
        Assert.Throws<NotSupportedException>(()=>NativeSourceControlFlowCompiler.Compile("CableClub_OnResume",root));
        File.WriteAllText(config,"#define OW_FLAG_MOVE_UNION_ROOM_CHECK 0\n");
        File.WriteAllText(link,"bool32 ShouldCheckForUnionRoom(void){return TRUE;}\n");
        Assert.Throws<NotSupportedException>(()=>NativeSourceControlFlowCompiler.Compile("CableClub_OnResume",root));
    }
}
