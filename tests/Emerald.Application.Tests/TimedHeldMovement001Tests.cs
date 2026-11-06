using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class TimedHeldMovement001Tests
{
    private static (WorldState World,NativeMovementScheduler Scheduler) Harness(ushort x,ushort y,string id="MAP_OLDALE_TOWN")
    {
        var maps=LegalNewGameTests.Content().Maps;
        var world=new WorldState(id,x,y,Facing.Down,maps);var registry=new NativeObjectRegistry();var map=maps.Find(id)!;
        registry.EnterMap(id,world,map.Objects.Select(o=>new SourceObjectEvent(id,o.LocalId,o.GraphicsId,o.X,o.Y,Facing.Left,o.MovementType,"0","","",o.Flag)));
        return(world,new(world,registry));
    }
    private static TimedMovementProgram Program(string command)=>new("TEST_HELD","test/held",new('0',64),[NativeSourceMovementCompiler.DecodeTimed(command)]);
    [Fact]public void OrdinaryTimedMovementStillRejectsOccupiedDestination()
    {
        var h=Harness(8,8);var r=h.Scheduler.ApplyProgram("ordinary","PLAYER",Program("walk_down"));Assert.False(r.AllowScriptedOverlap);
        Assert.Contains(h.World.Maps.Find("MAP_OLDALE_TOWN")!.Objects,o=>o.X==8&&o.Y==9);
        Assert.Throws<InvalidOperationException>(()=>h.Scheduler.AdvanceClock("ordinary",1));Assert.Equal(new MapPosition("MAP_OLDALE_TOWN",8,8),h.World.Position);
    }
    [Fact]public void ExplicitSourceHeldProgramCanTraverseAnObjectWithoutWarpOrNormalMovementPermission()
    {
        var h=Harness(8,8);var r=h.Scheduler.ApplyScriptedProgram("source","PLAYER",Program("walk_down"));Assert.True(r.AllowScriptedOverlap);
        for(int i=1;i<=16;i++)h.Scheduler.AdvanceClock("source",i);
        Assert.Equal(new MapPosition("MAP_OLDALE_TOWN",8,9),h.World.Position);Assert.True(h.Scheduler.IsComplete("source",r.Token));
    }
    [Theory][InlineData(false)][InlineData(true)]public void BothCallersContinueToRejectTerrain(bool held)
    {
        var h=Harness(1,2,"MAP_LITTLEROOT_TOWN");if(held)h.Scheduler.ApplyScriptedProgram("test","PLAYER",Program("walk_up"));else h.Scheduler.ApplyProgram("test","PLAYER",Program("walk_up"));
        Assert.Throws<InvalidOperationException>(()=>h.Scheduler.AdvanceClock("test",1));Assert.Equal(new MapPosition("MAP_LITTLEROOT_TOWN",1,2),h.World.Position);
    }
    [Fact]public void SourceHeldMovementCannotCommitAnUnownedWarp()
    {
        var h=Harness(6,11,"MAP_LITTLEROOT_TOWN_PROFESSOR_BIRCHS_LAB");
        Assert.Contains(h.World.Maps.Find(h.World.CurrentMap)!.Warps,w=>w.X==6&&w.Y==12);
        h.Scheduler.ApplyScriptedProgram("source","PLAYER",Program("walk_down"));
        Assert.Throws<NotSupportedException>(()=>h.Scheduler.AdvanceClock("source",1));
        Assert.Equal(new MapPosition("MAP_LITTLEROOT_TOWN_PROFESSOR_BIRCHS_LAB",6,11),h.World.Position);
    }
    [Fact]public void SourceHeldMovementCannotCrossTheMapBoundary()
    {
        var h=Harness(0,10);h.Scheduler.ApplyScriptedProgram("source","PLAYER",Program("walk_left"));
        Assert.Throws<InvalidOperationException>(()=>h.Scheduler.AdvanceClock("source",1));
        Assert.Equal(new MapPosition("MAP_OLDALE_TOWN",0,10),h.World.Position);
    }
    [Fact]public void HeldRivalExitsIntoConnectedBorderWithoutChangingPlayerMapOrActorOwner()
    {
        var maps=LegalNewGameTests.Content().Maps;
        var world=new WorldState("MAP_OLDALE_TOWN",10,19,Facing.Right,maps);
        var registry=new NativeObjectRegistry();
        registry.EnterMap(world.CurrentMap,world,[new SourceObjectEvent(world.CurrentMap,"RIVAL","OBJ_EVENT_GFX_RIVAL_BRENDAN_NORMAL",11,18,Facing.Down,"MOVEMENT_TYPE_FACE_DOWN","0","","test","0")]);
        var scheduler=new NativeMovementScheduler(world,registry);
        var program=new TimedMovementProgram("OldaleTown_Movement_RivalExit","data/maps/OldaleTown/scripts.inc",new('0',64),
            Enumerable.Repeat(NativeSourceMovementCompiler.DecodeTimed("walk_down"),6).ToArray());
        var request=scheduler.ApplyScriptedProgram("source","RIVAL",program);
        for(int i=1;i<=96;i++)scheduler.AdvanceClock("source",i);
        Assert.True(scheduler.IsComplete("source",request.Token));
        Assert.Equal(new MapPosition("MAP_OLDALE_TOWN",11,24),registry.Find("RIVAL")!.Position);
        Assert.Equal(new MapPosition("MAP_OLDALE_TOWN",10,19),world.Position);
        Assert.Equal("MAP_OLDALE_TOWN",registry.CurrentMap);Assert.Equal(0,world.WarpCount);
        Assert.Equal(6,scheduler.Signals.Count(signal=>signal.Kind=="StepCompleted"));
    }
}
