using Emerald.Forge.Core;
using Emerald.World;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class NativeRescueTests
{
    private const string Id = "Route101_EventScript_StartBirchRescue";
    private const string State = "VAR_ROUTE101_STATE";

    [Theory]
    [InlineData(10)]
    [InlineData(11)]
    public void BothCampaignTilesRunTheAuthoredProgramAndReturnControl(int x)
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "content/authored/hoenn.json")))
            root = root.Parent;
        var source = LegalNewGameTests.Content();
        var project = ForgeWorkspace.Open(Path.Combine(root!.FullName, "content/authored/maps/NorthRoutes/project.json"));
        var stories = project.Project.Maps.SelectMany(map => map.Events)
            .Where(entry => entry.Story is not null).Select(entry => entry.Id).ToHashSet();
        Assert.Contains(Id, stories);
        var history = HistoricalCampaign.Load(
            name => File.ReadAllBytes(Path.Combine(root.FullName, "src/Emerald.Godot/Events", name)), stories);
        Assert.DoesNotContain(history.Merged.Events, entry => entry.Id == Id);
        Assert.DoesNotContain(history.Bundles.SelectMany(bundle => bundle.Events), entry => entry.Id == Id);
        var world = NativeWorldAdapter.Adapt(project.Project, project.Fingerprint, source.Maps.Maps,
            history.CreateCatalog(), scopeProgressToPackage: true);
        Assert.Throws<InvalidOperationException>(() => ForgeWorkspace.RemoveEvent(project.Project, "MAP_ROUTE101", Id));
        var program = world.Events.PrepareScript(Id);
        Assert.StartsWith("forge://", program.SourcePath);
        var previous = source.Events.PrepareScript(Id).Operations;
        Assert.Equal(previous.Where(op => op.Code == EventOpCode.Message).Select(op => op.Argument),
            program.Operations.Where(op => op.Code == EventOpCode.Message).Select(op => op.Argument));
        var walks = program.Operations.Where(op => op.Code == EventOpCode.AuthoredMove).ToArray();
        Assert.Equal(previous.Where(op => op.Code == EventOpCode.ApplyMovement).SelectMany(Steps),
            walks.SelectMany(Steps));

        var avatar = x == 10 ? PlayerAvatar.May : PlayerAvatar.Brendan;
        var session = NewGameSessionFactory.Create(world.Maps, world.Events, new("HOENN", avatar),
            source.Reset, source.Scripts, source.Doors, _ => new(true, "Test campaign resources"),
            new(TextSpeed.Instant), 1, new WorldClock(() => 0));
        var events = session.Events!;
        var plan = new StoryReplay066(avatar, rescue: true);
        for (int i = 0; i < 12000 && events.Snapshot.EventId != Id; i++)
        {
            var decision = plan.Decide(session);
            if (decision.SourceAnswer is { } answer && events.Choice is { } choice)
                events.SelectChoice(choice.ExecutionId, choice.Revision, answer);
            else if (decision.Confirm && events.Clock.Snapshot is not null)
                events.Clock.Confirm();
            else if (decision.Confirm || decision.Interact)
                EventProductCommands.Activate(session);
            var direction = decision.Direction;
            if (session.Snapshot is { Map: "MAP_LITTLEROOT_TOWN", Y: 0, X: 11 } && direction == Facing.Up && x == 10)
                direction = Facing.Left;
            else if (session.Snapshot is { Map: "MAP_LITTLEROOT_TOWN", Y: 0, X: 10 } && x == 10)
                direction = Facing.Up;
            session.Tick(direction);
        }
        int start = events.MovementSignals.Count;
        Assert.Equal(Id, events.Snapshot.EventId);
        Assert.Equal(19, session.Snapshot.Y);
        Assert.False(session.TryCommand(Facing.Up));
        for (int i = 0; i < 900 && events.IsActive; i++)
        {
            Assert.Equal(1, session.WorldSnapshot.Vars[State]);
            Assert.True(events.Snapshot.InputLocked);
            if (events.Snapshot.Dialogue is not null && i % 6 == 5)
                EventProductCommands.Activate(session);
            session.Tick(null);
        }
        Assert.False(events.IsActive, events.Snapshot.LastResult);
        Assert.Equal(2, session.WorldSnapshot.Vars[State]);
        Assert.Equal(x, session.Snapshot.X);
        Assert.Equal(15, session.Snapshot.Y);
        Assert.Equal(walks.Length, events.MovementSignals.Skip(start).Count(signal => signal.Kind == "ProgramCompleted"));
        session.Tick(null);
        Assert.False(events.Snapshot.InputLocked);
        Assert.Null(session.SaveBlockedReason);
        for (int i = 0; i < 24 && session.Snapshot.Y == 15; i++) session.Tick(Facing.Down);
        Assert.Equal(16, session.Snapshot.Y);
        Assert.False(events.IsActive);

        static IEnumerable<(string, SourceMovementInstruction)> Steps(EventOperation op) =>
            TimedMovementProgramCodec.Read(op.Argument2).Instructions.Select(step => (op.Target, step));
    }
}
