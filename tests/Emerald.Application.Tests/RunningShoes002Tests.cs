using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class RunningShoes002Tests
{
    private static TraversalSession Town(int gender, int story, ushort x, ushort y, Facing facing)
    {
        var content = LegalNewGameTests.Content();
        var session = new TraversalSession(content.Maps, "MAP_LITTLEROOT_TOWN", x, y, facing,
            diagnosticVariables: new Dictionary<string, int> { ["VAR_LITTLEROOT_TOWN_STATE"] = story },
            eventContent: content.Events, warpResources: _ => new(true, "source map fixture"),
            startup: new(gender, ["FLAG_RESCUED_BIRCH", "FLAG_HIDE_LITTLEROOT_TOWN_MOM_OUTSIDE"],
                "source story boundary", []), gameState: ApplicationGameState.Empty(123),
            mapScripts: content.Scripts, doors: content.Doors, options: new(TextSpeed.Instant));
        for (int i = 0; i < 10 && session.Lifecycle?.Phase != "Ready"; i++) session.Tick(null);
        Assert.Equal("Ready", session.Lifecycle?.Phase);
        return session;
    }

    [Theory]
    [InlineData(0, 5)]
    [InlineData(1, 14)]
    public void MotherGivesShoesWithSourceDialogueFanfareDoorAndPersistentFlag(int gender, ushort doorX)
    {
        var session = Town(gender, 3, doorX, 10, Facing.Up);
        var mom = Assert.Single(session.Actors, actor => actor.LocalId == "LOCALID_LITTLEROOT_MOM");
        Assert.Equal((doorX, (ushort)9, Facing.Down), (mom.X, mom.Y, mom.Facing));
        var random = session.GameState.RandomState;
        var inventory = session.GameState.Inventory.CaptureCheckpoint104();
        Assert.True(EventProductCommands.Activate(session).Accepted);
        var observed = Settle(session);
        Assert.Contains("LittlerootTown_Text_WearTheseRunningShoes", observed);
        Assert.Contains("LittlerootTown_Text_ExplainRunningShoes", observed);
        Assert.Contains("FLAG_RECEIVED_RUNNING_SHOES", session.WorldSnapshot.Flags);
        Assert.Contains("FLAG_SYS_B_DASH", session.WorldSnapshot.Flags);
        Assert.Contains("FLAG_HIDE_LITTLEROOT_TOWN_MOM_OUTSIDE", session.WorldSnapshot.Flags);
        Assert.Equal(4, session.WorldSnapshot.Vars["VAR_LITTLEROOT_TOWN_STATE"]);
        Assert.Equal(random, session.GameState.RandomState);
        Assert.Equal(inventory.Items, session.GameState.Inventory.Snapshot());
        Assert.DoesNotContain(session.Actors, actor => actor.LocalId == "LOCALID_LITTLEROOT_MOM");
        Assert.Contains(session.Events!.Sounds!.Requests, cue => cue.Identity == "SE_DOOR");
        Assert.False(session.Interact().Accepted);
    }

    [Fact]
    public void StoryBeforeTheGiftKeepsTheMotherHiddenAndCannotRun()
    {
        var session = Town(0, 2, 5, 10, Facing.Up);
        Assert.DoesNotContain(session.Actors, actor => actor.LocalId == "LOCALID_LITTLEROOT_MOM");
        Assert.DoesNotContain("FLAG_SYS_B_DASH", session.WorldSnapshot.Flags);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(0, 1)]
    [InlineData(0, 2)]
    [InlineData(0, 3)]
    [InlineData(0, 4)]
    [InlineData(0, 5)]
    [InlineData(1, 0)]
    [InlineData(1, 1)]
    [InlineData(1, 2)]
    [InlineData(1, 3)]
    [InlineData(1, 4)]
    [InlineData(1, 5)]
    public void SourceCoordinateTriggersWorkForEitherProtagonist(int gender, int trigger)
    {
        var map = LegalNewGameTests.Content().Maps.Find("MAP_LITTLEROOT_TOWN")!;
        var script = "LittlerootTown_EventScript_GiveRunningShoesTrigger" + trigger;
        var cell = Assert.Single(map.CoordEvents, coord => coord.Script == script);
        var entry = new[] { (0, -1, Facing.Down), (0, 1, Facing.Up), (-1, 0, Facing.Right), (1, 0, Facing.Left) }
            .First(offset => map.Cell(cell.X + offset.Item1, cell.Y + offset.Item2) is { Collision: 0 });
        var session = Town(gender, 3, (ushort)(cell.X + entry.Item1), (ushort)(cell.Y + entry.Item2), entry.Item3);
        for (int i = 0; i < TraversalSession.WalkTicks; i++) session.Tick(entry.Item3, true);
        Assert.Equal(script, session.Events!.Snapshot.EventId);
        Assert.Contains("LittlerootTown_Text_WaitPlayer", Settle(session));
        Assert.Contains("FLAG_SYS_B_DASH", session.WorldSnapshot.Flags);
        Assert.Equal(4, session.WorldSnapshot.Vars["VAR_LITTLEROOT_TOWN_STATE"]);
    }

    private static HashSet<string> Settle(TraversalSession session)
    {
        var messages = new HashSet<string>(StringComparer.Ordinal);
        for (int tick = 0; tick < 2400 && session.Events!.IsActive; tick++)
        {
            if (session.Events.Snapshot.Dialogue is { } message)
            {
                messages.Add(message.MessageId);
                EventProductCommands.Activate(session);
            }
            session.Tick(null);
        }
        Assert.False(session.Events!.IsActive);
        Assert.DoesNotContain("EventFailed", session.Events.Snapshot.LastResult, StringComparison.Ordinal);
        Assert.Null(session.SaveBlockedReason);
        return messages;
    }
}
