using System.Text.Json;
using Emerald.MapImport;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class PetalburgTravel002Tests
{
    [Fact]
    public void SourceApplyMovementKeepsTheUnfinishedActorScriptAndItsWaitToken()
    {
        var map=ImportedWorldAdapter.Adapt(Imported("City"));
        var world=new WorldState(map.Id,29,16,Facing.Left,new WorldMapCatalogue([map]));
        var objects=new NativeObjectRegistry();
        objects.EnterMap(map.Id,world,[new(map.Id,"ACTOR","OBJ_EVENT_GFX_BOY_2",28,16,Facing.Left,
            "MOVEMENT_TYPE_FACE_LEFT","","","test/independent-movement","")]);
        var scheduler=new NativeMovementScheduler(world,objects);
        var first=new TimedMovementProgram("First","test/independent-movement",new('a',64),
            [new("walk_in_place_faster_left",Facing.Left,true,SourceMovementKind.InPlace,4)]);
        var second=new TimedMovementProgram("Second","test/independent-movement",new('a',64),
            [new("walk_in_place_faster_right",Facing.Right,true,SourceMovementKind.InPlace,4)]);
        var original=scheduler.ApplyScriptedProgram("owner","ACTOR",first);
        Assert.Equal(original.Token,scheduler.ApplyScriptedProgram("owner","ACTOR",second).Token);
        Assert.Throws<InvalidOperationException>(()=>scheduler.ApplyScriptedProgram("other-owner","ACTOR",second));
        Assert.Throws<InvalidOperationException>(()=>scheduler.ApplyProgram("owner","ACTOR",second));
        for(int tick=1;tick<=4;tick++)scheduler.AdvanceClock("owner",tick);
        Assert.True(scheduler.IsComplete("owner",original.Token));
        Assert.Equal(Facing.Left,objects.Find("ACTOR")!.Facing);
        Assert.Single(scheduler.Signals,s=>s.Kind=="ProgramAlreadyActive");
        Assert.DoesNotContain(scheduler.Signals,s=>s.Kind=="StepStarted"&&s.Command=="walk_in_place_faster_right");
        Assert.NotEqual(original.Token,scheduler.ApplyScriptedProgram("owner","ACTOR",second).Token);
    }

    private static ImportedMap Imported(string name) => JsonSerializer.Deserialize<ImportedMap>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Petalburg002", name + ".json")))!;

    [Fact]
    public void ScriptWarpToNormansDoorUsesTheSourceExitAndRevalidatesTheDoorCell()
    {
        var gym = ImportedWorldAdapter.Adapt(Imported("Gym"));
        var city = ImportedWorldAdapter.Adapt(Imported("City"));
        var maps = new WorldMapCatalogue([gym, city]);
        var world = new WorldState(gym.Id, 4, 107, Facing.Down, maps);
        var resolution = WorldWarpResolver.ResolveScripted(maps, world.Position, city.Id, 15, 8);
        Assert.True(resolution.Accepted, resolution.Reason);
        var warp = resolution.Warp!;
        Assert.Equal(new MapPosition(city.Id, 15, 8), warp.WarpPosition);
        Assert.Equal(new MapPosition(city.Id, 15, 9), warp.ArrivalPosition);
        Assert.Equal(3, warp.Elevation);
        Assert.Equal("OriginalScriptDoorForcedStepDown", warp.SpawnPolicy);
        Assert.False(WorldWarpResolver.ResolveScripted(maps, world.Position, city.Id, 15, 8, allowDoorExit: false).Accepted);
        Assert.True(world.TryCommitWarp(warp, out string reason), reason);
        Assert.Equal(warp.ArrivalPosition, world.Position);
        Assert.False(world.TryCommitWarp(warp, out _));
    }

    [Fact]
    public void ScriptWarpRejectsAnOccupiedOrBlockedDoorExitBeforeCommitting()
    {
        var gym = ImportedWorldAdapter.Adapt(Imported("Gym"));
        var city = ImportedWorldAdapter.Adapt(Imported("City"));
        var maps = new WorldMapCatalogue([gym, city]);
        var world = new WorldState(gym.Id, 4, 107, Facing.Down, maps);
        var before = world.Position;
        var warp = WorldWarpResolver.ResolveScripted(maps, before, city.Id, 15, 8).Warp!;
        world.SetDynamicObjectPosition("city-occupant", city.Id, 15, 9);
        Assert.False(world.TryCommitWarp(warp, out string reason));
        Assert.Equal("ArrivalObjectBlocked", reason);
        Assert.Equal(before, world.Position);
        var blocked = city with
        {
            Cells = city.Cells.Select(cell => cell is { X: 15, Y: 9 } ? cell with { Collision = 1 } : cell).ToArray()
        };
        var result = WorldWarpResolver.ResolveScripted(new WorldMapCatalogue([gym, blocked]), before, city.Id, 15, 8);
        Assert.Equal("DoorExitBlocked:Terrain", result.Reason);
    }

    [Fact]
    public void GymAndTownAnimationTransfersKeepTheirNativeDestinationsAndPhases()
    {
        var gym = Imported("Gym");
        Assert.Equal((9, 112, 38), (gym.Width, gym.Height, gym.Header.GetProperty("warp_events").GetArrayLength()));
        var television = Assert.Single(gym.Animations);
        Assert.Equal("TilesetAnim_Building", television.Callback);
        Assert.Equal((496, 4), (television.DestinationTile, television.TileCount));
        Assert.Equal(Enumerable.Range(0, 32).Select(i => i * 8), television.Program!.Uploads.Select(upload => upload.Tick));
        Assert.Contains(television.Program.Uploads, upload => upload.Tick == 8 && upload.DestinationTile == 496 && upload.Frame == 1);
        var city = Imported("City");
        Assert.Empty(city.SourceGaps);
        Assert.Equal(5, city.Animations.Count(track => track.Program is not null));
        var water = Assert.Single(city.Animations, track => track.Name == "QueueAnimTiles_General_Water");
        Assert.Equal((432, 30), (water.DestinationTile, water.TileCount));
        Assert.Equal(Enumerable.Range(0, 16).Select(i => 1 + i * 16), water.Program!.Uploads.Select(upload => upload.Tick));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TimedMovementCanQualifyTheActorMapInBothSourceCompilers(bool controlFlow)
    {
        string root = Path.Combine(Path.GetTempPath(), "movement002", Guid.NewGuid().ToString("N"));
        string folder = Path.Combine(root, "data/maps/LittlerootTown");
        Directory.CreateDirectory(folder);
        string call = controlFlow ? " goto Move\n end\nMove::\n" : "";
        File.WriteAllText(Path.Combine(folder, "scripts.inc"),
            "Entry::\n" + call + " applymovement LOCALID_PLAYER, Moves, MAP_ROUTE102\n" +
            " waitmovement 0, MAP_ROUTE102\n delay 30\n end\nMoves:\n walk_down\n step_end\n");
        var program = NativeSourceScriptCompiler.Compile("Entry", root, timedMovements: true);
        Assert.True(program.IsSupported, string.Join(",", program.UnsupportedCommands));
        Assert.Contains(program.Operations, op => op.Code == EventOpCode.ApplyMovement && op.Target == "MAP_ROUTE102:PLAYER");
        Assert.Contains(program.Operations, op => op.Code == EventOpCode.WaitMovement && op.Target == "MAP_ROUTE102:LAST_MOVED");
        Assert.Contains(program.Operations, op => op.Code == EventOpCode.Delay && op.Value == 30);
    }
}
