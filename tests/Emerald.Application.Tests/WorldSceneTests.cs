using Emerald.Core;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class WorldSceneTests
{
    [Fact]
    public void RestoreChecksAllPlotsBeforePublishingAndOwnsItsCopy()
    {
        var world = new WorldState("TEST", 0, 0);
        world.MarkFreshNewGame();
        world.InitializeBerryTimeOrigin(42);
        var scene = world.CaptureSceneState() with { InitialBerryTimeOfDay = 0, SavedMusic = "MUS_TEST" };
        var planted = new BerryTreeState(3, BerryStage.Planted, 180, 0, 0, 0, false, 100, 0);
        scene.BerryPlots[^1] = planted with { MinutesUntilNextStage = 0 };
        Assert.Throws<InvalidDataException>(() => world.RestoreSceneState(scene));
        Assert.Equal(42, world.BerryTimeOriginMinutes);
        Assert.Null(world.SavedMusic);
        scene.BerryPlots[^1] = planted;
        Assert.Equal(BerryTreeState.Empty, world.BerryPlots[^1]);
        world.RestoreSceneState(scene);
        scene.BerryPlots[^1] = BerryTreeState.Empty;
        Assert.Equal(planted, world.CaptureSceneState().BerryPlots[^1]);
        Assert.Equal(0, world.BerryTimeOriginMinutes);
    }

    [Fact]
    public void OpeningTreesMapByIdentityAndRejectDuplicates()
    {
        var plot = BerryCatalog.Plots.First();
        var row = new InitialBerryTree(plot.Key, BerryCatalog.Get(3).Symbol, 5, 2, 720, 100, true);
        var indexed = WorldState.IndexInitialBerryTrees([row]);
        Assert.Equal(BerryCatalog.PlotCount, indexed.Length);
        Assert.Equal(BerryStage.Ripe, indexed[plot.Value].Stage);
        Assert.Single(indexed, tree => tree != BerryTreeState.Empty);
        Assert.Throws<InvalidDataException>(() => WorldState.IndexInitialBerryTrees([row, row]));
        Assert.Throws<InvalidDataException>(() => WorldState.IndexInitialBerryTrees([row with { TreeId = "UNKNOWN" }]));
    }

    [Fact]
    public void CoordinateConsumptionBelongsToTheRestoredWorld()
    {
        var tile = new WorldCell(0, 0, 0x3000, 0, 0, 3, 0, 0);
        var trigger = new WorldCoordEvent(0, 0, 0, 0, "VAR_SCENE", 2, "Arrival", "{}");
        var map = new WorldMap("MAP_FIELD", "Field", 1, 1, [tile], [], [], [], [trigger], "{}", "{}", "{}");
        var world = new WorldState(map.Id, 0, 0, maps: new WorldMapCatalogue([map]));
        Assert.Null(NativeSourceMapTriggerRouter.Resolve(world));
        world.SetVar("VAR_SCENE", 2);
        var before = world.CapturePersistentState();
        var match = Assert.IsType<NativeSourceTriggerMatch>(NativeSourceMapTriggerRouter.Resolve(world));
        Assert.True(NativeSourceMapTriggerRouter.TryConsume(match, world));
        var after = world.CapturePersistentState();
        world.RestorePersistentState(before);
        Assert.Equal(match, NativeSourceMapTriggerRouter.Resolve(world));
        world.RestorePersistentState(after);
        Assert.Null(NativeSourceMapTriggerRouter.Resolve(world));
        Assert.False(NativeSourceMapTriggerRouter.TryConsume(match, world));
    }
}
