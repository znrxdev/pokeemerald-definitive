using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class IncomingCallTests
{
    private const string Call = "RustboroCity_Gym_EventScript_RegisterRoxanne";
    private const string Counter = "VAR_ROXANNE_CALL_STEP_COUNTER";
    private const string Received = "FLAG_ENABLE_ROXANNE_MATCH_CALL";

    [Fact]
    public void CountsOnlyCompletedStepsAndRestoresBeforePendingAndAfterTheCall()
    {
        var session = Create("MAP_TYPE_TOWN");
        for (int step = 0; step < 249; step++)
            Walk(session);
        Assert.Equal(249, Steps(session));
        Assert.False(session.Events!.IsActive);

        session = Reload(session);
        Assert.Equal(249, Steps(session));
        Walk(session);
        Assert.Equal(250, Steps(session));
        Assert.False(session.Events!.IsActive);

        session = Reload(session);
        session.Events!.Menus!.OpenField();
        session.Tick(null);
        Assert.False(session.Events.IsActive);
        Assert.Equal(250, Steps(session));
        var menus = session.Events.Menus;
        Assert.True(menus.Handle(menus.Snapshot.Revision, CampaignMenuCommand.Cancel));

        var position = session.WorldSnapshot.Position;
        session.Tick(null);
        Assert.Equal(Call, session.Events.Snapshot.EventId);
        Assert.NotNull(session.SaveBlockedReason);
        Assert.False(session.TryCommand(Facing.Right));
        Assert.DoesNotContain(Received, session.WorldSnapshot.Flags);
        for (int tick = 0; tick < 16 && session.Events.IsActive; tick++)
        {
            if (session.Events.CanConfirmDialogue)
                Assert.True(EventProductCommands.Activate(session).Accepted);
            session.Tick(null);
        }
        Assert.Contains(Received, session.WorldSnapshot.Flags);
        Assert.Null(session.SaveBlockedReason);
        Assert.Equal(position, session.WorldSnapshot.Position);

        session = Reload(session);
        Walk(session);
        session.Tick(null);
        Assert.Contains(Received, session.WorldSnapshot.Flags);
        Assert.Equal(250, Steps(session));
        Assert.False(session.Events!.IsActive);
    }

    [Theory]
    [InlineData("MAP_TYPE_INDOOR", true)]
    [InlineData("MAP_TYPE_UNDERGROUND", true)]
    [InlineData("MAP_TYPE_TOWN", false)]
    public void IndoorStepsAndStepsBeforeTheBadgeDoNotCount(string type, bool hasBadge)
    {
        var session = Create(type, hasBadge);
        Walk(session);
        session.Tick(null);
        Assert.Equal(0, Steps(session));
        Assert.False(session.Events!.IsActive);
    }

    private static TraversalSession Reload(TraversalSession session) =>
        session.CreateGameSaveCandidate(GameSaveSerializer.Decode(GameSaveSerializer.Encode(session)));

    private static int Steps(TraversalSession session) => session.WorldSnapshot.Vars.GetValueOrDefault(Counter);

    private static void Walk(TraversalSession session)
    {
        int from = session.Snapshot.X;
        Facing direction = from == 0 ? Facing.Right : Facing.Left;
        for (int tick = 0; tick < 48; tick++)
        {
            var frame = session.Tick(direction);
            if (frame.X != from && frame.RemainingTicks == 0) return;
        }
        throw new InvalidOperationException("Fixture step did not complete.");
    }

    private static TraversalSession Create(string type, bool hasBadge = true)
    {
        const string text = "TestIncomingCall";
        string digest = new('A', 64);
        var speech = new SourceDialogueEntry(1, text, "test/call", 1, digest,
            "Incoming call.", "Incoming call.", []);
        var program = new DataDrivenEventProgram(1, Call, "control-flow", "test/call", 1, digest, [],
            [new(EventOpCode.LockAll), new(EventOpCode.Message, text), new(EventOpCode.SetFlag, Received),
                new(EventOpCode.ReleaseAll), new(EventOpCode.End)]);
        var events = new EventContentCatalog(new(1, [new(Call, program, null)], [speech], digest),
            movementEnabled: true, sceneServicesEnabled: true);
        var cells = Enumerable.Range(0, 2).Select(x => new WorldCell(x, 0, 0x3000, 0, 0, 3, 0, 0)).ToArray();
        var level = new WorldMap("MAP_CALL_FIXTURE", "Call fixture", 2, 1, cells, [], [], [], [],
            $$"""{"map_type":"{{type}}"}""", "{}", "{}");
        string[] flags = hasBadge ? ["FLAG_HAS_MATCH_CALL", "FLAG_BADGE02_GET"] : ["FLAG_HAS_MATCH_CALL"];
        return new(new([level]), level.Id, 0, 0, Facing.Right, eventContent: events,
            startup: new(0, flags, "call-fixture", []), options: new(TextSpeed.Instant));
    }
}
