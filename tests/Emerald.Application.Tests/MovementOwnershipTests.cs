using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class MovementOwnershipTests
{
    private const string Owner = "scene|child";

    private static (WorldState World, NativeMovementScheduler Scheduler, NativeNpcState Actor) Create()
    {
        var cells = Enumerable.Range(0, 3).Select(x => new WorldCell(x, 0, 0x3000, 0, 0, 3, 0, 0)).ToArray();
        var map = new WorldMap("MAP_FIELD", "Field", 3, 1, cells, [], [], [], [], "{}", "{}", "{}");
        var world = new WorldState(map.Id, 2, 0, Facing.Left, new WorldMapCatalogue([map]));
        var registry = new NativeObjectRegistry();
        registry.EnterMap(map.Id, world, [
            new SourceObjectEvent(map.Id, "guide", "guide", 0, 0, Facing.Right, "MOVEMENT_TYPE_FACE_RIGHT", "0", "", "test", "0")
        ]);
        return (world, new NativeMovementScheduler(world, registry), registry.Find("guide")!);
    }

    [Fact]
    public void PrefixCannotTickCancelOrClearAnotherExecutionsRequest()
    {
        var (_, scheduler, _) = Create();
        var request = scheduler.ApplyInPlace(Owner, "guide", Facing.Left, 1);
        Assert.False(scheduler.TryGetActive("scene", request.Token, out _));
        Assert.Equal(NativeMovementOutcome.InvalidTarget, scheduler.TryTick("scene", request.Token).Outcome);
        Assert.Throws<InvalidOperationException>(() => scheduler.Cancel("scene", request.Token));

        scheduler.Tick(Owner, request.Token);
        Assert.False(scheduler.IsComplete("scene", request.Token));
        scheduler.FinishExecution("scene");
        Assert.True(scheduler.IsComplete(Owner, request.Token));
        scheduler.FinishExecution(Owner);
        Assert.False(scheduler.IsComplete(Owner, request.Token));
    }

    [Fact]
    public void CancellationOnlyBlocksTheOwnerUntilCleanup()
    {
        var (_, scheduler, _) = Create();
        var delay = scheduler.ApplyDelay(Owner, "guide", ushort.MaxValue);
        Assert.Throws<InvalidOperationException>(() => scheduler.Apply(Owner, "guide", Facing.Right, 1));
        scheduler.Cancel(Owner, delay.Token);
        Assert.False(scheduler.HasActive("scene"));
        scheduler.CancelExecution("scene");
        Assert.True(scheduler.HasActive(Owner));
        Assert.Throws<InvalidOperationException>(() => scheduler.AdvanceClock(Owner, 1));
        scheduler.CancelExecution(Owner);
        Assert.False(scheduler.HasActive(Owner));

        var next = scheduler.Apply(Owner, "guide", Facing.Right, 1);
        scheduler.AdvanceClock(Owner, 1);
        Assert.True(scheduler.IsComplete(Owner, next.Token));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void BothClocksTransferOccupancyOnceAndRespectThePlayer(bool timed)
    {
        var (world, scheduler, actor) = Create();
        if (timed)
        {
            var step = NativeSourceMovementCompiler.DecodeTimed("walk_right");
            var program = new TimedMovementProgram("WALK", "test/walk", new('0', 64), [step]);
            var request = scheduler.ApplyProgram(Owner, "guide", program);
            for (int tick = 1; tick < step.DurationTicks; tick++)
            {
                scheduler.AdvanceClock(Owner, tick);
                Assert.Equal(0, actor.X);
            }
            scheduler.AdvanceClock(Owner, step.DurationTicks);
            Assert.True(scheduler.IsComplete(Owner, request.Token));
            scheduler.ApplyProgram(Owner, "guide", program);
            Assert.Throws<InvalidOperationException>(() => scheduler.AdvanceClock(Owner, step.DurationTicks + 1));
        }
        else
        {
            var walk = scheduler.Apply(Owner, "guide", Facing.Right, 2);
            Assert.Equal(NativeMovementOutcome.Moved, scheduler.TryTick(Owner, walk.Token).Outcome);
            Assert.Equal(NativeMovementOutcome.BlockedByPlayer, scheduler.TryTick(Owner, walk.Token).Outcome);
        }
        scheduler.CancelExecution(Owner);
        Assert.Equal(1, actor.X);
        Assert.Equal(2, world.Position.X);
        Assert.Equal(WorldMovementResult.BlockedByBoundary, world.Move(Facing.Left));
        Assert.Equal(WorldMovementBlockReason.Object, world.LastMovementBlockReason);
        var retreat = scheduler.Apply(Owner, "guide", Facing.Left, 1);
        scheduler.Tick(Owner, retreat.Token);
        Assert.Equal(WorldMovementResult.Moved, world.Move(Facing.Left));
    }
}
