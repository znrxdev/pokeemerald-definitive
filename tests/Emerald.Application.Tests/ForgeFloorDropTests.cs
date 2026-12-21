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

    private static TraversalSession Start(bool allowRun, bool ready = true, ushort startX = 1,
        NativeFloorCrossing? crossing = null, int fragileX = 2)
    {
        var source = Project();
        source.Maps[0] = source.Maps[0] with { AllowCycling = true };
        var project = ForgeWorkspace.SetFloorDrop(source, Upper,
            new(new(fragileX, 2), Lower, new(3, 3), allowRun) { Crossing = crossing });
        project = NativeContentFiles.Parse<NativeProject>(NativeContentFiles.Encode(project));
        Assert.Empty(NativeContentValidation.Validate(project, _ => ForgePng.Write(new(16, 16, new byte[16 * 16 * 4]))));
        var content = NativeWorldAdapter.Adapt(project, new string('a', 64));
        return new(content.Maps, Upper, startX, 2, Facing.Right,
            startup: new(0, ["FLAG_SYS_B_DASH"], "test", []), eventContent: content.Events,
            gameState: ApplicationGameState.Empty(1),
            warpResources: _ => ready ? WarpResourceStatus.Available : new(false, "Unavailable"));
    }

    [Theory]
    [InlineData(null, 4, true, false)]
    [InlineData(ItemCatalog.AcroBike, 4, false, false)]
    [InlineData(ItemCatalog.MachBike, 2, false, false)]
    [InlineData(ItemCatalog.MachBike, 4, false, true)]
    public void FragileCrossingRequiresTheDeclaredBikeAndMomentum(ItemId? item, int fragile, bool run, bool crosses)
    {
        var game = Start(false, crossing: new(NativeCrossingMode.Cycling, NativeBikeKind.Mach, 3), fragileX: fragile);
        if (item is { } bike)
        {
            Assert.False(game.TryToggleBike(bike));
            Assert.True(game.GameState.Inventory.TryAdd(bike, 1));
            Assert.True(game.TryToggleBike(bike));
        }
        for (int tick = 0; tick < 96 && game.Snapshot.X <= fragile && game.FloorDropPresentation is null; tick++)
            game.Tick(Facing.Right, run);
        if (crosses)
        {
            Assert.Equal(Upper, game.Snapshot.Map);
            Assert.Equal(fragile + 1, game.Snapshot.X);
            Assert.Equal(3, game.BikeSpeed);
        }
        else
        {
            Assert.Equal(FloorDropStage.Collapse, game.FloorDropPresentation?.Stage);
            Settle(game);
            Assert.Equal(Lower, game.Snapshot.Map);
            Assert.Null(game.MountedBike);
        }
    }

    [Fact]
    public void MountedSaveRestoresOwnershipWithoutMomentumAndStoppingOnFragileGroundFalls()
    {
        var game = Start(false, crossing: new(NativeCrossingMode.Cycling, NativeBikeKind.Mach, 3), fragileX: 4);
        Assert.True(game.GameState.Inventory.TryAdd(ItemCatalog.MachBike, 1));
        Assert.True(game.TryToggleBike(ItemCatalog.MachBike));
        var loaded = game.CreateGameSaveCandidate(GameSaveSerializer.Decode(GameSaveSerializer.Encode(game)));
        Assert.Equal(NativeBikeKind.Mach, loaded.MountedBike);
        Assert.Equal(0, loaded.BikeSpeed);
        for (int tick = 0; tick < 96 && loaded.Snapshot.X < 4; tick++) loaded.Tick(Facing.Right);
        Assert.Equal(4, loaded.Snapshot.X);
        Assert.Equal(3, loaded.BikeSpeed);
        loaded.Tick(null);
        for (int tick = 0; tick < 20 && loaded.FloorDropPresentation is null; tick++) loaded.Tick(null);
        Assert.Equal(FloorDropStage.Collapse, loaded.FloorDropPresentation?.Stage);
        Settle(loaded);
        Assert.Equal(Lower, loaded.Snapshot.Map);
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
