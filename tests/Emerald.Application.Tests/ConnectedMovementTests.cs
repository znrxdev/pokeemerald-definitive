using System.Text.Json;
using Emerald.Core;
using Emerald.MapImport;
using Emerald.World;
using Xunit;
using MapPosition=Emerald.World.MapPosition;

namespace Emerald.Application.Tests;

public sealed class ConnectedMovementTests
{
    private const string City="MAP_PETALBURG_CITY",Route="MAP_ROUTE102",Wally="LOCALID_PETALBURG_WALLY";
    private const string SourceHash="4CD8F6263FB17D7577A8B56FE9ABAB7EB615002534C33A047C73BB140F75902F";
    private static WorldMap Map(string name)=>ImportedWorldAdapter.Adapt(JsonSerializer.Deserialize<ImportedMap>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Petalburg002",name+".json")))!);
    private static TimedMovementProgram Program(string name,IEnumerable<string> commands)=>new(name,
        "data/maps/PetalburgCity/scripts.inc",SourceHash,commands.Select(NativeSourceMovementCompiler.DecodeTimed).ToArray());
    // Source lines 146/181: inputs are transcribed commands, not computed expectations.
    private static TimedMovementProgram PlayerProgram()=>Program("PetalburgCity_Movement_WallyTutorialPlayer",
        new[]{"delay_8"}.Concat(Enumerable.Repeat("walk_down",8)).Concat(Enumerable.Repeat("walk_right",20))
            .Concat(["walk_up","walk_up","walk_in_place_faster_right"]));
    private static TimedMovementProgram WallyProgram()=>Program("PetalburgCity_Movement_WallyTutorialWally",
        new[]{"delay_8"}.Concat(Enumerable.Repeat("walk_down",7)).Concat(Enumerable.Repeat("walk_right",20))
            .Concat(["walk_up","walk_up","walk_right","delay_16","walk_in_place_faster_up","delay_16","delay_16","walk_in_place_faster_right"]));
    private static DataDrivenEventOperation Apply(string actor,TimedMovementProgram movement)=>
        new(EventOpCode.ApplyMovement,movement.Label,Target:actor,Argument2:JsonSerializer.Serialize(movement));
    private static TraversalSession Session(bool ready=true,bool collision=false,string qualified=City)
    {
        var city=Map("City");var route=LegalNewGameTests.Content().Maps.Find(Route)!;
        if(collision)route=route with{Objects=route.Objects.Append(city.Objects.Single(o=>o.LocalId==Wally) with{X=12,Y=7}).ToArray()};
        var ops=new DataDrivenEventOperation[]{new(EventOpCode.LockAll),
            Apply(Wally,WallyProgram()),Apply("PLAYER",PlayerProgram()),new(EventOpCode.WaitMovement,Target:"LAST_MOVED"),
            new(EventOpCode.SetVar,"VAR_PLAYER_ARRIVED",1),new(EventOpCode.WaitMovement,Target:qualified+":"+Wally),
            Apply(qualified+":"+Wally,Program("ScopedFace",["walk_in_place_faster_left"])),
            new(EventOpCode.WaitMovement,Target:qualified+":"+Wally),new(EventOpCode.SetVar,"VAR_ACTORS_ARRIVED",1),
            new(EventOpCode.ReleaseAll),new(EventOpCode.End)};
        var program=new DataDrivenEventProgram(1,"ConnectedTest","component-contract",
            "test/connected-source002",1,SourceHash,[],ops);
        var content=new EventContentCatalog(new(1,[new(program.Label,program,null)],[],new('a',64)),
            movementEnabled:true,sourceObjectsEnabled:true,sceneServicesEnabled:true);
        return new(new([city,route]),City,15,9,Facing.Down,eventContent:content,
            warpResources:_=>new(ready,"independent test resource gate"),gameState:ApplicationGameState.Empty(7));
    }

    [Fact]
    public void ConnectedWalkAnimatesTheGrassUnderBothActorsOnTheDestinationMap()
    {
        var session = Session();
        var grass = new GrassFieldEffect();
        Assert.True(session.Events!.RunMapCallback(City, "ConnectedTest").Accepted);
        var frames = new List<GrassFieldPose>();
        for (int tick = 0; tick < 550; tick++)
        {
            session.Tick(null);
            frames.AddRange(grass.Sample(session).Where(pose => pose.Position.Map == Route));
        }

        foreach (string actor in new[] { "PLAYER", City + ":" + Wally })
        {
            var patch = frames.Where(p => p.ActorId == actor && p.Position.Y == 5).ToArray();
            Assert.Contains(patch, p => p.Frame == 1);
            Assert.Contains(patch, p => p.Frame == 2);
            Assert.Contains(patch, p => p.AnimationEnded);
        }
    }

    [Fact]
    public void SourcePlayerAndNpcKeepTheirProgramsIdentityAndHomeFrameAcrossTheEdge()
    {
        var session=Session();var random=session.GameState.RandomState;
        var bag=JsonSerializer.Serialize(session.GameState.Inventory.Snapshot());
        Assert.True(session.Events!.RunMapCallback(City,"ConnectedTest").Accepted);
        string execution=session.Events.Snapshot.ExecutionId!;
        var initial=session.Events.MovementSignals.Where(s=>s.Kind=="ProgramRegistered").Select(s=>s.Token).ToArray();
        for(int tick=1;tick<=375;tick++)session.Tick(null);
        Assert.Equal((City,29,17),(session.Snapshot.Map,session.Snapshot.X,session.Snapshot.Y));
        session.Tick(null);
        Assert.Equal((Route,0,7),(session.Snapshot.Map,session.Snapshot.X,session.Snapshot.Y));
        Assert.Equal(execution,session.Events.Snapshot.ExecutionId);
        Assert.Equal(1,session.Snapshot.Transitions);
        var crossing=Assert.Single(session.Events.MovementPoses,p=>p.ObjectId=="PLAYER");
        Assert.Equal(new MapPosition(City,29,17),crossing.From);
        Assert.Equal(new MapPosition(City,30,17),crossing.To);
        Assert.Equal(16,crossing.ElapsedTicks);Assert.Equal(16,crossing.DurationTicks);
        Assert.Contains(City+":"+Wally,session.Events.RetainedConnectedActors);
        Assert.Equal(2,session.Events.MovementSignals.Count(s=>s.Kind=="ProgramRegistered"));
        Assert.NotNull(session.SaveBlockedReason);
        for(int tick=377;tick<=492;tick++)session.Tick(null);
        Assert.Equal((Route,5,5),(session.Snapshot.Map,session.Snapshot.X,session.Snapshot.Y));
        Assert.Equal(1,session.WorldSnapshot.Vars["VAR_PLAYER_ARRIVED"]);
        Assert.False(session.WorldSnapshot.Vars.ContainsKey("VAR_ACTORS_ARRIVED"));
        Assert.DoesNotContain(session.Events.MovementSignals,s=>s.Kind=="ProgramCompleted"&&s.ObjectId==Wally);
        for(int tick=493;tick<=548;tick++)session.Tick(null);
        Assert.Equal("Completed",session.Events.Snapshot.Phase);
        Assert.Equal("EventCompleted",session.Events.Snapshot.LastResult);
        var actor=Assert.Single(session.Actors,a=>a.LocalId==Wally);
        Assert.Equal((City,36,15,Facing.Left),(actor.Map,(int)actor.X,(int)actor.Y,actor.Facing));
        Assert.Equal(1,session.WorldSnapshot.Vars["VAR_ACTORS_ARRIVED"]);
        Assert.Equal(initial,session.Events.MovementSignals.Where(s=>s.Kind=="ProgramRegistered").Take(2).Select(s=>s.Token));
        Assert.Equal(30,session.Events.MovementSignals.Count(s=>s.Kind=="StepCompleted"&&s.ObjectId=="PLAYER"&&s.Command.StartsWith("walk_")&&!s.Command.Contains("in_place")));
        Assert.Equal(0,session.Snapshot.CompletedSteps); // no encounters, Repel or ordinary step callbacks
        Assert.Equal(random,session.GameState.RandomState);
        Assert.Equal(bag,JsonSerializer.Serialize(session.GameState.Inventory.Snapshot()));
        Assert.Empty(session.Party.Slots.OfType<PartyPokemon>());
    }

    [Theory][InlineData(false)][InlineData(true)]
    public void FailedConnectedEntryKeepsThePlayerOnTheOriginalEdge(bool duplicateLocalId)
    {
        var session=Session(ready:duplicateLocalId,collision:duplicateLocalId);
        var random=session.GameState.RandomState;
        Assert.True(session.Events!.RunMapCallback(City,"ConnectedTest").Accepted);
        for(int tick=0;tick<376;tick++)session.Tick(null);
        Assert.StartsWith("EventFailed",session.Events.Snapshot.LastResult);
        Assert.Equal((City,29,17),(session.Snapshot.Map,session.Snapshot.X,session.Snapshot.Y));
        Assert.Equal(0,session.Snapshot.Transitions);
        Assert.Empty(session.Events.RetainedConnectedActors);
        Assert.Equal(random,session.GameState.RandomState);
    }

    [Fact]
    public void AQualifiedNeighborAliasCannotReplaceTheRetainedSourceIdentity()
    {
        var session=Session(qualified:Route);
        Assert.True(session.Events!.RunMapCallback(City,"ConnectedTest").Accepted);
        for(int tick=0;tick<548;tick++)session.Tick(null);
        Assert.StartsWith("EventFailed",session.Events.Snapshot.LastResult);
        Assert.DoesNotContain(session.Events.MovementSignals,s=>s.Command=="ScopedFace");
    }

    [Theory]
    [InlineData(City,30,17,Route,0,7)]
    [InlineData(Route,-1,7,City,29,17)]
    [InlineData("MAP_OLDALE_TOWN",10,20,"MAP_ROUTE101",10,0)]
    [InlineData("MAP_ROUTE101",10,-1,"MAP_OLDALE_TOWN",10,19)]
    public void SignedBoundaryCoordinatesRoundTripWithoutUnsignedWrap(string frame,int x,int y,string target,int tx,int ty)
    {
        var maps=new WorldMapCatalogue(LegalNewGameTests.Content().Maps.Maps.Append(Map("City")));
        var destination=WorldConnectionCoordinates.Resolve(maps,frame,x,y);
        Assert.Equal(new MapFramePoint(target,tx,ty),destination);
        Assert.Equal(new MapFramePoint(frame,x,y),WorldConnectionCoordinates.InFrame(maps,new(target,(ushort)tx,(ushort)ty),frame));
        Assert.Null(WorldConnectionCoordinates.Resolve(maps,frame,-1,-1));
    }
}
