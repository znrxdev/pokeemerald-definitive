using System.Text.Json;
using Emerald.Core;
using Emerald.MapImport;
using Emerald.World;
using Xunit;
using MapPosition=Emerald.World.MapPosition;

namespace Emerald.Application.Tests;

public sealed class ScottSource002Tests
{
    private const string City="MAP_PETALBURG_CITY",Scott="LOCALID_PETALBURG_SCOTT";
    private static TraversalSession Session(int row)
    {
        string path=Path.Combine(AppContext.BaseDirectory,"Petalburg002");
        var map=ImportedWorldAdapter.Adapt(JsonSerializer.Deserialize<ImportedMap>(File.ReadAllText(Path.Combine(path,"City.json")))!);
        var bundle=JsonSerializer.Deserialize<SourceEventBundle>(File.ReadAllText(Path.Combine(path,"WorldEvents.json")),EventContentCatalog.JsonOptions)!;
        var content=new EventContentCatalog(bundle,movementEnabled:true,sourceObjectsEnabled:true,sceneServicesEnabled:true);
        return new(new([map]),City,5,(ushort)row,Facing.Left,new Dictionary<string,int>{{"VAR_PETALBURG_CITY_STATE",3}},
            eventContent:content,gameState:ApplicationGameState.Empty(71),options:new(TextSpeed.Instant));
    }
    [Theory][InlineData(10,12,208)][InlineData(11,12,192)][InlineData(12,13,192)][InlineData(13,12,192)]
    public void FourOriginalScottBranchesFinishTheirSignedExitAndRemoveTheActor(int row,int endY,int exitTicks)
    {
        var session=Session(row);var random=session.GameState.RandomState;
        for(int i=0;i<16;i++)session.Tick(Facing.Left);
        Assert.True(session.Events!.IsActive);
        Assert.Equal("PetalburgCity_EventScript_Scott"+(row-10),session.Events.Snapshot.EventId);
        bool signedPose=false;
        for(int tick=0;tick<1400&&session.Events.IsActive;tick++)
        {
            var events=session.Events;
            if(events.Choice is {} choice)Assert.True(events.SelectChoice(choice.ExecutionId,choice.Revision).Accepted);
            else if(events.CanConfirmDialogue&&events.Snapshot.Dialogue is {} text)Assert.True(events.Confirm(text.ExecutionId,text.Revision).Accepted);
            session.Tick(null);
            foreach(var pose in events.MovementPoses.Where(p=>p.ObjectId==Scott&&p.To.X<0))
            {
                signedPose=true;Assert.InRange(pose.To.X,-7,-1);
                Assert.NotNull(session.SaveBlockedReason);
                Assert.Throws<NotSupportedException>(()=>pose.To.ToPersistentCoordinates());
                Assert.True(pose.From.X-pose.To.X is 0 or 1);
            }
        }
        Assert.Equal("EventCompleted",session.Events.Snapshot.LastResult);
        Assert.False(session.Events.IsActive);Assert.False(session.Events.Snapshot.InputLocked);
        Assert.True(signedPose);
        var registered=session.Events.MovementSignals.Single(s=>s.ObjectId==Scott&&s.Kind=="ProgramRegistered"&&s.Command=="PetalburgCity_Movement_ScottExit"+(row-10));
        var completed=session.Events.MovementSignals.Single(s=>s.Token==registered.Token&&s.Kind=="ProgramCompleted");
        Assert.Equal(new MapFramePoint002(City,-6,endY),completed.Position);
        Assert.Equal(exitTicks,completed.Tick-registered.Tick);
        Assert.Equal((City,4,row),(session.Snapshot.Map,session.Snapshot.X,session.Snapshot.Y));
        Assert.Equal(1,session.WorldSnapshot.Vars["VAR_SCOTT_STATE"]);
        Assert.Equal(1,session.WorldSnapshot.Vars["VAR_SCOTT_PETALBURG_ENCOUNTER"]);
        Assert.DoesNotContain(session.Actors,a=>a.LocalId==Scott);
        Assert.Equal(random,session.GameState.RandomState);
        session.Tick(null);
        Assert.True(session.TryCommand(Facing.Left));
    }
    [Fact]
    public void OrdinaryFramesKeepTheirJsonShapeAndSignedFramesNeverBecomeUnsignedPositions()
    {
        var original=new MapPosition(City,5,10);
        MapFramePoint002 frame=original;
        Assert.Equal(JsonSerializer.Serialize(original),JsonSerializer.Serialize(frame));
        Assert.Equal(original,frame.ToPersistentCoordinates());
        Assert.Throws<NotSupportedException>(()=>new MapFramePoint002(City,-1,10).ToPersistentCoordinates());
    }
    [Theory][InlineData(false,false,1,"cross-map")][InlineData(true,false,8,"padding")][InlineData(true,true,1,"player/map boundary")]
    public void SignedPaddingNeverPermitsUnlockedNpcsUnboundedExitsOrPlayerUnderflow(bool locked,bool player,int steps,string reason)
    {
        string path=Path.Combine(AppContext.BaseDirectory,"Petalburg002");
        var map=ImportedWorldAdapter.Adapt(JsonSerializer.Deserialize<ImportedMap>(File.ReadAllText(Path.Combine(path,"City.json")))!);
        string target=player?"PLAYER":Scott;
        var movement=new TimedMovementProgram("AdversarialExit","test/signed-exit",new('a',64),
            Enumerable.Repeat(NativeSourceMovementCompiler.DecodeTimed("walk_left"),steps).ToArray());
        var ops=new List<DataDrivenEventOperation>();
        if(locked)ops.Add(new(EventOpCode.LockAll));
        if(!player)
        {
            ops.Add(new(EventOpCode.AddObject,Target:Scott));
            ops.Add(new(EventOpCode.SetObjectPosition,Value:0,Target:Scott,Value2:12));
        }
        ops.Add(new(EventOpCode.ApplyMovement,movement.Label,Target:target,Argument2:JsonSerializer.Serialize(movement)));
        ops.Add(new(EventOpCode.WaitMovement,Target:target));
        ops.Add(new(EventOpCode.SetVar,"VAR_SHOULD_NOT_COMMIT",1));
        ops.Add(new(EventOpCode.End));
        var p=new DataDrivenEventProgram(1,"UnsafeExit","test","test/signed-exit",1,new('a',64),[],ops.ToArray());
        var content=new EventContentCatalog(new(1,[new(p.Label,p,null)],[],new('b',64)),movementEnabled:true,sourceObjectsEnabled:true,sceneServicesEnabled:true);
        var session=new TraversalSession(new([map]),City,0,12,Facing.Left,eventContent:content,gameState:ApplicationGameState.Empty(71));
        var before=session.GameState.RandomState;
        Assert.True(session.Events!.RunMapCallback(City,p.Label).Accepted);
        for(int tick=0;tick<180&&session.Events.IsActive;tick++)session.Tick(null);
        Assert.False(session.Events.IsActive);
        Assert.Contains(reason,session.Events.Snapshot.LastResult,StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0,session.WorldSnapshot.Vars.GetValueOrDefault("VAR_SHOULD_NOT_COMMIT"));
        Assert.Equal((City,0,12),(session.Snapshot.Map,session.Snapshot.X,session.Snapshot.Y));
        Assert.Equal(before,session.GameState.RandomState);
        Assert.False(session.Events.Snapshot.InputLocked);
    }
}
