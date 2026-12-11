using Emerald.Content;
using Emerald.World;
using Xunit;
using MapPosition = Emerald.World.MapPosition;

namespace Emerald.Application.Tests;

public sealed class ForgeNativeAmbientMovementTests
{
    private const string Map = "MAP_FORGE_AMBIENT";

    [Theory]
    [InlineData(NativeActorMovementKind.Stationary, 1, 0, "actor-movement-range")]
    [InlineData(NativeActorMovementKind.WanderAround, 0, 0, "actor-movement-range")]
    [InlineData(NativeActorMovementKind.WanderHorizontal, 0, 2, "actor-movement-range")]
    [InlineData(NativeActorMovementKind.WanderVertical, 2, 0, "actor-movement-range")]
    [InlineData(NativeActorMovementKind.WanderHorizontal, 16, 0, "actor-movement-range")]
    [InlineData(NativeActorMovementKind.WanderVertical, 0, -1, "actor-movement-range")]
    [InlineData(NativeActorMovementKind.WalkSequenceDownRightUpLeft, 1, 0, "actor-movement-range")]
    [InlineData((NativeActorMovementKind)255, 0, 0, "actor-movement-kind")]
    public void ValidationRejectsUnsupportedPatternsAndRanges(NativeActorMovementKind kind, int rangeX, int rangeY, string code)
    {
        var project = CreateProject(Actor("walker", 8, 4, new(kind, rangeX, rangeY)));
        Assert.Contains(NativeContentValidation.Validate(project, ReadArt), issue =>
            issue.Code == code && issue.Location.EndsWith("/movement", StringComparison.Ordinal));
    }

    [Fact]
    public void ActorMovementSurvivesTheNativeContractAndStaysOnItsDeclaredAxes()
    {
        var project = CreateProject(
            Actor("horizontal", 6, 2, new(NativeActorMovementKind.WanderHorizontal, 2, 1)),
            Actor("vertical", 9, 6, new(NativeActorMovementKind.WanderVertical, 1, 2)),
            Actor("lookout", 5, 6, new(NativeActorMovementKind.LookAround)),
            Actor("still", 6, 5));
        var session = Start(NativeContentFiles.Parse<NativeProject>(NativeContentFiles.Encode(project)));
        HashSet<ushort> horizontal = [], vertical = [];
        HashSet<Facing> headings = [];

        for (int tick = 0; tick < 2000; tick++)
        {
            session.Tick(null);
            Assert.Equal((ushort)2, Find(session, "horizontal").Y);
            Assert.Equal((ushort)9, Find(session, "vertical").X);
            horizontal.Add(Find(session, "horizontal").X);
            vertical.Add(Find(session, "vertical").Y);
            var lookout = Find(session, "lookout");
            Assert.Equal((5, 6), (lookout.X, lookout.Y));
            headings.Add(lookout.Facing);
            var still = Find(session, "still");
            Assert.Equal((6, 5, Facing.Right), (still.X, still.Y, still.Facing));
        }

        Assert.InRange(horizontal.Count, 3, 5);
        Assert.InRange(vertical.Count, 3, 5);
        Assert.All(horizontal, x => Assert.InRange(x, (ushort)4, (ushort)8));
        Assert.All(vertical, y => Assert.InRange(y, (ushort)4, (ushort)8));
        Assert.Equal(4, headings.Count);
    }

    [Theory]
    [InlineData(NativeActorMovementKind.RotateClockwise, Facing.Down, Facing.Left)]
    [InlineData(NativeActorMovementKind.RotateCounterclockwise, Facing.Up, Facing.Left)]
    public void RotationStartsFromAuthoredFacingAndDoesNotUseCampaignRandom(NativeActorMovementKind kind,
        Facing first, Facing second)
    {
        var session = Start(CreateProject(Actor("spinner", 6, 5, new(kind))));
        var random = session.GameState.RandomState;
        Assert.Equal(Facing.Right, Find(session, "spinner").Facing);
        Tick(session, 49);
        var actor = Find(session, "spinner");
        Assert.Equal((6, 5, first), (actor.X, actor.Y, actor.Facing));
        Tick(session, 48);
        Assert.Equal(second, Find(session, "spinner").Facing);
        Assert.Equal(random, session.GameState.RandomState);
    }

    [Theory]
    [InlineData(NativeActorMovementKind.WalkSequenceDownRightUpLeft, 1)]
    [InlineData(NativeActorMovementKind.WalkSequenceDownLeftUpRight, -1)]
    public void RectangularPatrolUsesItsDeclaredOrderAndPublishesWalkingPoses(NativeActorMovementKind kind, int delta)
    {
        var session = Start(CreateProject(Actor("patrol", 6, 4, new(kind, 2, 1))));
        (int X, int Y) previous = (6, 4);
        (int X, int Y)[] expected = [(6, 5), (6 + delta, 5), (6 + 2 * delta, 5), (6 + 2 * delta, 4), (6 + delta, 4), (6, 4)];
        foreach (var step in expected)
        {
            for (int tick = 0; tick < 40 && (Find(session, "patrol").X, Find(session, "patrol").Y) == previous; tick++)
                session.Tick(null);
            Assert.Equal(step, (Find(session, "patrol").X, Find(session, "patrol").Y));
            var pose = Assert.IsType<TimedMovementPose>(session.AmbientActorPose008("patrol"));
            Assert.Equal(previous, (pose.From.X, pose.From.Y));
            Assert.Equal(step, (pose.To.X, pose.To.Y));
            Assert.Equal(TraversalSession.WalkTicks, pose.DurationTicks);
            previous = step;
        }
    }

    [Theory]
    [InlineData("collision")]
    [InlineData("water")]
    [InlineData("elevation")]
    [InlineData("actor")]
    public void AmbientWalksRespectTerrainElevationAndOtherActors(string obstruction)
    {
        var project = CreateProject(Actor("patrol", 6, 4, new(NativeActorMovementKind.WalkSequenceDownRightUpLeft, 2, 1)));
        var map = project.Maps[0];
        int index = map.Index(new(6, 5));
        if (obstruction == "actor")
            project.Maps[0] = map with { Actors = [.. map.Actors, Actor("blocker", 6, 5)] };
        else if (obstruction == "elevation")
            map.Elevations![index] = 2;
        else
            map.Terrain[index] = obstruction == "water" ? NativeTerrain.Water : NativeTerrain.Blocked;
        var session = Start(project);
        Tick(session, 90);
        Assert.Equal((6, 4), (Find(session, "patrol").X, Find(session, "patrol").Y));
        Assert.Null(session.AmbientActorPose008("patrol"));
    }

    [Fact]
    public void AnAmbientStepKeepsItsOriginOccupiedUntilTheWalkingPoseEnds()
    {
        var project = CreateProject(Actor("patrol", 6, 4, new(NativeActorMovementKind.WalkSequenceDownRightUpLeft, 2, 1)));
        project.Maps[0] = project.Maps[0] with { Spawn = new(6, 3) };
        var session = Start(project);
        session.Tick(null);

        Assert.Equal((6, 5), (Find(session, "patrol").X, Find(session, "patrol").Y));
        Assert.NotNull(session.AmbientActorPose008("patrol"));
        Assert.True(session.TryCommand(Facing.Down));
        Assert.Equal("Object", session.Snapshot.LastOutcome);
        Assert.Equal(new MapPosition(Map, 6, 3), session.WorldSnapshot.Position);

        Tick(session, TraversalSession.WalkTicks);
        Assert.Null(session.AmbientActorPose008("patrol"));
        Assert.True(session.TryCommand(Facing.Down));
        Tick(session, TraversalSession.WalkTicks);
        Assert.Equal(new MapPosition(Map, 6, 4), session.WorldSnapshot.Position);
    }

    [Fact]
    public void TwoPatrolsCannotEnterTheSameTileInASingleWalkingStep()
    {
        var patrol = new NativeActorMovement(NativeActorMovementKind.WalkSequenceDownRightUpLeft, 2, 1);
        var session = Start(CreateProject(Actor("scout", 6, 5, patrol), Actor("walker", 6, 4, patrol)));
        session.Tick(null);

        Assert.Equal((6, 6), (Find(session, "scout").X, Find(session, "scout").Y));
        Assert.NotNull(session.AmbientActorPose008("scout"));
        Assert.Equal((6, 4), (Find(session, "walker").X, Find(session, "walker").Y));
        Assert.Null(session.AmbientActorPose008("walker"));

        Tick(session, TraversalSession.WalkTicks + 1);
        Assert.Equal((6, 5), (Find(session, "walker").X, Find(session, "walker").Y));
    }

    [Fact]
    public void HeldDialoguePausesTheAmbientTimerAndRandomDraws()
    {
        var session = Start(CreateProject(Actor("guide", 2, 4),
            Actor("walker", 7, 5, new(NativeActorMovementKind.WanderAround, 2, 2))));
        Tick(session, 1);
        var idle = Find(session, "walker");
        Assert.True(session.Interact().Accepted);
        var random = session.GameState.RandomState;
        Tick(session, 220);
        Assert.Equal(idle, Find(session, "walker"));
        Assert.Equal(random, session.GameState.RandomState);
        var events = session.Events!;
        for (int page = 0; page < 8 && events.Snapshot.Dialogue is { } dialogue; page++)
        {
            Assert.True(events.Confirm(dialogue.ExecutionId, dialogue.Revision).Accepted);
            session.Tick(null);
        }
        Assert.False(events.IsActive);
        Tick(session, 16);
        Assert.Equal(idle, Find(session, "walker"));
        Assert.Equal(random, session.GameState.RandomState);
        Tick(session, 170);
        Assert.NotEqual(random, session.GameState.RandomState);
    }

    [Fact]
    public void LoadingAnOlderSavedActorAppliesTheNewAmbientDefault()
    {
        var actor = Actor("walker", 6, 5);
        var previous = Start(CreateProject(actor));
        var saved = GameSaveIdentityCodec001.Decode(GameSaveIdentityCodec001.Encode(previous));
        var updated = Start(CreateProject(actor with
        {
            Movement = new(NativeActorMovementKind.WalkSequenceDownRightUpLeft, 1, 1)
        }));
        var continued = updated.CreateGameSaveCandidate(saved);
        Assert.Equal(Find(previous, "walker"), Find(continued, "walker"));
        Assert.Equal(previous.WorldSnapshot.Position, continued.WorldSnapshot.Position);
        Tick(continued, 1);
        Assert.Equal((6, 6), (Find(continued, "walker").X, Find(continued, "walker").Y));
    }

    [Fact]
    public void ConnectedMapActorsWaitForThePlayerTransitionToFinish()
    {
        const string nextMap = "MAP_FORGE_AMBIENT_NEXT";
        var project = CreateProject(Actor("patrol", 4, 4, new(NativeActorMovementKind.WalkSequenceDownRightUpLeft, 2, 1)));
        var next = project.Maps[0] with { Id = nextMap, Connections = [new(NativeFacing.Left, Map)] };
        var start = next with { Id = Map, Spawn = new(next.Width - 1, 3), Actors = [], Connections = [new(NativeFacing.Right, nextMap)] };
        var session = Start(project with { Maps = [start, next] });

        Assert.True(session.TryCommand(Facing.Right));
        Tick(session, TraversalSession.TurnTicks);
        Assert.True(session.TryCommand(Facing.Right));
        Assert.Equal("Transition", session.Snapshot.Phase);
        Assert.Equal(nextMap, session.Snapshot.Map);
        for (int tick = 0; tick < TraversalSession.WalkTicks; tick++)
        {
            session.Tick(null);
            Assert.Equal((4, 4), (Find(session, "patrol").X, Find(session, "patrol").Y));
        }

        Assert.Equal("Idle", session.Snapshot.Phase);
        session.Tick(null);
        Assert.Equal((4, 5), (Find(session, "patrol").X, Find(session, "patrol").Y));
    }

    private static NativeActor Actor(string id, int x, int y, NativeActorMovement? movement = null)
        => new(id, new(x, y), NativeFacing.Right, "ground", "talk") { Movement = movement };

    private static NativeProject CreateProject(params NativeActor[] actors)
    {
        const int size = 12;
        return new(1, "ambient-movement", "Ambient movement",
            [new("test", "test.png", "Original synthetic tile", [new("ground", 0, 0)])],
            [new(Map, "Ambient movement", size, size, "test", new(2, 3),
                Enumerable.Repeat(NativeTerrain.Walk, size * size).ToArray(),
                [new("ground", false, Enumerable.Repeat<string?>("ground", size * size).ToArray())])
            {
                Actors = actors,
                Elevations = Enumerable.Repeat((byte)3, size * size).ToArray(),
                Events = [new("talk", [new SayAction("The path is clear.")])]
            }]);
    }

    private static TraversalSession Start(NativeProject project)
    {
        Assert.Empty(NativeContentValidation.Validate(project, ReadArt));
        var resources = LegalNewGameTests.Content();
        var content = NativeWorldAdapter.Adapt(project, new string('a', 64), resources.Maps.Maps, resources.Events);
        var session = NewGameSessionFactory.Create(content.Maps, content.Events, new("HOENN", PlayerAvatar.Brendan),
            resources.Reset, resources.Scripts, resources.Doors, _ => new(true, "Test map"),
            new(TextSpeed.Instant), 1, new WorldClock(() => 0));
        var spawn = project.Maps[0].Spawn;
        session.PrepareForgeCampaign(new(Map, (ushort)spawn.X, (ushort)spawn.Y), _ => false);
        return session;
    }

    private static byte[] ReadArt(string _) => ForgePng.Write(new(16, 16, Enumerable.Repeat((byte)255, 16 * 16 * 4).ToArray()));

    private static ActorSnapshot Find(TraversalSession session, string id) => session.Actors.Single(actor => actor.LocalId == id);

    private static void Tick(TraversalSession session, int count)
    {
        for (int tick = 0; tick < count; tick++) session.Tick(null);
    }
}
