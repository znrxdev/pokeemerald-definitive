using Emerald.Content;
using Emerald.Core;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class SceneActorPlacementTests
{
    private const string Map = "MAP_STAGE";
    private static readonly NativePoint Home = new(4, 4);
    private static readonly NativePoint Staging = new(2, 1);
    private static readonly NativePoint Landing = new(2, 2);
    private static string Fixture => Path.Combine(AppContext.BaseDirectory, "ForgeCampaign");

    private static IReadOnlyList<ContentDiagnostic> Validate(NativeProject project) =>
        NativeContentValidation.Validate(project, image => NativeContentFiles.ReadImage(Fixture, image));

    [Theory]
    [InlineData(NativeTerrain.Blocked)]
    [InlineData(NativeTerrain.Water)]
    public void ActorLeavesRepresentedTerrainAndClaimsTheWalkableDestination(NativeTerrain terrain)
    {
        var project = Project(terrain, NativeTerrain.Walk, [Place(), Show(), new WaitAction(8), Move(), new WaitAction(8)], hidden: true);
        Assert.Empty(Validate(project));
        var game = Start(project);

        CheckActor(game, Staging);
        Assert.DoesNotContain(game.Occupants, item => item.LocalId == $"{Map}:performer");
        Assert.DoesNotContain(game.Occupants, item => (item.X, item.Y) == (Home.X, Home.Y));
        for (int tick = 0; tick < 30 && !game.Occupants.Any(item => item.LocalId == $"{Map}:performer"); tick++)
            game.Tick(null);
        CheckActor(game, Landing);
        Assert.Contains(game.Occupants, item => item.LocalId == $"{Map}:performer" &&
            (item.X, item.Y) == (Landing.X, Landing.Y));

        Finish(game);
        Assert.DoesNotContain(game.Actors, actor => actor.LocalId == "performer");
        Assert.Equal(0, game.Snapshot.Transitions);
        Assert.Equal((1, 3), ((int)game.Snapshot.X, (int)game.Snapshot.Y));
    }

    [Fact]
    public void WalkableDepartureCommitsForAnAlreadyVisibleActor()
    {
        var game = Start(Project(NativeTerrain.Water, NativeTerrain.Walk, [Place(), Move()]));
        Finish(game);
        CheckActor(game, Landing);
        Assert.Contains(game.Occupants, item => item.LocalId == $"{Map}:performer" &&
            (item.X, item.Y) == (Landing.X, Landing.Y));
    }

    [Theory]
    [InlineData(NativeTerrain.Blocked, 3, "Terrain")]
    [InlineData(NativeTerrain.Walk, 4, "Elevation")]
    public void RejectedDepartureRestoresTheActorAndReleasesInput(NativeTerrain destination, byte elevation, string reason)
    {
        var project = Project(NativeTerrain.Water, destination, [Place(), Move()]);
        var map = project.Maps[0];
        map.Elevations![map.Index(Staging)] = 3;
        map.Elevations[map.Index(Landing)] = elevation;
        var game = Start(project);
        Finish(game);
        Assert.Contains(reason, game.Events!.Snapshot.LastResult);
        CheckActor(game, Home);
        Assert.Contains(game.Occupants, item => item.LocalId == $"{Map}:performer" &&
            (item.X, item.Y) == (Home.X, Home.Y));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StrandedScenePlacementRestoresTheActorOnFinishOrAbort(bool abort)
    {
        var game = Start(Project(NativeTerrain.Blocked, NativeTerrain.Walk, [Place(), new WaitAction(20)]));
        CheckActor(game, Staging);
        if (abort)
            Assert.True(game.Events!.DiagnosticAbort(game.Events.Snapshot.ExecutionId!).Accepted);
        Finish(game);
        CheckActor(game, Home);
    }

    [Fact]
    public void OccupiedReturnPositionAbortsAndRestoresBothActors()
    {
        var game = Start(Project(NativeTerrain.Blocked, NativeTerrain.Walk,
            [Place(), new SetActorPositionAction("PLAYER", Home), new WaitAction(8)]));
        CheckActor(game, Staging);
        Assert.Equal((4, 4), ((int)game.Snapshot.X, (int)game.Snapshot.Y));
        Finish(game);
        Assert.Contains("return position", game.Events!.Snapshot.LastResult);
        CheckActor(game, Home);
        Assert.Equal((1, 3), ((int)game.Snapshot.X, (int)game.Snapshot.Y));
        Assert.Null(game.SaveBlockedReason);
    }

    [Fact]
    public void PlayerCannotUseTheStagingCellAsAPath()
    {
        var project = Project(NativeTerrain.Blocked, NativeTerrain.Walk,
            [new SetActorPositionAction("PLAYER", Staging)]);
        Assert.Contains(Validate(project), issue => issue.Code == "actor-position");
        var content = NativeWorldAdapter.Adapt(Project(NativeTerrain.Blocked, NativeTerrain.Walk, []), new string('b', 64));
        var game = new TraversalSession(content.Maps, Map, 2, 2, Facing.Up,
            eventContent: content.Events, gameState: ApplicationGameState.Empty(1));
        for (int i = 0; i < 35; i++) game.Tick(Facing.Up);
        Assert.Equal((2, 2), ((int)game.Snapshot.X, (int)game.Snapshot.Y));
        Assert.Equal(1, content.Maps.Find(Map)!.Cell(Staging.X, Staging.Y)!.Collision);
    }

    private static NativeProject Project(NativeTerrain origin, NativeTerrain destination, NativeAction[] actions, bool hidden = false)
    {
        var fixture = NativeContentFiles.Parse<NativeProject>(File.ReadAllBytes(Path.Combine(Fixture, "native-campaign.json")));
        var atlas = fixture.Tilesets[0];
        string tile = atlas.Tiles[0].Id;
        var layer = new NativeLayer("ground", false, Enumerable.Repeat<string?>(tile, 25).ToArray());
        var map = new NativeMap(Map, "Stage", 5, 5, atlas.Id, new(1, 3), new NativeTerrain[25], [layer])
        {
            Actors = [
                new("operator", new(1, 2), NativeFacing.Down, tile, "play"),
                new NativeActor("performer", Home, NativeFacing.Down, tile, "idle")
                    { VisibleWhen = hidden ? new("performer-visible") : null }
            ],
            Events = [new("play", actions), new("idle", [new EndEventAction()])],
            Elevations = Enumerable.Repeat((byte)3, 25).ToArray()
        };
        map.Terrain[map.Index(Staging)] = origin;
        map.Terrain[map.Index(Landing)] = destination;
        map.Elevations[map.Index(Staging)] = 0;
        return new(1, "staging", "Staging", [atlas], [map]);
    }

    private static SetActorPositionAction Place() => new("performer", Staging);
    private static SetActorVisibleAction Show() => new("performer", true);
    private static MoveActorAction Move() => MoveActorAction.FromPath("performer", [new(NativeFacing.Down, 1)]);

    private static TraversalSession Start(NativeProject project)
    {
        var content = NativeWorldAdapter.Adapt(project, new string('b', 64));
        var game = new TraversalSession(content.Maps, Map, 1, 3, Facing.Up,
            eventContent: content.Events, gameState: ApplicationGameState.Empty(1));
        for (int i = 0; i < 8; i++) game.Tick(null);
        Assert.True(EventProductCommands.Activate(game).Accepted, game.Events!.Snapshot.LastResult);
        return game;
    }

    private static void Finish(TraversalSession game)
    {
        for (int i = 0; i < 120 && (game.Events!.IsActive || game.Events.RequiresNeutralInput); i++)
            game.Tick(null);
        Assert.False(game.Events!.IsActive, game.Events.Snapshot.LastResult);
        Assert.False(game.Events.Snapshot.InputLocked);
    }

    private static void CheckActor(TraversalSession game, NativePoint at)
    {
        Assert.Contains(game.Actors, actor => actor.LocalId == "performer" &&
            actor.X == at.X && actor.Y == at.Y && !actor.IsInvisible);
    }
}
