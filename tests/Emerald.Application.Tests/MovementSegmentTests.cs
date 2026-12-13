using System.Text;
using System.Text.Json;
using Emerald.Content;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class MovementSegmentTests
{
    private static string Fixture => Path.Combine(AppContext.BaseDirectory, "ForgeCampaign");

    private static NativeProject Scene(NativeFacing facing, params NativeAction[] actions)
    {
        var project = NativeContentFiles.Parse<NativeProject>(File.ReadAllBytes(Path.Combine(Fixture, "native-campaign.json")));
        var map = project.Maps[0];
        map.Actors[0] = map.Actors[0] with { At = new(8, 1), Facing = facing };
        map.Events[0] = map.Events[0] with { Actions = actions };
        return project;
    }

    private static TraversalSession Enter(NativeProject project)
    {
        var reopened = NativeContentFiles.Parse<NativeProject>(NativeContentFiles.Encode(project));
        Assert.Empty(Validate(reopened));
        var content = NativeWorldAdapter.Adapt(reopened, new string('a', 64));
        var game = new TraversalSession(content.Maps, project.Maps[0].Id, 3, 5, Facing.Up,
            eventContent: content.Events, gameState: ApplicationGameState.Empty(1));
        for (int tick = 0; tick < 60 && !game.Events!.IsActive; tick++)
            game.Tick(Facing.Up);
        Assert.True(game.Events!.IsActive, game.Events.Snapshot.LastResult);
        return game;
    }

    private static IReadOnlyList<ContentDiagnostic> Validate(NativeProject project) =>
        NativeContentValidation.Validate(project, image => NativeContentFiles.ReadImage(Fixture, image));

    private static void Finish(TraversalSession game)
    {
        for (int tick = 0; tick < 300 && game.Events!.IsActive; tick++)
            game.Tick(null);
        Assert.False(game.Events!.IsActive);
        Assert.False(game.Events.Snapshot.InputLocked);
    }

    [Theory]
    [InlineData(NativeFacing.Left)]
    [InlineData(NativeFacing.Right)]
    public void FourTilesAreFourDisplacementsWithIdenticalTiming(NativeFacing facing)
    {
        var left = NativeFacing.Left;
        var legacy = new MoveActorAction("guide", [left, left, left, left]);
        var route = MoveActorAction.FromPath("guide", [new(left, 4)]);
        Assert.Equal(legacy.Segments, route.Segments);
        var prior = Enter(Scene(facing, legacy));
        var game = Enter(Scene(facing, route));
        var frames = new List<TimedMovementPose>();
        for (int tick = 0; tick < 120 && game.Events!.IsActive; tick++)
        {
            game.Tick(null);
            prior.Tick(null);
            Assert.Equal(prior.Events!.MovementPoses, game.Events.MovementPoses);
            frames.AddRange(game.Events.MovementPoses);
        }
        Assert.NotEmpty(frames);
        Assert.False(game.Events!.IsActive);
        Assert.Equal(prior.Events!.MovementSignals, game.Events.MovementSignals);
        Assert.Equal(new[] { 7, 6, 5, 4 }, game.Events.MovementSignals.Where(s => s.Kind == "StepCompleted").Select(s => s.Position.X));
        Assert.Contains(game.Actors, actor => actor is { LocalId: "guide", X: 4, Y: 1, Facing: Facing.Left });
    }

    [Fact]
    public void PlayerTurnsAndWalksThenFacesWithoutAnExtraStep()
    {
        var game = Enter(Scene(NativeFacing.Right,
            MoveActorAction.FromPath("PLAYER", [new(NativeFacing.Down, 2), new(NativeFacing.Left, 1)]),
            new FaceActorAction("PLAYER", NativeFacing.Right)));
        Finish(game);
        Assert.Equal(3, game.Events!.MovementSignals.Count(signal => signal.Kind == "StepCompleted"));
        Assert.True(game.Snapshot is { X: 2, Y: 6, Facing: Facing.Right });
    }

    [Theory]
    [InlineData(6, "tile 2 of 4")]
    [InlineData(4, "tile 4 of 4")]
    public void ABlockedStepReportsTheSegmentAndReleasesTheField(int x, string detail)
    {
        var project = Scene(NativeFacing.Right,
            MoveActorAction.FromPath("guide", [new(NativeFacing.Down, 1), new(NativeFacing.Left, 4)]));
        var map = project.Maps[0];
        map.Terrain[map.Index(new(x, 2))] = NativeTerrain.Blocked;
        var game = Enter(project);
        Finish(game);
        Assert.Contains("trial/0", game.Events!.Snapshot.LastResult);
        Assert.Contains("path/1, " + detail, game.Events.Snapshot.LastResult);
        CheckRecovery(game);
    }

    [Fact]
    public void CancellingMidSegmentRestoresTheActorAndReleasesInput()
    {
        var game = Enter(Scene(NativeFacing.Right, MoveActorAction.FromPath("guide", [new(NativeFacing.Left, 4)])));
        for (int tick = 0; tick < 60 && game.Actors.Single(actor => actor.LocalId == "guide").X == 8; tick++)
            game.Tick(null);
        Assert.Contains(game.Actors, actor => actor is { LocalId: "guide", X: 7 });
        Assert.True(game.Events!.DiagnosticAbort(game.Events.Snapshot.ExecutionId!).Accepted);
        CheckRecovery(game);
    }

    private static void CheckRecovery(TraversalSession game)
    {
        Assert.Contains(game.Actors, actor => actor is { LocalId: "guide", X: 8, Y: 1 });
        Assert.False(game.Events!.Snapshot.InputLocked);
        game.Tick(null);
        for (int tick = 0; tick < 60 && game.Snapshot.Y != 5; tick++)
            game.Tick(Facing.Down);
        Assert.Equal(5, game.Snapshot.Y);
    }

    [Fact]
    public void ExpandedDistanceIsBoundedWithoutOverflow()
    {
        var one = new MovementSegment(NativeFacing.Left, 1);
        MoveActorAction Path(params MovementSegment[] segments) => MoveActorAction.FromPath("guide", segments);
        Assert.Null(Path(one, one with { Tiles = 63 }).ValidatePath());
        foreach (var invalid in new[]
        {
            Path(), Path([null!]), Path(one with { Tiles = 0 }), Path(one with { Tiles = -1 }),
            Path(one with { Direction = (NativeFacing)999 }), Path(one, one with { Tiles = 64 }),
            Path(one, one with { Tiles = int.MaxValue }), Path(one) with { Steps = [NativeFacing.Left] }
        })
            Assert.Contains(Validate(Scene(NativeFacing.Up, invalid)), issue => issue.Code == "movement-path");
        Assert.Contains(Validate(Scene(NativeFacing.Up, Path(one) with { Actor = "missing" })), issue => issue.Code == "movement-actor");
    }

    [Theory]
    [InlineData("""{"tiles":2}""")]
    [InlineData("""{"direction":"left"}""")]
    [InlineData("""{"direction":"diagonal","tiles":2}""")]
    [InlineData("""{"direction":"left","tiles":2,"extra":1}""")]
    public void InvalidSegmentDefinitionsFailDeserialization(string segment)
    {
        var json = """{"action":"move","actor":"guide","path":[""" + segment + "]}";
        Assert.Throws<JsonException>(() => NativeContentFiles.Parse<NativeAction>(Encoding.UTF8.GetBytes(json)));
    }
}
