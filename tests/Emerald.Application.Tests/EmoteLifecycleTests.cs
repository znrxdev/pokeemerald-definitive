using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class EmoteLifecycleTests
{
    private static (WorldState World, NativeObjectRegistry Objects, WorldEventSession Events)
        Create(params EventOperation[] reactions)
    {
        var program = new UnifiedSourceProgram("Entry", "linear-event", "test/emote", 1, new('a', 64),
            [new(EventOpCode.LockAll), .. reactions, new(EventOpCode.SetFlag, "FLAG_AFTER_REACTION"),
                new(EventOpCode.ReleaseAll), new(EventOpCode.End)], []);
        var content = new EventContentCatalog(new(1,
            [new("Entry", DataDrivenEventProgramCodec.FromCompiled(program), null)], [], new('a', 64)), movementEnabled: true);
        var world = new WorldState("MAP_INSIDE_OF_TRUCK", 2, 2, Facing.Down, LegalNewGameTests.Content().Maps);
        var objects = new NativeObjectRegistry();
        objects.EnterMap(world.CurrentMap, world, [new(world.CurrentMap, "guide", "guide", 2, 1, Facing.Down,
            "MOVEMENT_TYPE_FACE_DOWN", "Entry", "", "test/emote", "0")]);
        return (world, objects, new(world, objects, content));
    }

    [Theory]
    [InlineData("PLAYER")]
    [InlineData("guide")]
    public void WaitUsesTheEffectsOwnSimulationLifetime(string actor)
    {
        var (world, _, events) = Create(new EventOperation(EventOpCode.Emote, "exclamation", 1, actor));
        events.Tick(7, null);
        var start = events.RunMapCallback(world.CurrentMap, "Entry");
        Assert.True(start.Accepted, start.Reason);
        Assert.True(events.Snapshot.InputLocked);
        var pose = Assert.Single(events.Emotes);
        Assert.Equal(actor, pose.ObjectId);
        Assert.Equal(SourceSceneRules066.InitialVelocity, pose.OffsetY);
        long end = pose.StartTick + SourceSceneRules066.ExclamationTicks;
        for (long tick = 8; tick < end; tick++) events.Tick(tick, Facing.Left);
        Assert.Equal(SourceSceneRules066.ExclamationTicks - 1, Assert.Single(events.Emotes).Age);
        Assert.False(world.HasFlag("FLAG_AFTER_REACTION"));
        events.Tick(end, Facing.Left);
        Assert.Empty(events.Emotes);
        Assert.True(world.HasFlag("FLAG_AFTER_REACTION"));
        Assert.False(events.Snapshot.InputLocked);
        Assert.True(events.RequiresNeutralInput);
        events.Tick(end + 1, null);
        Assert.False(events.RequiresNeutralInput);
    }

    [Fact]
    public void OverlapRestartsOnlyTheSameActorAndEndsOnHideOrMapChange()
    {
        var (world, objects, events) = Create(new(EventOpCode.Emote, "exclamation", 0, "guide"),
            new(EventOpCode.Emote, "exclamation"), new(EventOpCode.Emote, "exclamation"));
        Assert.True(events.RunMapCallback(world.CurrentMap, "Entry").Accepted);
        Assert.True(world.HasFlag("FLAG_AFTER_REACTION"));
        Assert.False(events.IsActive);
        Assert.Equal(2, events.Emotes.Count);
        objects.Find("guide")!.SetInvisible(true);
        Assert.Equal("PLAYER", Assert.Single(events.Emotes).ObjectId);
        world.SetPosition("MAP_LITTLEROOT_TOWN", 8, 8);
        events.Tick(1, null);
        Assert.Empty(events.Emotes);
    }

    [Fact]
    public void ReplacementActorDoesNotInheritAReactionAndPlayerReactionExpiresAfterEvent()
    {
        var (world, objects, events) = Create(new(EventOpCode.Emote, "exclamation", 0, "guide"),
            new(EventOpCode.Emote, "exclamation"));
        Assert.True(events.RunMapCallback(world.CurrentMap, "Entry").Accepted);
        Assert.True(objects.RemoveObject(world, "guide"));
        Assert.True(objects.AddObject(world, "guide"));
        Assert.Equal("PLAYER", Assert.Single(events.Emotes).ObjectId);
        events.Tick(SourceSceneRules066.ExclamationTicks, null);
        Assert.Empty(events.Emotes);
    }

    [Fact]
    public void AbortingTheSceneCancelsBothKindsOfReaction()
    {
        var (world, _, events) = Create(new(EventOpCode.Emote, "exclamation", 0, "guide"),
            new(EventOpCode.Emote, "exclamation", 1));
        Assert.True(events.RunMapCallback(world.CurrentMap, "Entry").Accepted);
        Assert.Equal(2, events.Emotes.Count);
        Assert.True(events.DiagnosticAbort(events.Snapshot.ExecutionId!).Accepted);
        Assert.Empty(events.Emotes);
        Assert.False(events.Snapshot.InputLocked);
        Assert.False(world.HasFlag("FLAG_AFTER_REACTION"));
    }

    [Theory]
    [InlineData("missing", "exclamation", "missing")]
    [InlineData("guide", "unsupported", "unsupported")]
    public void InvalidCommandReleasesControlAndNamesTheProblem(string actor, string expression, string diagnostic)
    {
        var (world, _, events) = Create(new EventOperation(EventOpCode.Emote, expression, 1, actor));
        var result = events.RunMapCallback(world.CurrentMap, "Entry");
        Assert.False(result.Accepted);
        Assert.Contains(diagnostic, result.Reason);
        Assert.False(events.Snapshot.InputLocked);
        Assert.Empty(events.Emotes);
        Assert.False(world.HasFlag("FLAG_AFTER_REACTION"));
    }
}
