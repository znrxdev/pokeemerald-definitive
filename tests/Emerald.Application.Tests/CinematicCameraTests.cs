using Emerald.Content;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class CinematicCameraTests
{
    private const string Map = "MAP_INSIDE_OF_TRUCK";

    private static (WorldState World, NativeObjectRegistry Objects, WorldEventSession Events)
        Create(params EventOperation[] actions)
    {
        var program = new UnifiedSourceProgram("Entry", "linear-event", "test/camera", 1, new('a', 64),
            [new(EventOpCode.LockAll), .. actions, new(EventOpCode.ReleaseAll), new(EventOpCode.End)], []);
        var catalogue = new EventContentCatalog(new(1,
            [new("Entry", DataDrivenEventProgramCodec.FromCompiled(program), null)], [], new('a', 64)),
            movementEnabled: true);
        var world = new WorldState(Map, 2, 2, Facing.Down, LegalNewGameTests.Content().Maps);
        var objects = new NativeObjectRegistry();
        objects.EnterMap(Map, world, [new(Map, "guide", "guide", 2, 1, Facing.Down,
            "MOVEMENT_TYPE_FACE_DOWN", "Entry", "", "test/camera", "0")]);
        return (world, objects, new(world, objects, catalogue));
    }

    [Fact]
    public void PanWaitsForSimulationTicksAndKeepsWorldCoordinates()
    {
        var (world, _, events) = Create(new(EventOpCode.CameraMove, "4", 4, Value2: 2),
            new(EventOpCode.Delay, Value: 2), new(EventOpCode.CameraRestore),
            new(EventOpCode.Delay, Value: 1));
        events.Tick(10, null);
        Assert.True(events.RunMapCallback(Map, "Entry").Accepted);
        Assert.Equal("SuspendedForCamera", events.Snapshot.Phase);
        Assert.Equal(new CinematicCameraPoint(Map, 2, 2), events.CameraPoint());
        events.Tick(11, Facing.Right);
        Assert.Equal(new CinematicCameraPoint(Map, 2.75f, 2), events.CameraPoint(.5f));
        events.Tick(12, Facing.Right);
        events.Tick(13, Facing.Right);
        Assert.Equal("SuspendedForCamera", events.Snapshot.Phase);
        events.Tick(14, null);
        Assert.Equal("SuspendedForDelay", events.Snapshot.Phase);
        Assert.Equal(new CinematicCameraPoint(Map, 4, 2), events.CameraPoint());
        events.Tick(15, null);
        Assert.Equal(new CinematicCameraPoint(Map, 4, 2), events.CameraPoint());
        events.Tick(16, null);
        Assert.Null(events.CameraPoint());
        Assert.True(events.IsActive);
        events.Tick(17, null);
        Assert.False(events.IsActive);
        Assert.False(events.Snapshot.InputLocked);
        Assert.Equal(new MapPosition(Map, 2, 2), world.Position);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FocusHoldsOrTracksOneActorAndDropsAShotWhenThatActorLeaves(bool follow)
    {
        var (world, objects, events) = Create(new(EventOpCode.CameraFocus, Target: "guide", Value2: follow ? 1 : 0),
            new(EventOpCode.Delay, Value: 5));
        Assert.True(events.RunMapCallback(Map, "Entry").Accepted);
        Assert.Equal(new CinematicCameraPoint(Map, 2, 1), events.CameraPoint());
        objects.Find("guide")!.SetPosition(3, 1);
        events.Tick(1, null);
        Assert.Equal(new CinematicCameraPoint(Map, follow ? 3 : 2, 1), events.CameraPoint());
        Assert.True(objects.RemoveObject(world, "guide"));
        Assert.True(objects.AddObject(world, "guide"));
        Assert.Null(events.CameraPoint());
        Assert.True(events.IsActive);
        Assert.True(events.DiagnosticAbort(events.Snapshot.ExecutionId!).Accepted);
        Assert.Null(events.CameraPoint());
        Assert.False(events.Snapshot.InputLocked);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CompletionAndCancellationReleaseAnActiveShot(bool abort)
    {
        var (_, _, events) = Create(new(EventOpCode.CameraMove, "0", 1, Value2: 1),
            new(EventOpCode.Delay, Value: 1));
        Assert.True(events.RunMapCallback(Map, "Entry").Accepted);
        Assert.NotNull(events.CameraPoint());
        if (abort)
            Assert.True(events.DiagnosticAbort(events.Snapshot.ExecutionId!).Accepted);
        else
            events.Tick(1, null);
        Assert.False(events.IsActive);
        Assert.Null(events.CameraPoint());
    }

    [Fact]
    public void AnUnavailableDestinationRecoversInputAndRestoresTheCamera()
    {
        var (_, _, events) = Create(new(EventOpCode.CameraMove, "0", 1, Value2: 1),
            new(EventOpCode.CameraMove, "0", -1, Value2: -1));
        var result = events.RunMapCallback(Map, "Entry");
        Assert.False(result.Accepted);
        Assert.Contains("outside the available map", result.Reason);
        Assert.Null(events.CameraPoint());
        Assert.False(events.Snapshot.InputLocked);
    }

    [Fact]
    public void AuthoredPanCanFrameAConnectedStripWithoutChangingTheActiveMap()
    {
        const string home = "MAP_HOME", neighbor = "MAP_NEIGHBOR";
        var next = new NativeMap(neighbor, "Neighbor", 5, 5, "garden", new(0, 0),
            new NativeTerrain[25], []);
        var start = next with
        {
            Id = home, Terrain = new NativeTerrain[25],
            Connections = [new(NativeFacing.Up, neighbor, 1)],
            Actors = [new("guide", new(2, 2), NativeFacing.Down, "guide", "scene")],
            Events = [new("scene", [new CameraMoveAction(new(2, -2), 3) { ConnectedMap = neighbor, SubjectGraphics = "OBJ_EVENT_GFX_TRUCK" },
                new WaitAction(2)])]
        };
        var project = new NativeProject(1, "camera", "Camera", [], [start, next]);
        var content = NativeWorldAdapter.Adapt(
            NativeContentFiles.Parse<NativeProject>(NativeContentFiles.Encode(project)), new string('a', 64));
        var game = new TraversalSession(content.Maps, home, 2, 3, Facing.Up,
            eventContent: content.Events, gameState: ApplicationGameState.Empty(1));
        for (int tick = 0; tick < 8; tick++)
            game.Tick(null);
        Assert.True(EventProductCommands.Activate(game).Accepted, game.Events!.Snapshot.LastResult);
        for (int tick = 0; tick < 3; tick++)
            game.Tick(null);
        Assert.Equal(new CinematicCameraPoint(home, 2, -2)
        {
            SubjectGraphics = "OBJ_EVENT_GFX_TRUCK", SubjectFacing = Facing.Up
        }, game.Events.CameraPoint());
        Assert.Equal(new MapPosition(home, 2, 3), game.WorldSnapshot.Position);
        Assert.Equal(0, game.Snapshot.Transitions);
        game.Tick(null);
        game.Tick(null);
        Assert.Null(game.Events.CameraPoint());
    }

    [Theory]
    [InlineData("MAP_HARBOR", 8, 9, true)]
    [InlineData("MAP_CHANNEL", 8, 9, false)]
    [InlineData("MAP_HARBOR", 11, 9, false)]
    public void CameraCanTurnAcrossTwoConnectionsOnlyInsideTheNamedMap(string destination, int x, int y, bool valid)
    {
        const string home = "MAP_HOME", channel = "MAP_CHANNEL", harbor = "MAP_HARBOR";
        var last = new NativeMap(harbor, "Harbor", 5, 5, "garden", new(0, 0),
            new NativeTerrain[25], [new("base", false, Enumerable.Repeat("guide", 25).ToArray())]);
        var middle = last with { Id = channel, Connections = [new(NativeFacing.Right, harbor, 1, true)] };
        var start = last with
        {
            Id = home, Connections = [new(NativeFacing.Down, channel, 1, true)],
            Actors = [new("guide", new(2, 2), NativeFacing.Down, "guide", "scene")],
            Events = [new("scene", [new CameraMoveAction(new(x, y), 3) { ConnectedMap = destination },
                new WaitAction(2)])]
        };
        var project = new NativeProject(1, "camera", "Camera",
            [new("garden", "garden.png", "Test fixture", [new("guide", 0, 0)])], [last, middle, start]);
        var errors = NativeContentValidation.Validate(project, _ => ForgePng.Write(new(16, 16, new byte[1024])));
        if (valid) Assert.Empty(errors);
        else Assert.Contains(errors, e => e.Code == "camera-move");

        var content = NativeWorldAdapter.Adapt(project, new string('a', 64));
        var game = new TraversalSession(content.Maps, home, 2, 3, Facing.Up,
            eventContent: content.Events, gameState: ApplicationGameState.Empty(1));
        for (int tick = 0; tick < 8; tick++) game.Tick(null);
        Assert.Equal(valid, EventProductCommands.Activate(game).Accepted);
        if (valid)
        {
            for (int tick = 0; tick < 3; tick++) game.Tick(null);
            Assert.Equal(new CinematicCameraPoint(home, x, y), game.Events!.CameraPoint());
            game.Tick(null);
            game.Tick(null);
        }
        Assert.Null(game.Events!.CameraPoint());
        Assert.False(game.Events.Snapshot.InputLocked);
        Assert.Equal(new MapPosition(home, 2, 3), game.WorldSnapshot.Position);
    }
}
