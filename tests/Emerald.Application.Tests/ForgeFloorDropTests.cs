using Emerald.Content;
using Emerald.Core;
using Emerald.Forge.Core;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class ForgeFloorDropTests
{
    private const string Upper = "MAP_TEST_UPPER";
    private const string Lower = "MAP_TEST_LOWER";

    private static NativeProject Project() => new(NativeContentJson.SchemaVersion, "drop-test", "Drop test",
        [new("test", "test.png", "Synthetic fixture", [new("tile", 0, 0)])],
        [Map(Upper), Map(Lower)]);

    private static NativeMap Map(string id) => new(id, id, 6, 5, "test", new(1, 2),
        new NativeTerrain[30], [new("ground", false, Enumerable.Repeat("tile", 30).ToArray())]);

    private static TraversalSession Start(bool allowRun, bool ready = true, ushort startX = 1)
    {
        var project = ForgeWorkspace.SetFloorDrop(Project(), Upper, new(new(2, 2), Lower, new(3, 3), allowRun));
        project = NativeContentFiles.Parse<NativeProject>(NativeContentFiles.Encode(project));
        Assert.Empty(NativeContentValidation.Validate(project, _ => ForgePng.Write(new(16, 16, new byte[16 * 16 * 4]))));
        var content = NativeWorldAdapter.Adapt(project, new string('a', 64));
        return new(content.Maps, Upper, startX, 2, Facing.Right,
            startup: new(0, ["FLAG_SYS_B_DASH"], "test", []), eventContent: content.Events,
            gameState: ApplicationGameState.Empty(1),
            warpResources: _ => ready ? WarpResourceStatus.Available : new(false, "Unavailable"));
    }

    private static void Settle(TraversalSession game)
    {
        for (int i = 0; i < 100 && game.SaveBlockedReason is not null; i++) game.Tick(null);
        Assert.Null(game.SaveBlockedReason);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SlowEntryFallsAndRecoversInput(bool allowRun)
    {
        var game = Start(allowRun);
        Assert.True(game.TryCommand(Facing.Right));
        for (int i = 0; i < TraversalSession.WalkTicks; i++) game.Tick(null);
        Assert.True(game.WarpSnapshot.InputLocked);
        Assert.NotNull(game.SaveBlockedReason);
        var collapse = Assert.IsType<FloorDropAnimation>(game.FloorDropPresentation);
        Assert.Equal(FloorDropStage.Collapse, collapse.Stage);
        Assert.Equal(new MapPosition(Upper, 2, 2), game.WorldSnapshot.Position);
        for (int tick = 0; tick < collapse.DurationTicks; tick++) game.Tick(Facing.Down);
        var landing = Assert.IsType<FloorDropAnimation>(game.FloorDropPresentation);
        Assert.Equal(FloorDropStage.Landing, landing.Stage);
        Assert.Equal(new MapPosition(Lower, 3, 3), game.WorldSnapshot.Position);
        Assert.NotNull(game.SaveBlockedReason);
        for (int tick = 0; tick < landing.DurationTicks + 1; tick++) game.Tick(Facing.Down);
        Assert.Equal(new MapPosition(Lower, 3, 3), game.WorldSnapshot.Position);
        Assert.Null(game.FloorDropPresentation);
        Assert.True(game.WarpSnapshot.RequiresNeutralInput);
        game.Tick(null);
        Assert.Equal(new MapPosition(Lower, 3, 3), game.WorldSnapshot.Position);
        Assert.True(game.TryCommand(Facing.Down));
    }

    [Fact]
    public void RunningCanCrossButStoppingOnFloorFalls()
    {
        var game = Start(true);
        Assert.True(game.TryCommand(Facing.Right, true));
        for (int i = 0; i < TraversalSession.RunTicks; i++) game.Tick(Facing.Right, true);
        Assert.Equal(new MapPosition(Upper, 2, 2), game.WorldSnapshot.Position);
        Assert.False(game.WarpSnapshot.InputLocked);
        Assert.NotNull(game.SaveBlockedReason);
        Assert.True(game.TryCommand(Facing.Right, true));
        for (int i = 0; i < TraversalSession.RunTicks; i++) game.Tick(Facing.Right, true);
        Assert.Equal(new MapPosition(Upper, 3, 2), game.WorldSnapshot.Position);
        Settle(game);

        var stopped = Start(true);
        Assert.True(stopped.TryCommand(Facing.Right, true));
        for (int i = 0; i < TraversalSession.RunTicks; i++) stopped.Tick(Facing.Right, true);
        stopped.Tick(null);
        Assert.True(stopped.WarpSnapshot.InputLocked);
        Settle(stopped);
        Assert.Equal(Lower, stopped.Snapshot.Map);
    }

    [Fact]
    public void MissingDestinationResourcesReturnToSolidGround()
    {
        var game = Start(false, ready: false);
        Assert.True(game.TryCommand(Facing.Right));
        for (int i = 0; i < TraversalSession.WalkTicks; i++) game.Tick(null);
        Settle(game);
        Assert.Equal(new MapPosition(Upper, 1, 2), game.WorldSnapshot.Position);
        Assert.True(game.TryCommand(Facing.Left));
    }

    [Fact]
    public void APreexistingPositionOnTheDropCanLeaveAfterFailedTransfer()
    {
        var game = Start(false, ready: false, startX: 2);
        game.Tick(null);
        Assert.True(game.WarpSnapshot.InputLocked);
        Settle(game);
        Assert.Equal(new MapPosition(Upper, 2, 2), game.WorldSnapshot.Position);
        Assert.True(game.TryCommand(Facing.Right));
        Settle(game);
        Assert.Equal(new MapPosition(Upper, 3, 2), game.WorldSnapshot.Position);
    }

    [Fact]
    public void AuthoringRejectsSpawnAndUnsafeArrivalAndCanRemoveDrop()
    {
        var project = Project();
        Assert.Throws<ArgumentException>(() => ForgeWorkspace.SetFloorDrop(project, Upper,
            new(new(1, 2), Lower, new(3, 3))));
        Assert.Throws<ArgumentException>(() => ForgeWorkspace.SetFloorDrop(project, Upper,
            new(new(2, 2), Lower, new(10, 10))));
        var added = ForgeWorkspace.SetFloorDrop(project, Upper, new(new(2, 2), Lower, new(3, 3)));
        Assert.Single(ForgeWorkspace.Map(added, Upper).FloorDrops!);
        Assert.Null(ForgeWorkspace.Map(ForgeWorkspace.RemoveFloorDrop(added, Upper, new(2, 2)), Upper).FloorDrops);
    }
}
