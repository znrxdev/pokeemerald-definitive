using Emerald.Content;
using Emerald.Core;
using Emerald.Forge.Core;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class AcroTerrainTests
{
    private static NativeProject Project(NativeTerrain terrain)
    {
        var cells = new NativeTerrain[30];
        cells[2 * 6 + 2] = terrain;
        var map = new NativeMap("MAP_TRICKS", "Tricks", 6, 5, "test", new(2, 3),
            cells, [new("ground", false, Enumerable.Repeat("tile", 30).ToArray())])
        {
            AllowCycling = true,
            Elevations = Enumerable.Repeat((byte)3, 30).ToArray()
        };
        return new(NativeContentJson.SchemaVersion, "acro-test", "Acro test",
            [new("test", "test.png", "Synthetic fixture", [new("tile", 0, 0)])], [map]);
    }

    private static TraversalSession Start(NativeTerrain terrain, ItemId? item)
    {
        var project = Project(terrain);
        Assert.Empty(NativeContentValidation.Validate(project, _ => ForgePng.Write(new(16, 16, new byte[1024]))));
        var content = NativeWorldAdapter.Adapt(project, new string('a', 64));
        var game = new TraversalSession(content.Maps, "MAP_TRICKS", 2, 3, Facing.Up,
            eventContent: content.Events, gameState: ApplicationGameState.Empty(1));
        if (item is { } bike)
        {
            Assert.True(game.GameState.Inventory.TryAdd(bike, 1));
            Assert.True(game.TryToggleBike(bike));
        }
        return game;
    }

    [Theory]
    [InlineData(null, false, false)]
    [InlineData(ItemCatalog.MachBike, true, false)]
    [InlineData(ItemCatalog.AcroBike, false, false)]
    [InlineData(ItemCatalog.AcroBike, true, true)]
    public void BumpySlopeRequiresAnAcroHop(ItemId? item, bool trickHeld, bool crosses)
    {
        var game = Start(NativeTerrain.BumpySlope, item);
        for (int tick = 0; tick < TraversalSession.AcroHopDelay; tick++) game.Tick(null, trickHeld);
        Assert.Equal(trickHeld && item == ItemCatalog.AcroBike, game.AcroHopping);
        for (int tick = 0; tick < 8; tick++) game.Tick(Facing.Up, trickHeld);
        Assert.Equal(crosses ? 2 : 3, game.Snapshot.Y);
        if (crosses)
        {
            Assert.False(game.TryToggleBike(ItemCatalog.AcroBike));
            game.Tick(null, false);
            Assert.True(game.AcroWheelie);
            Assert.False(game.AcroHopping);
            var loaded = game.CreateGameSaveCandidate(GameSaveSerializer.Decode(GameSaveSerializer.Encode(game)));
            Assert.Equal(NativeBikeKind.Acro, loaded.MountedBike);
            Assert.True(loaded.AcroWheelie);
            Assert.False(loaded.AcroHopping);
        }
    }

    [Theory]
    [InlineData(NativeTerrain.VerticalBikeRail, true)]
    [InlineData(NativeTerrain.HorizontalBikeRail, false)]
    [InlineData(NativeTerrain.IsolatedVerticalBikeRail, false)]
    public void RailRequiresTheCorrectAxisAndMode(NativeTerrain terrain, bool crosses)
    {
        var game = Start(terrain, ItemCatalog.AcroBike);
        for (int tick = 0; tick < 8; tick++) game.Tick(Facing.Up);
        Assert.Equal(crosses ? 2 : 3, game.Snapshot.Y);
    }

    [Fact]
    public void AcroSideHopEntersAnIsolatedRailWithoutChangingFacing()
    {
        var project = Project(NativeTerrain.Walk);
        project.Maps[0].Terrain[3 * 6 + 3] = NativeTerrain.IsolatedVerticalBikeRail;
        var content = NativeWorldAdapter.Adapt(project, new string('a', 64));
        var game = new TraversalSession(content.Maps, "MAP_TRICKS", 2, 3, Facing.Up,
            eventContent: content.Events, gameState: ApplicationGameState.Empty(1));
        Assert.True(game.GameState.Inventory.TryAdd(ItemCatalog.AcroBike, 1));
        Assert.True(game.TryToggleBike(ItemCatalog.AcroBike));
        game.Tick(Facing.Right, true);
        Assert.Equal("AcroSideHop", game.Snapshot.Phase);
        for (int tick = 0; tick < 16; tick++) game.Tick(null);
        Assert.Equal(3, game.Snapshot.X);
        Assert.Equal(Facing.Up, game.Snapshot.Facing);
        Assert.Equal(1, game.Snapshot.CompletedSteps);
        Assert.False(game.TryToggleBike(ItemCatalog.AcroBike));
    }

    [Theory]
    [InlineData(0, 0, true)]
    [InlineData(3, 0, true)]
    [InlineData(0, 3, true)]
    [InlineData(4, 0, false)]
    [InlineData(0, 4, false)]
    public void AcroTurnJumpRequiresTwoRecentInputsAndPreservesTheCell(int directionFirst, int buttonFirst, bool jumps)
    {
        var game = Start(NativeTerrain.Walk, ItemCatalog.AcroBike);
        for (int tick = 0; tick < directionFirst; tick++) game.Tick(Facing.Down);
        for (int tick = 0; tick < buttonFirst; tick++) game.Tick(null, true);

        game.Tick(Facing.Down, true);
        Assert.Equal(jumps, game.Snapshot.Phase == "AcroTurnJump");
        if (!jumps)
        {
            for (int tick = 0; tick < 6; tick++) game.Tick(null);
            Assert.Equal(Facing.Down, game.Snapshot.Facing);
            Assert.Equal(0, game.Snapshot.CompletedSteps);
            return;
        }

        Assert.Equal(Facing.Up, game.Snapshot.Facing);
        Assert.NotNull(game.SaveBlockedReason);
        for (int tick = 0; tick < 16; tick++) game.Tick(null);
        Assert.Equal(Facing.Down, game.Snapshot.Facing);
        Assert.Equal(2, game.Snapshot.X);
        Assert.Equal(3, game.Snapshot.Y);
        Assert.Equal(0, game.Snapshot.CompletedSteps);
        Assert.Null(game.SaveBlockedReason);
    }

    [Fact]
    public void FlagDrivenCollisionUsesThePersistentFlagAndTheDeclaredLayer()
    {
        var project = Project(NativeTerrain.Blocked);
        var map = project.Maps[0];
        project = ForgeWorkspace.SetCellVariants(project, map.Id,
            [new(new(2, 2), "puzzle-disabled", true, NativeTerrain.Walk, ["tile"]),
             new(new(2, 2), "switch-on", true, NativeTerrain.Blocked, [null]),
             new(new(2, 2), "switch-on", false, NativeTerrain.Walk, ["tile"])]);
        Assert.Empty(NativeContentValidation.Validate(project, _ => ForgePng.Write(new(16, 16, new byte[1024]))));
        project = NativeContentFiles.Parse<NativeProject>(NativeContentFiles.Encode(project));
        var content = NativeWorldAdapter.Adapt(project, new string('a', 64), scopeProgressToPackage: true);
        var world = new WorldState(map.Id, 2, 3, Facing.Up, content.Maps);
        Assert.Equal(2, world.AuthoredCellVariantIndex(map.Id, 2, 2));
        world.SetFlag(NativeWorldAdapter.FlagKey($"{project.Id}:switch-on"));
        Assert.Equal(1, world.AuthoredCellVariantIndex(map.Id, 2, 2));
        Assert.Equal(WorldMovementResult.BlockedByBoundary, world.Move(Facing.Up));
        world.SetFlag(NativeWorldAdapter.FlagKey($"{project.Id}:puzzle-disabled"));
        Assert.Equal(0, world.AuthoredCellVariantIndex(map.Id, 2, 2));
        Assert.Equal(WorldMovementResult.Moved, world.Move(Facing.Up));
        Assert.Equal((byte)0, world.EffectiveCell(map.Id, 2, 2)!.Collision);
    }
}
