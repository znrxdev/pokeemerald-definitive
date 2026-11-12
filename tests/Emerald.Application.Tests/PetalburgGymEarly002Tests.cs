using System.Text.Json;
using Emerald.MapImport;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class PetalburgGymEarly002Tests
{
    private const string State = "VAR_PETALBURG_GYM_STATE";
    private const string MapId = "MAP_PETALBURG_CITY_GYM";

    private static T Read<T>(string name, JsonSerializerOptions? options = null) =>
        JsonSerializer.Deserialize<T>(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Petalburg002", name)), options)!;

    private static EventContentCatalog Content() =>
        new(Read<SourceEventBundle>("GymEarlyEvents.json", EventContentCatalog.JsonOptions),
            movementEnabled: true, sourceObjectsEnabled: true, sceneServicesEnabled: true);

    [Theory]
    [InlineData(1, 106, 0)]
    [InlineData(7, 106, 2)]
    [InlineData(1, 111, 2)]
    [InlineData(7, 111, 2)]
    public void EarlyGymInteractionsUseOriginalCellsAndReturnControl(int x, int y, int state)
    {
        var map = ImportedWorldAdapter.Adapt(Read<ImportedMap>("Gym.json"));
        var owner = ApplicationGameState.Empty(7);
        var random = owner.RandomState;
        var session = new TraversalSession(new([map]), MapId, (ushort)x, (ushort)y, Facing.Up,
            eventContent: Content(), gameState: owner, diagnosticVariables: new Dictionary<string, int> { [State] = state });
        var events = session.Events!;

        Assert.True(events.Interact(false).Accepted);
        string expected = y == 106 ? "This door appears to be locked\nright now…" : "PETALBURG CITY POKéMON GYM";
        for (int tick = 0; tick < 600 && events.Snapshot.Dialogue is not { TextComplete: true }; tick++)
            session.Tick(null);
        var dialogue = events.Snapshot.Dialogue!;
        Assert.Equal(expected, dialogue.VisibleText);
        Assert.True(events.Confirm(dialogue.ExecutionId, dialogue.Revision).Accepted);
        Assert.False(events.IsActive);
        Assert.Equal("EventCompleted", events.Snapshot.LastResult);
        Assert.Equal(1, events.Snapshot.LockCount);
        Assert.Equal(1, events.Snapshot.ReleaseCount);
        Assert.Equal((MapId, x, y), (session.Snapshot.Map, (int)session.Snapshot.X, (int)session.Snapshot.Y));
        Assert.Equal(state, session.WorldSnapshot.Vars.GetValueOrDefault(State));
        Assert.Equal(random, owner.RandomState);
    }

    [Theory]
    [InlineData("SpeedRoomDoor")]
    [InlineData("AccuracyRoomDoor")]
    public void ClosedDoorProjectionCannotRunWhenNormanUnlocksRooms(string door)
    {
        var catalog = Content();
        var world = new WorldState(MapId, 1, 106);
        var id = "PetalburgCity_Gym_EventScript_" + door;
        foreach (int early in new[] { 0, 1, 2, 3, 4, 5 })
        {
            world.SetVar(State, early);
            Assert.Contains(catalog.GetExecutable(id, world).Operations,
                op => op.Code == EventOpCode.Message && op.Argument == "PetalburgCity_Gym_Text_DoorAppearsLocked");
        }
        world.SetVar(State, 6);
        Assert.Throws<NotSupportedException>(() => catalog.GetExecutable(id, world));
    }
}
