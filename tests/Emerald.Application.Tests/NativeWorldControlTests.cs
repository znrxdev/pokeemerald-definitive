using Emerald.Content;
using Emerald.Core;
using Emerald.World;
using Xunit;
using MapPosition = Emerald.World.MapPosition;

namespace Emerald.Application.Tests;

public sealed class NativeWorldControlTests
{
    private const string Destination = "MAP_FORGE_VISIT_INTERIOR";
    private static string Fixture => Path.Combine(AppContext.BaseDirectory, "ForgeCampaign");

    private static NativeProject Project(params NativeAction[] actions)
    {
        var project = NativeContentFiles.Parse<NativeProject>(File.ReadAllBytes(Path.Combine(Fixture, "native-campaign.json")));
        var map = project.Maps[0];
        map.Events[0] = map.Events[0] with { Actions = actions };
        var interior = map with
        {
            Id = Destination, Spawn = new(3, 4),
            Actors = [map.Actors[0] with { Id = "resident", At = new(2, 3) }],
            Events = [new(map.Actors[0].Event!, [new EndEventAction()])],
            StepTriggers = [], Warps = [], Connections = []
        };
        return NativeContentFiles.Parse<NativeProject>(NativeContentFiles.Encode(project with { Maps = [map, interior] }));
    }

    private static IReadOnlyList<ContentDiagnostic> Validate(NativeProject project) =>
        NativeContentValidation.Validate(project, image => NativeContentFiles.ReadImage(Fixture, image));

    [Theory]
    [InlineData("guide", 3, -2, Destination, true)]
    [InlineData("PLAYER", 3, -2, Destination, false)]
    [InlineData("guide", 3, -8, Destination, false)]
    [InlineData("guide", -1, -1, Destination, false)]
    [InlineData("guide", 3, -2, "MAP_MISSING", false)]
    public void ConnectedActorPlacementValidatesTheSignedStrip(string actor, int x, int y, string neighbor, bool allowed)
    {
        var project = Project(new SetActorPositionAction(actor, new(x, y)) { ConnectedMap = neighbor });
        var origin = project.Maps[0];
        var target = project.Maps[1];
        project.Maps[0] = origin with { Connections = [new(NativeFacing.Up, Destination, 1, OneWay: true)] };
        project.Maps[1] = target with { Terrain = new NativeTerrain[target.Width * target.Height], Elevations = null };
        Assert.Equal(allowed, !Validate(project).Any(diagnostic => diagnostic.Code == "actor-position"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TransferKeepsOneExecutionAndRecoversDeniedArrival(bool destinationReady)
    {
        var project = Project(new SetActorPositionAction("PLAYER", new(2, 4)),
            new SetActorVisibleAction("PLAYER", false), new FadeScreenAction(true),
            new WarpAction(Destination, new(3, 4), NativeFacing.Left,
                [new SetActorPositionAction("resident", new(4, 3)),
                 new SetActorVisibleAction("PLAYER", true), new SetFlagAction("arrived")]));
        Assert.Empty(Validate(project));
        var catalogue = new EventContentCatalog(new(1, [], [], new string('b', 64)), sceneServicesEnabled: true);
        var world = NativeWorldAdapter.Adapt(project, new string('a', 64), campaign: catalogue);
        var game = new TraversalSession(world.Maps, project.Maps[0].Id, 3, 5, Facing.Up,
            eventContent: world.Events, gameState: ApplicationGameState.Empty(1),
            warpResources: _ => new(destinationReady, destinationReady ? "Ready" : "Test rejects resources"));
        for (int tick = 0; tick < 60 && !game.Events!.IsActive; tick++) game.Tick(Facing.Up);
        Assert.True(game.Events!.IsActive, game.Events.Snapshot.LastResult);
        Assert.True(game.IsPlayerHidden);
        Assert.NotNull(game.SaveBlockedReason);
        string owner = game.Events.Snapshot.ExecutionId!;
        for (int tick = 0; tick < 200 && (game.Events.IsActive || game.SaveBlockedReason is not null); tick++)
        {
            game.Tick(null);
            if (game.Events.IsActive) Assert.Equal(owner, game.Events.Snapshot.ExecutionId);
        }
        Assert.False(game.Events.IsActive);
        Assert.False(game.Events.Snapshot.InputLocked);
        Assert.Null(game.SaveBlockedReason);
        Assert.False(game.IsPlayerHidden);
        Assert.Equal(0f, game.Events.SceneDarkness);
        Assert.Equal(destinationReady, game.WorldSnapshot.Flags.Contains(NativeWorldAdapter.FlagKey("arrived")));
        if (destinationReady)
        {
            Assert.Equal(new MapPosition(Destination, 3, 4), game.WorldSnapshot.Position);
            Assert.Equal(Facing.Left, game.Snapshot.Facing);
            Assert.Contains(game.Actors, actor => actor.LocalId == "resident" && actor.X == 4 && actor.Y == 3);
        }
        else
        {
            Assert.Equal(new MapPosition(project.Maps[0].Id, 3, 4), game.WorldSnapshot.Position);
            Assert.Contains("Test rejects resources", game.Events.Snapshot.LastResult);
        }
    }

    [Fact]
    public void TransferReportsMalformedDestinationBeforeItsMapIsValidated()
    {
        var project = Project(new WarpAction(Destination, new(3, 4), NativeFacing.Up, []));
        project.Maps[1] = project.Maps[1] with { Terrain = [] };
        var issues = Validate(project);
        Assert.Contains(issues, issue => issue.Code == "world-transfer");
        Assert.Contains(issues, issue => issue.Code == "map-size");
    }

    [Fact]
    public void TransferRequiresLocalDestinationActorAndTerminalArrival()
    {
        var issues = Validate(Project(
            new WarpAction(Destination, new(3, 4), NativeFacing.Up, []),
            new WarpAction(Destination, new(3, 4), NativeFacing.Up, [new SetActorVisibleAction("guide", false)])));
        Assert.Contains(issues, issue => issue.Code == "world-transfer");
        Assert.Contains(issues, issue => issue.Location.Contains("/arrival/0", StringComparison.Ordinal));
    }
}
