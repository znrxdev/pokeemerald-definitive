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

    [Fact]
    public void DialogueDuringAnArrivalExpandsTheActivePlayerName()
    {
        var project = Project(new WarpAction(Destination, new(3, 4), NativeFacing.Left,
            [new SayAction("Welcome, {PLAYER}{KUN}!"), new SetFlagAction("welcomed")]));
        var catalog = new EventContentCatalog(new(1, [], [], new string('b', 64)), sceneServicesEnabled: true);
        var content = NativeWorldAdapter.Adapt(project, new string('a', 64), campaign: catalog);
        var session = new TraversalSession(content.Maps, project.Maps[0].Id, 3, 5, Facing.Up,
            eventContent: content.Events, gameState: ApplicationGameState.Empty(1),
            warpResources: _ => new(true, "Ready"));
        var events = session.Events!;
        for (int i = 0; i < 60 && !events.IsActive; i++) session.Tick(Facing.Up);
        for (int i = 0; i < 200 && !events.CanConfirmDialogue; i++) session.Tick(null);
        Assert.Equal("Welcome, PLAYER!", events.Snapshot.Dialogue?.Text);
        Assert.True(events.Snapshot.InputLocked);
        for (int i = 0; i < 200 && events.IsActive; i++)
        {
            if (events.CanConfirmDialogue) EventProductCommands.Activate(session);
            session.Tick(null);
        }
        Assert.False(events.IsActive);
        Assert.Contains(NativeWorldAdapter.FlagKey("welcomed"), session.WorldSnapshot.Flags);
    }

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

    [Theory]
    [InlineData("retained", true)]
    [InlineData("missing", false)]
    public void ArrivalResolvesInheritedActorsInTheDestination(string actor, bool valid)
    {
        var project = Project(new WarpAction(Destination, new(3, 4), NativeFacing.Left,
        [
            new SetActorVisibleAction(actor, false),
            new SetActorPositionAction(actor, new(2, 2)),
            new SetActorVisibleAction(actor, true),
            new CameraFocusAction(actor, 1),
            MoveActorAction.FromPath(actor, [new(NativeFacing.Right, 1)]),
            new CameraRestoreAction()
        ]));
        var interior = project.Maps[1];
        const string sourceName = "FixtureDepot";
        project.Maps[1] = interior with
        {
            CampaignBase = sourceName,
            Encounters = null,
            Terrain = new NativeTerrain[interior.Width * interior.Height],
            Elevations = null,
            Actors = [],
            Events = [],
            InheritedActors = [new("retained", "0x0", "Registered actor without an interaction.")]
        };

        var issues = Validate(project);
        if (!valid)
        {
            Assert.Contains(issues, issue => issue.Code == "actor-position" && issue.Location.Contains("/arrival/", StringComparison.Ordinal));
            Assert.Contains(issues, issue => issue.Code == "camera-focus");
            Assert.Contains(issues, issue => issue.Code == "movement-actor");
            return;
        }

        Assert.Empty(issues);
        var retained = new WorldObject("retained", "OBJ_EVENT_GFX_MAN_1", 4, 3, 3, "MOVEMENT_TYPE_FACE_DOWN", "0",
            """{"script":"0x0"}""");
        var cells = Enumerable.Range(0, interior.Width * interior.Height).Select(index =>
            new WorldCell(index % interior.Width, index / interior.Width, 0, 0, 0, 3, 0, 0)).ToArray();
        const string layoutId = "LAYOUT_FIXTURE_DEPOT";
        string header = System.Text.Json.JsonSerializer.Serialize(new { layout = layoutId });
        string layout = System.Text.Json.JsonSerializer.Serialize(new { id = layoutId, width = interior.Width, height = interior.Height });
        var registered = new WorldMap(Destination, sourceName, interior.Width, interior.Height, cells,
            [], [retained], [], [], header, layout, "{}");
        var catalogue = new EventContentCatalog(new(1, [], [], new string('b', 64)), sceneServicesEnabled: true);
        var world = NativeWorldAdapter.Adapt(project, new string('a', 64), [registered], catalogue);
        Assert.Same(retained, Assert.Single(world.Maps.Find(Destination)!.Objects));

        var game = new TraversalSession(world.Maps, project.Maps[0].Id, 3, 5, Facing.Up,
            eventContent: world.Events, gameState: ApplicationGameState.Empty(1),
            warpResources: _ => WarpResourceStatus.Available);
        for (int tick = 0; tick < 60 && !game.Events!.IsActive; tick++)
            game.Tick(Facing.Up);
        Assert.True(game.Events!.IsActive, game.Events.Snapshot.LastResult);
        for (int tick = 0; tick < 220 && (game.Events.IsActive || game.Events.RequiresNeutralInput); tick++)
            game.Tick(null);
        Assert.Equal("EventCompleted", game.Events.Snapshot.LastResult);
        Assert.Equal(new MapPosition(Destination, 3, 4), game.WorldSnapshot.Position);
        Assert.Contains(game.Actors, state => state.LocalId == actor && state.X == 3 && state.Y == 2);
        Assert.Null(game.Events.CameraPoint());
        Assert.Null(game.SaveBlockedReason);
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
