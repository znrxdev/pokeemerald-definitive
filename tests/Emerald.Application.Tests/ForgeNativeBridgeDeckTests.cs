using Emerald.Content;
using Emerald.World;
using Xunit;
using MapPosition = Emerald.World.MapPosition;

namespace Emerald.Application.Tests;

public sealed class ForgeNativeBridgeDeckTests
{
    private const string BridgeMapId = "MAP_FORGE_BRIDGE";

    [Fact]
    public void DeckPreservesWalkElevationAndSaveAcrossBothApproaches()
    {
        var project = Project();
        Assert.Empty(NativeContentValidation.Validate(project, ReadAsset));
        var decoded = NativeContentFiles.Parse<NativeProject>(NativeContentFiles.Encode(project));
        var native = NativeWorldAdapter.Adapt(decoded, new string('a', 64));
        var deck = native.Maps.Find(BridgeMapId)!.Cell(2, 1)!;
        Assert.Equal(TerrainRules.BridgeDeckBehavior, deck.Behavior);
        Assert.Equal((0, 3), ((int)deck.Collision, deck.Elevation));
        Assert.False(SourceSurfRules002.IsSurfable(deck.Behavior));
        Assert.False(SourceSurfRules002.HasWaterEncounters(deck.Behavior));

        var game = new TraversalSession(native.Maps, BridgeMapId, 1, 1, Facing.Right);
        Step(game, Facing.Right);
        Assert.Equal(new MapPosition(BridgeMapId, 2, 1), game.WorldSnapshot.Position);
        Assert.Equal(3, game.Snapshot.Elevation);
        Assert.False(game.IsSurfing002);

        var restored = game.CreateGameSaveCandidate(game.CaptureGameSave());
        Assert.Equal(game.WorldSnapshot.Position, restored.WorldSnapshot.Position);
        Assert.Equal(3, restored.Snapshot.Elevation);
        Assert.False(restored.IsSurfing002);
        Step(restored, Facing.Right);
        Assert.Equal(new MapPosition(BridgeMapId, 3, 1), restored.WorldSnapshot.Position);
        Step(restored, Facing.Left);
        Step(restored, Facing.Left);
        Assert.Equal(new MapPosition(BridgeMapId, 1, 1), restored.WorldSnapshot.Position);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(15)]
    public void UnsupportedBridgeLevelsFailContentAndMovementChecks(byte elevation)
    {
        var project = Project();
        var map = project.Maps[0];
        map.Elevations![map.Index(new(2, 1))] = elevation;
        Assert.False(NativeContentValidation.IsWalkable(map, new(2, 1)));
        Assert.Contains(NativeContentValidation.Validate(project, ReadAsset), issue =>
            issue.Code == "bridge-deck-elevation" && issue.Location == "maps/MAP_FORGE_BRIDGE/terrain/2,1");

        var world = new WorldState(BridgeMapId, 1, 1, Facing.Right,
            NativeWorldAdapter.Adapt(project, new string('a', 64)).Maps);
        Assert.Equal(WorldMovementResult.BlockedByBoundary, world.Move(Facing.Right));
        Assert.Equal(new MapPosition(BridgeMapId, 1, 1), world.Position);
    }

    [Fact]
    public void OrdinaryDismountTreatsTheDeckAsLandAndRetainsCollision()
    {
        var map = NativeWorldAdapter.Adapt(Project(), new string('a', 64)).Maps.Find(BridgeMapId)!;
        var water = map.Cell(2, 0)!;
        var deck = map.Cell(2, 1)!;
        Assert.Equal(WorldMovementBlockReason.Elevation,
            TerrainRules.Check(water, deck, Facing.Down, 1));
        Assert.Equal(WorldMovementBlockReason.None,
            SourceSurfRules002.Check(water, deck, Facing.Down, 1, WorldTravelMode002.Surfing));
        Assert.Equal(WorldMovementBlockReason.Terrain,
            SourceSurfRules002.Check(water, deck with { Collision = 1 }, Facing.Down, 1, WorldTravelMode002.Surfing));
    }

    private static string Fixture => Path.Combine(AppContext.BaseDirectory, "ForgeCampaign");
    private static byte[] ReadAsset(string path) => NativeContentFiles.ReadImage(Fixture, path);

    private static NativeProject Project()
    {
        var sample = NativeContentFiles.Parse<NativeProject>(File.ReadAllBytes(Path.Combine(Fixture, "native-campaign.json")));
        var tileset = sample.Tilesets[0];
        var map = new NativeMap(BridgeMapId, "Bridge", 5, 3, tileset.Id, new(1, 1),
            [
                NativeTerrain.Blocked, NativeTerrain.Blocked, NativeTerrain.Water, NativeTerrain.Blocked, NativeTerrain.Blocked,
                NativeTerrain.Blocked, NativeTerrain.Walk, NativeTerrain.BridgeDeck, NativeTerrain.Walk, NativeTerrain.Blocked,
                NativeTerrain.Blocked, NativeTerrain.Blocked, NativeTerrain.Blocked, NativeTerrain.Blocked, NativeTerrain.Blocked
            ],
            [new("ground", false, Enumerable.Repeat<string?>(tileset.Tiles[0].Id, 15).ToArray())])
        { Elevations = [0, 0, 1, 0, 0, 0, 3, 3, 3, 0, 0, 0, 0, 0, 0] };
        return sample with { Maps = [map], Trainers = null };
    }

    private static void Step(TraversalSession game, Facing facing)
    {
        long step = game.Snapshot.StepId;
        for (int tick = 0; tick < 24 && game.Snapshot.StepId == step; tick++)
            game.Tick(facing);
        Assert.Equal(step + 1, game.Snapshot.StepId);
        for (int tick = 0; tick < 24 && game.Snapshot.RemainingTicks > 0; tick++)
            game.Tick(null);
        Assert.Equal("Idle", game.Snapshot.Phase);
    }
}
