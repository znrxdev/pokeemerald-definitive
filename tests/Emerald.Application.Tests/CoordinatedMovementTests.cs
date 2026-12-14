using Emerald.Content;
using Emerald.Core;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class CoordinatedMovementTests
{
    private static string Fixture => Path.Combine(AppContext.BaseDirectory, "ForgeCampaign");

    private static MoveActorAction Walk(string actor, int tiles, NativeFacing direction = NativeFacing.Up) =>
        MoveActorAction.FromPath(actor, [new(direction, tiles)]);

    private static NativeProject Scene(int y, params NativeAction[] actions)
    {
        var project = NativeContentFiles.Parse<NativeProject>(File.ReadAllBytes(Path.Combine(Fixture, "native-campaign.json")));
        var map = project.Maps[0];
        map.Actors[0] = map.Actors[0] with { At = new(3, y) };
        map.Events[0] = map.Events[0] with { Actions = actions };
        return project;
    }

    private static IReadOnlyList<ContentDiagnostic> Validate(NativeProject project) =>
        NativeContentValidation.Validate(project, image => NativeContentFiles.ReadImage(Fixture, image));

    private static TraversalSession Enter(NativeProject project)
    {
        var reopened = NativeContentFiles.Parse<NativeProject>(NativeContentFiles.Encode(project));
        Assert.Empty(Validate(reopened));
        var content = NativeWorldAdapter.Adapt(reopened, new string('a', 64));
        var game = new TraversalSession(content.Maps, project.Maps[0].Id, 3, 5, Facing.Up,
            eventContent: content.Events, gameState: ApplicationGameState.Empty(1));
        for (int tick = 0; tick < 60 && !game.Events!.IsActive; tick++) game.Tick(Facing.Up);
        Assert.True(game.Events!.IsActive, game.Events.Snapshot.LastResult);
        return game;
    }

    private static void Finish(TraversalSession game)
    {
        for (int tick = 0; tick < 300 && game.Events!.IsActive; tick++) game.Tick(null);
        Assert.False(game.Events!.IsActive);
        Assert.False(game.Events.Snapshot.InputLocked);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void VacatedTilesAreIndependentOfRegistrationOrder(bool leaderFirst)
    {
        var leader = Walk("guide", 2) with { FinishFacing = NativeFacing.Down };
        var player = Walk("PLAYER", 1);
        var game = Enter(Scene(3, new ParallelMovementAction(leaderFirst ? [leader, player] : [player, leader]),
            new WaitAction(30), Walk("PLAYER", 1)));
        Finish(game);
        var signals = game.Events!.MovementSignals;
        var starts = signals.Where(s => s.Kind == "StepStarted").ToArray();
        Assert.Equal(starts[0].Tick, starts[1].Tick);
        var done = signals.Single(s => s.Kind == "ProgramCompleted" && s.ObjectId == "guide");
        Assert.Equal(leader.DurationTicks, done.Tick - starts[0].Tick + 1);
        Assert.Equal(31, starts[^1].Tick - done.Tick);
        Assert.Equal(2, game.Snapshot.Y);
        Assert.Contains(game.Actors, a => a is { LocalId: "guide", Y: 1, Facing: Facing.Down });
    }

    [Theory]
    [InlineData(null, "walk_in_place_faster_left", 4)]
    [InlineData(NativeWalkSpeed.Faster, "walk_in_place_faster_left", 4)]
    [InlineData(NativeWalkSpeed.Fast, "walk_in_place_fast_left", 8)]
    public void InPlaceTurnUsesItsOwnClockWithoutChangingTiles(NativeWalkSpeed? speed, string command, int ticks)
    {
        var turn = new MoveActorAction("guide") { Path = [], FinishFacing = NativeFacing.Left, FinishSpeed = speed };
        var game = Enter(Scene(3, turn));
        Finish(game);
        var signals = game.Events!.MovementSignals;
        var start = signals.Single(s => s.Kind == "StepStarted");
        var end = signals.Single(s => s.Kind == "ProgramCompleted");
        Assert.Equal(command, start.Command);
        Assert.Equal(ticks, turn.DurationTicks);
        Assert.Equal(ticks, end.Tick - start.Tick + 1);
        Assert.Equal(start.Position, end.Position);
        Assert.Contains(game.Actors, a => a is { LocalId: "guide", X: 3, Y: 3, Facing: Facing.Left });
    }

    [Fact]
    public void TurnSpeedRequiresATurnAndASupportedPace()
    {
        var walk = Walk("guide", 1) with { FinishSpeed = NativeWalkSpeed.Fast };
        Assert.NotNull(walk.ValidatePath());
        var turn = walk with { FinishFacing = NativeFacing.Left };
        Assert.Equal(24, turn.DurationTicks);
        Assert.NotNull((turn with { FinishSpeed = NativeWalkSpeed.Slow }).ValidatePath());
        Assert.NotNull((turn with { FinishSpeed = NativeWalkSpeed.Normal }).ValidatePath());
    }

    [Fact]
    public void DelayedWalkAndDifferentSpeedsUseTheSameClock()
    {
        var slow = Walk("guide", 1) with { Speed = NativeWalkSpeed.Slow };
        var fast = Walk("PLAYER", 1) with { Speed = NativeWalkSpeed.Fast, StartDelayTicks = 23 };
        var game = Enter(Scene(3, new ParallelMovementAction([fast, slow])));
        Finish(game);
        var signals = game.Events!.MovementSignals;
        var ends = signals.Where(s => s.Kind == "ProgramCompleted").ToArray();
        Assert.Equal(2, ends.Length);
        Assert.Equal(ends[0].Tick, ends[1].Tick);
        Assert.Equal(31, ends[0].Tick - signals.First(s => s.Kind == "StepStarted").Tick + 1);
        Assert.Equal(3, game.Snapshot.Y);
    }

    [Theory]
    [InlineData(2, NativeFacing.Down, NativeWalkSpeed.Normal, "reserved")]
    [InlineData(3, NativeFacing.Down, NativeWalkSpeed.Normal, "swap")]
    [InlineData(3, NativeFacing.Up, NativeWalkSpeed.Slow, "arrival")]
    public void ConflictsBlockTheReward(int y, NativeFacing direction, NativeWalkSpeed speed, string reason)
    {
        var game = Enter(Scene(y, new ParallelMovementAction([
            Walk("guide", 1, direction) with { Speed = speed }, Walk("PLAYER", 1)]),
            new GiveItemAction((ushort)ItemId.Potion, 1)));
        Finish(game);
        Assert.Contains(reason, game.Events!.Snapshot.LastResult);
        CheckRecovery(game, y);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CancellationAndBlockedSecondStepRestoreBothActors(bool cancel)
    {
        var project = Scene(3, new ParallelMovementAction([Walk("PLAYER", 2), Walk("guide", 2)]),
            new GiveItemAction((ushort)ItemId.Potion, 1));
        var map = project.Maps[0];
        if (!cancel) map.Terrain[map.Index(new(3, 1))] = NativeTerrain.Blocked;
        var game = Enter(project);
        for (int i = 0; i < 30 && game.Snapshot.Y == 4; i++) game.Tick(null);
        Assert.Equal(3, game.Snapshot.Y);
        if (cancel) Assert.True(game.Events!.DiagnosticAbort(game.Events.Snapshot.ExecutionId!).Accepted);
        Finish(game);
        if (!cancel) Assert.Contains("movements/1/path/0, tile 2", game.Events!.Snapshot.LastResult);
        CheckRecovery(game, 3);
    }

    private static void CheckRecovery(TraversalSession game, int y)
    {
        Assert.Equal(4, game.Snapshot.Y);
        Assert.Contains(game.Actors, a => a.LocalId == "guide" && a.Y == y);
        Assert.Empty(game.Events!.MovementPoses);
        Assert.Equal(0, game.GameState.Inventory.Count(ItemId.Potion));
        game.Tick(null);
        for (int tick = 0; tick < 60 && game.Snapshot.Y != 5; tick++) game.Tick(Facing.Down);
        Assert.Equal(5, game.Snapshot.Y);
    }

    [Fact]
    public void MissingParticipantCancelsTheFirstRegistration()
    {
        // El guardabosques está definido en el mapa pero su bandera de aparición sigue desactivada.
        var game = Enter(Scene(3, new WaitAction(1), new ParallelMovementAction([Walk("PLAYER", 1), Walk("ranger", 1)]),
            new GiveItemAction((ushort)ItemId.Potion, 1)));
        Finish(game);
        Assert.Contains("ranger", game.Events!.Snapshot.LastResult);
        Assert.Contains(game.Events.MovementSignals, s => s.Kind == "RequestCancelled" && s.ObjectId == "PLAYER");
        CheckRecovery(game, 3);
    }

    [Fact]
    public void InvalidGroupsAndWaitsFailValidation()
    {
        var guide = Walk("guide", 1);
        var issues = Validate(Scene(3, new ParallelMovementAction([guide, guide]),
            new ParallelMovementAction([guide]), new WaitAction(0), new WaitAction(3601),
            new ParallelMovementAction([guide, Walk("missing", 1)]), guide with { StartDelayTicks = -1 }));
        Assert.Contains(issues, e => e.Code == "movement-duplicate");
        Assert.Contains(issues, e => e.Code == "movement-group");
        Assert.Contains(issues, e => e.Code == "movement-actor");
        Assert.Contains(issues, e => e.Code == "movement-path");
        Assert.Equal(2, issues.Count(e => e.Code == "wait-duration"));
    }
}
