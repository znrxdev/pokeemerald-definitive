using Emerald.Content;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class ConnectedNpcWalkTests
{
    private const string Home = "MAP_HOME";
    private const string Next = "MAP_NEXT";

    [Theory]
    [InlineData(9)]
    [InlineData(10)]
    [InlineData(11)]
    public void OldaleDepartureStopsBeforeTheBlockedRow(ushort x)
    {
        const string town = "MAP_OLDALE_TOWN";
        const string rival = "LOCALID_OLDALE_RIVAL";
        var maps = LegalNewGameTests.Content().Maps;
        var world = new WorldState(town, (ushort)(x - 1), 19, Facing.Right, maps);
        var registry = new NativeObjectRegistry();
        var actor = maps.Find(town)!.Objects.Single(o => o.LocalId == rival);
        registry.EnterMap(town, world, [new(town, rival, actor.GraphicsId, x, 19, Facing.Left,
            actor.MovementType, "0", "", "", actor.Flag)]);
        var scheduler = new NativeMovementScheduler(world, registry);
        var walk = NativeSourceMovementCompiler.DecodeTimed("walk_down");
        var program = new TimedMovementProgram("exit", "forge://departure", new('0', 64),
            Enumerable.Repeat(walk, 7).ToArray()) { ConnectedMap = "MAP_ROUTE101" };
        scheduler.ApplyProgram("test", rival, program);
        for (int tick = 1; tick <= 96; tick++) scheduler.AdvanceClock("test", tick);
        Assert.Equal(new MapFramePoint(town, x, 25), Assert.Single(scheduler.Poses).To);
        Assert.Equal(19, registry.Find(rival)!.Y);
        Assert.Contains("blocked", Assert.Throws<InvalidOperationException>(() => scheduler.AdvanceClock("test", 97)).Message);
        scheduler.CancelExecution("test");
    }

    private static MoveActorAction Walk(NativeFacing direction, int tiles) =>
        MoveActorAction.FromPath("guide", [new(direction, tiles)]) with { ConnectedMap = Next };

    private static TraversalSession Start(NativeFacing edge, NativeAction[] actions, string? obstruction = null,
        bool withHiddenActor = false)
    {
        var neighbor = new NativeMap(Next, Next, 5, 5, "garden", new(0, 0), new NativeTerrain[25], []);
        var home = neighbor with
        {
            Id = Home, Terrain = new NativeTerrain[25],
            Connections = [new(edge, Next, 1)],
            Actors = [new("guide", new(2, 2), NativeFacing.Left, "guide", "visit")],
            Events = [new("visit", actions)]
        };
        if (withHiddenActor)
            home = home with
            {
                Actors = [.. home.Actors,
                    new NativeActor("staged", new(4, 4), NativeFacing.Right, "guide", "visit")
                        { VisibleWhen = new("actor-visible", true) }]
            };
        // Entrada por el norte. El desplazamiento de la conexión proyecta (2,-2) en (1,3).
        var tile = new NativePoint(1, 3);
        switch (obstruction)
        {
            case "Terrain": neighbor.Terrain[neighbor.Index(tile)] = NativeTerrain.Blocked; break;
            case "Elevation":
                neighbor = neighbor with { Elevations = Enumerable.Repeat((byte)3, 25).ToArray() };
                neighbor.Elevations[neighbor.Index(tile)] = 4;
                break;
            case "occupied":
            case "hidden":
                var resident = new NativeActor("other", tile, NativeFacing.Down, "guide", "idle");
                if (obstruction == "hidden") resident = resident with { VisibleWhen = new("appeared", true) };
                neighbor = neighbor with { Actors = [resident],
                    Events = [new("idle", [new WaitAction(1)])] };
                break;
            case "warp": neighbor = neighbor with { Warps = [new("exit", tile, Next, "exit")] }; break;
        }

        var project = new NativeProject(1, "crossing", "Crossing", [], [home, neighbor]);
        var content = NativeWorldAdapter.Adapt(project, new string('a', 64));
        bool horizontal = edge is NativeFacing.Left or NativeFacing.Right;
        var game = new TraversalSession(content.Maps, Home, horizontal ? (ushort)2 : (ushort)1,
            horizontal ? (ushort)3 : (ushort)2, horizontal ? Facing.Up : Facing.Right,
            eventContent: content.Events, gameState: ApplicationGameState.Empty(1));
        for (int i = 0; i < 8; i++) game.Tick(null);
        Assert.True(EventProductCommands.Activate(game).Accepted, game.Events!.Snapshot.LastResult);
        return game;
    }

    private static void Finish(TraversalSession game)
    {
        for (int tick = 0; tick < 200 && game.Events!.IsActive; tick++) game.Tick(null);
        Assert.False(game.Events!.IsActive, game.Events.Snapshot.LastResult);
        Assert.False(game.Events.Snapshot.InputLocked);
        Assert.Empty(game.Events.MovementPoses);
        Assert.Equal(Home, game.Snapshot.Map);
        Assert.Equal(0, game.Snapshot.Transitions);
    }

    [Theory]
    [InlineData(NativeFacing.Up, NativeFacing.Down, 2, -2)]
    [InlineData(NativeFacing.Down, NativeFacing.Up, 2, 6)]
    [InlineData(NativeFacing.Left, NativeFacing.Right, -2, 2)]
    [InlineData(NativeFacing.Right, NativeFacing.Left, 6, 2)]
    public void WalkIntoNeighborAndReturnInHomeFrame(NativeFacing edge, NativeFacing back, int x, int y)
    {
        var game = Start(edge, [Walk(edge, 4), new WaitAction(10), Walk(back, 4)]);
        for (int tick = 0; tick < 68; tick++) game.Tick(null);
        var pose = Assert.Single(game.Events!.MovementPoses);
        Assert.Equal(new MapFramePoint(Home, x, y), pose.To);
        Assert.True(game.Events.Snapshot.InputLocked);
        var actor = Assert.Single(game.Actors);
        Assert.InRange((int)actor.X, 0, 4);
        Assert.InRange((int)actor.Y, 0, 4);
        Finish(game);
        Assert.Equal(8, game.Events.MovementSignals.Count(s => s.Kind == "StepCompleted"));
        Assert.Contains(game.Actors, a => a.X == 2 && a.Y == 2);
    }

    [Theory]
    [InlineData("occupied")]
    [InlineData("warp")]
    [InlineData("Terrain")]
    [InlineData("Elevation")]
    public void InvalidNeighborTileRejectsWalkAndRestoresActor(string obstruction)
    {
        var game = Start(NativeFacing.Up, [Walk(NativeFacing.Up, 4), new SetFlagAction("done")], obstruction);
        Finish(game);
        Assert.Contains(obstruction, game.Events!.Snapshot.LastResult);
        Assert.Contains("tile 4", game.Events.Snapshot.LastResult);
        Assert.DoesNotContain(NativeWorldAdapter.FlagKey("done"), game.WorldSnapshot.Flags);
        Assert.Contains(game.Actors, a => a.X == 2 && a.Y == 2 && a.Facing == Facing.Left);
    }

    [Fact]
    public void HiddenNeighborDoesNotOccupyTheArrivalCell()
    {
        var game = Start(NativeFacing.Up, [Walk(NativeFacing.Up, 4), Walk(NativeFacing.Down, 4)], "hidden");
        Finish(game);
        Assert.Equal(8, game.Events!.MovementSignals.Count(s => s.Kind == "StepCompleted"));
    }

    [Fact]
    public void PlayerWatchesDepartureAndActorCanHideTemporarily()
    {
        var turn = MoveActorAction.FromPath("PLAYER", []) with
        {
            StartDelayTicks = 12, FinishFacing = NativeFacing.Down
        };
        var game = Start(NativeFacing.Down, [
            new ParallelMovementAction([Walk(NativeFacing.Down, 4), turn]),
            new SetActorVisibleAction("guide", false), new WaitAction(20)]);
        for (int tick = 0; tick < 10; tick++) game.Tick(Facing.Left);
        Assert.Equal(Facing.Right, game.Snapshot.Facing);
        for (int tick = 10; tick < 68; tick++) game.Tick(Facing.Left);
        Assert.Equal(Facing.Down, game.Snapshot.Facing);
        Assert.Equal((1, 2), ((int)game.Snapshot.X, (int)game.Snapshot.Y));
        Assert.True(game.Events!.Snapshot.InputLocked);
        Assert.Empty(game.Actors);
        Finish(game);
        var done = game.Events.MovementSignals.Where(s => s.Kind == "ProgramCompleted").ToArray();
        Assert.Equal("PLAYER", done[0].ObjectId);
        Assert.Equal(48, done[1].Tick - done[0].Tick);
        Assert.Contains(game.Actors, a => a.X == 2 && a.Y == 2);
    }

    [Fact]
    public void WrongBoundaryFailsBeforeReward()
    {
        var game = Start(NativeFacing.Down, [Walk(NativeFacing.Up, 4), new SetFlagAction("done")]);
        Finish(game);
        Assert.Contains("No connected cell", game.Events!.Snapshot.LastResult);
        Assert.DoesNotContain(NativeWorldAdapter.FlagKey("done"), game.WorldSnapshot.Flags);
    }

    [Fact]
    public void LeavingAnActorOutsideWithoutHidingOrReturningItFailsSafely()
    {
        var game = Start(NativeFacing.Up, [Walk(NativeFacing.Up, 4)]);
        Finish(game);
        Assert.Contains("outside the map", game.Events!.Snapshot.LastResult);
        Assert.Contains(game.Actors, a => a.X == 2 && a.Y == 2);
    }

    [Fact]
    public void StagedActorOccupiesNothingUntilRevealedAndThenUsesItsStagedPosition()
    {
        var game = Start(NativeFacing.Up, [
            new SetActorPositionAction("staged", new(3, 1), NativeFacing.Down), new WaitAction(10),
            new SetActorVisibleAction("staged", true), new WaitAction(15)
        ], withHiddenActor: true);
        for (int tick = 0; tick < 4; tick++) game.Tick(null);
        Assert.DoesNotContain(game.Actors, actor => actor.LocalId == "staged");
        Assert.DoesNotContain(game.Occupants, actor => actor.X == 3 && actor.Y == 1);
        for (int tick = 0; tick < 12; tick++) game.Tick(null);
        Assert.Contains(game.Actors, actor => actor.LocalId == "staged" && actor.X == 3 && actor.Y == 1 &&
            actor.Facing == Facing.Down);
        Assert.Contains(game.Occupants, actor => actor.X == 3 && actor.Y == 1);
        Finish(game);
        Assert.DoesNotContain(game.Actors, actor => actor.LocalId == "staged");
        Assert.DoesNotContain(game.Occupants, actor => actor.X == 3 && actor.Y == 1);
    }

    [Fact]
    public void StagedActorCanBeRevealedBeyondTheEdgeAndWalkIntoTheOriginMap()
    {
        var walkIn = MoveActorAction.FromPath("staged", [new(NativeFacing.Down, 3)]) with { ConnectedMap = Next };
        var game = Start(NativeFacing.Up, [
            new SetActorPositionAction("staged", new(2, -2), NativeFacing.Down) { ConnectedMap = Next },
            new SetActorVisibleAction("staged", true), new WaitAction(10), walkIn, new WaitAction(10),
            new SetFlagAction("done")
        ], withHiddenActor: true);
        for (int tick = 0; tick < 4; tick++) game.Tick(null);
        var pose = Assert.Single(game.Events!.MovementPoses);
        Assert.Equal("staged", pose.ObjectId);
        Assert.Equal(new MapFramePoint(Home, 2, -2), pose.To);
        Assert.Equal(Facing.Down, pose.Facing);
        Assert.DoesNotContain(game.Occupants, actor => actor.X == 4 && actor.Y == 4);
        for (int tick = 0; tick < 54; tick++) game.Tick(null);
        Assert.Contains(game.Actors, actor => actor.LocalId == "staged" && actor.X == 2 && actor.Y == 1);
        Finish(game);
        Assert.DoesNotContain(game.Actors, actor => actor.LocalId == "staged");
        Assert.Contains(NativeWorldAdapter.FlagKey("done"), game.WorldSnapshot.Flags);
    }

    [Theory]
    [InlineData(2, -8, Next, null)]
    [InlineData(-1, -1, Next, null)]
    [InlineData(2, -2, "MAP_WRONG", null)]
    [InlineData(2, -2, Next, "Terrain")]
    [InlineData(2, -2, Next, "warp")]
    [InlineData(2, -2, Next, "occupied")]
    public void UnsafeConnectedPlacementAbortsWithoutMovingActor(int x, int y, string neighbor, string? obstruction)
    {
        var game = Start(NativeFacing.Up, [
            new WaitAction(1),
            new SetActorPositionAction("guide", new(x, y), NativeFacing.Down) { ConnectedMap = neighbor },
            new SetFlagAction("done")
        ], obstruction);
        Finish(game);
        Assert.Contains("Unsafe connected placement", game.Events!.Snapshot.LastResult);
        Assert.DoesNotContain(NativeWorldAdapter.FlagKey("done"), game.WorldSnapshot.Flags);
        Assert.Contains(game.Actors, actor => actor.LocalId == "guide" && actor.X == 2 && actor.Y == 2 &&
            actor.Facing == Facing.Left);
    }

    [Fact]
    public void RevealChecksWhetherAStagedTileBecameOccupied()
    {
        var game = Start(NativeFacing.Up, [
            new SetActorPositionAction("staged", new(3, 1)), new WaitAction(1),
            new SetActorPositionAction("PLAYER", new(3, 1)),
            new SetActorVisibleAction("staged", true), new SetFlagAction("done")
        ], withHiddenActor: true);
        Finish(game);
        Assert.Contains("Unsafe placement", game.Events!.Snapshot.LastResult);
        Assert.DoesNotContain(game.Actors, actor => actor.LocalId == "staged");
        Assert.DoesNotContain(NativeWorldAdapter.FlagKey("done"), game.WorldSnapshot.Flags);
        Assert.Equal(new MapPosition(Home, 1, 2), game.WorldSnapshot.Position);
    }

    [Fact]
    public void CancellationBeforeRevealingDiscardsTheStagedPosition()
    {
        var stage = new SetActorPositionAction("staged", new(3, 1), NativeFacing.Down);
        var game = Start(NativeFacing.Up, [
            new IfFlagAction("try-again", true, [new SetActorVisibleAction("staged", true), new WaitAction(20)],
                [stage, new SetFlagAction("try-again"), new WaitAction(30)])
        ], withHiddenActor: true);
        for (int tick = 0; tick < 4; tick++) game.Tick(null);
        Assert.True(game.Events!.DiagnosticAbort(game.Events.Snapshot.ExecutionId!).Accepted);
        Finish(game);
        Assert.True(EventProductCommands.Activate(game).Accepted, game.Events.Snapshot.LastResult);
        for (int tick = 0; tick < 4; tick++) game.Tick(null);
        Assert.Contains(game.Actors, actor => actor.LocalId == "staged" && actor.X == 4 && actor.Y == 4 &&
            actor.Facing == Facing.Right);
        Finish(game);
    }

    [Fact]
    public void CancellingOffMapRestoresActor()
    {
        var game = Start(NativeFacing.Up, [Walk(NativeFacing.Up, 4), new WaitAction(10)]);
        for (int tick = 0; tick < 52; tick++) game.Tick(null);
        Assert.True(game.Events!.DiagnosticAbort(game.Events.Snapshot.ExecutionId!).Accepted);
        Finish(game);
        Assert.Contains(game.Actors, a => a.X == 2 && a.Y == 2 && a.Facing == Facing.Left);
    }
}
