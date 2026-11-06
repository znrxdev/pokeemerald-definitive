using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class RunningMovement002Tests
{
    private static TraversalSession Create(bool unlocked, int behavior = 0, bool wall = false)
    {
        var start = new WorldMap("MAP_FIRST", "First", 2, 1,
            [new(0, 0, 0x3000, 0, 0, 3, behavior, (ushort)behavior),
             new(1, 0, (ushort)(wall ? 0x3400 : 0x3000), 0, (byte)(wall ? 1 : 0), 3, 0, 0)],
            [new("MAP_SECOND", Facing.Right, 0)], [], [], [], """{"allow_running":false}""", "{}", "{}");
        var destination = new WorldMap("MAP_SECOND", "Second", 2, 1,
            [new(0, 0, 0x3000, 0, 0, 3, 0, 0), new(1, 0, 0x3000, 0, 0, 3, 0, 0)],
            [new("MAP_FIRST", Facing.Left, 0)], [], [], [], "{}", "{}", "{}");
        return new(new([start, destination]), start.Id, 0, 0, Facing.Right,
            startup: new(0, unlocked ? ["FLAG_SYS_B_DASH"] : [], "independent running timing vector", []),
            gameState: ApplicationGameState.Empty(314159));
    }

    [Theory]
    [InlineData(false, true, 0, 16)]
    [InlineData(true, false, 0, 16)]
    [InlineData(true, true, 0x0A, 16)]
    [InlineData(true, true, 0, 8)]
    public void SourceButtonFlagAndTerrainSelectTheStepDuration(bool unlocked, bool held, int terrain, int ticks)
    {
        var session = Create(unlocked, terrain);
        var rng = session.GameState.RandomState;
        for (int i = 1; i < ticks; i++)
        {
            Assert.Equal(0, session.Tick(Facing.Right, held).CompletedSteps);
            Assert.NotNull(session.SaveBlockedReason);
        }
        var step = session.Tick(Facing.Right, held);
        Assert.Equal(ticks, step.DurationTicks);
        Assert.Equal(1, step.CompletedSteps);
        Assert.Single(session.Signals, signal => signal.Kind == "PositionEntered");
        Assert.Equal(rng, session.GameState.RandomState);
    }

    [Fact]
    public void HeldRunningContinuesAcrossAnOrdinaryMapConnection()
    {
        var session = Create(true);
        for (int i = 0; i < 24; i++) session.Tick(Facing.Right, true);
        Assert.Equal(("MAP_SECOND", 1, 0, 3, 1), (session.Snapshot.Map, session.Snapshot.X,
            session.Snapshot.Y, session.Snapshot.CompletedSteps, session.Snapshot.Transitions));
        Assert.Equal(new long[] { 8, 16, 24 },
            session.Signals.Where(signal => signal.Kind == "PositionEntered").Select(signal => signal.Tick));
        Assert.Single(session.Signals, signal => signal.Kind == "MapTransitioned");
    }

    [Fact]
    public void RunningCannotCrossAnObjectCollisionOrMoveInPlace()
    {
        var session = Create(true, wall: true);
        var rng = session.GameState.RandomState;
        for (int i = 0; i < 12; i++) session.Tick(Facing.Right, true);
        Assert.Equal(0, session.Snapshot.X);
        Assert.Equal(0, session.Snapshot.CompletedSteps);
        Assert.DoesNotContain(session.Signals, signal => signal.Kind == "PositionEntered");
        Assert.Equal(rng, session.GameState.RandomState);
    }

    [Theory]
    [InlineData("OBJ_EVENT_GFX_BRENDAN_NORMAL", Facing.Down, 12, 9, 13, false)]
    [InlineData("OBJ_EVENT_GFX_BRENDAN_NORMAL", Facing.Up, 14, 10, 15, false)]
    [InlineData("OBJ_EVENT_GFX_MAY_NORMAL", Facing.Left, 16, 11, 17, false)]
    [InlineData("OBJ_EVENT_GFX_MAY_NORMAL", Facing.Right, 16, 11, 17, true)]
    public void OriginalRunFramesAlternateAtTheNativeEightTickBoundary(string actorId, Facing facing,
        int first, int middle, int alternate, bool flipped)
    {
        var catalog = new SourceActorCatalog(File.ReadAllText(Path.Combine(LegalNewGameTests.Root, "actor-catalog.json")));
        var actor = catalog.Find(actorId)!;
        var clock = new SourceActorAnimationClock();
        var frames = Enumerable.Range(0, 17)
            .Select(tick => SourceActorCatalog.Pose(actor, facing, true,
                clock.Sample(tick, facing, true, running: true), running: true)).ToArray();
        Assert.Equal(new[] { first, first, first, first, first, middle, middle, middle,
            alternate, alternate, alternate, alternate, alternate, middle, middle, middle, first },
            frames.Select(frame => frame.Frame));
        Assert.All(frames, frame => Assert.Equal(flipped, frame.FlipH));
    }
}
