using Emerald.Content;
using Emerald.Core;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class ItemfinderTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RegisteredDetectorIgnoresSignsAndCollectedItemsAndReleasesInput(bool standingOnItem)
    {
        var map = new NativeMap("MAP_SEARCH", "Search", 12, 8, "test", new(2, 3),
            new NativeTerrain[96], [new("ground", false, Enumerable.Repeat("tile", 96).ToArray())])
        {
            InteractPoints = [new("sign", new(2, 2), "notice"),
                new("buried", new(5, 3), "notice", "collected") { DetectableHiddenItem = true }],
            Events = [new("notice", [new EndEventAction()])]
        };
        var project = new NativeProject(1, "search-test", "Search",
            [new("test", "test.png", "Synthetic fixture", [new("tile", 0, 0)])], [map]);
        var content = NativeWorldAdapter.Adapt(project, new string('a', 64));
        var state = ApplicationGameState.Empty(1);
        Assert.True(state.Inventory.TryAdd(ItemId.DowsingMachine, 1));
        state.ToggleRegisteredKeyItem(ItemId.DowsingMachine);
        ushort startX = standingOnItem ? (ushort)5 : (ushort)2;
        var game = new TraversalSession(content.Maps, map.Id, startX, 3, Facing.Up, eventContent: content.Events, gameState: state);
        var events = game.Events!;
        var result = game.UseRegisteredKeyItem();
        Assert.True(result.Accepted, result.Reason);
        if (standingOnItem)
        {
            var observed = new List<Facing>();
            for (int tick = 0; tick < 90 && events.Snapshot.Dialogue is null; tick++)
            {
                game.Tick(null);
                Facing facing = game.Snapshot.Facing;
                if (observed.Count == 0 || observed[^1] != facing) observed.Add(facing);
                Assert.Equal(startX, game.Snapshot.X);
                Assert.Equal(3, game.Snapshot.Y);
            }
            Assert.Equal(new[] { Facing.Right, Facing.Down, Facing.Left, Facing.Up }, observed);
            Assert.Contains("beneath", events.Snapshot.Dialogue!.Text);
        }
        else
        {
            Assert.Equal(Facing.Right, game.Snapshot.Facing);
            Assert.Contains("detected", events.Snapshot.Dialogue!.Text);
        }
        Assert.True(events.Confirm(events.Snapshot.ExecutionId!, events.Snapshot.Dialogue.Revision).Accepted);
        for (int tick = 0; tick < 8; tick++) game.Tick(null);
        Assert.False(events.IsActive);
        Assert.Equal(1, state.Inventory.Count(ItemId.DowsingMachine));
        var world = new WorldState(map.Id, 2, 3, Facing.Up, content.Maps);
        Assert.NotNull(world.FindNearbyHiddenItem());
        world.SetFlag(content.Maps.Find(map.Id)!.InteractPoints.Single(point => point.DetectableHiddenItem).HideWhenFlag!);
        Assert.Null(world.FindNearbyHiddenItem());
    }
}
