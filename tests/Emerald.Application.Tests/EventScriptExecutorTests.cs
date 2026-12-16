using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class EventScriptExecutorTests
{
    [Fact]
    public void ConfirmationAndChoiceResumeInsideCallWithoutRepeatingTheMessageOrDelay()
    {
        var host = new RecordingEventHostService();
        var dialogue = new RecordingDialogueService();
        var services = new NativeEventServices(dialogue, host);
        var menu = new EventChoiceMenu([new("Finish", 8)], null);
        var executor = new EventScriptExecutor([
            new(EventOpCode.LockAll),
            new(EventOpCode.Compare, "2", Target: "1"),
            new(EventOpCode.CallIfComparison, Value: (int)SourceComparisonOperator.GreaterThan, Target: "5"),
            new(EventOpCode.ReleaseAll),
            new(EventOpCode.End),
            new(EventOpCode.Message, "prompt"),
            new(EventOpCode.Choice) { Menu = menu },
            new(EventOpCode.SetFlag, "wrong-branch"),
            new(EventOpCode.Delay, Value: 2),
            new(EventOpCode.Return)
        ]);
        void Resume(bool confirm, int? choice = null) =>
            executor.RunUntilSuspendedOrComplete(() => null, services: services,
                choiceProvider: _ => choice, confirmationProvider: () => confirm);

        Resume(false);
        Resume(false);
        Assert.Equal(6, executor.ProgramCounter);
        Assert.Null(executor.Context.PendingChoiceMenu);
        Resume(true);
        Assert.Same(menu, executor.Context.PendingChoiceMenu);
        Assert.True(dialogue.IsOpen);
        Resume(true, 0);
        Assert.False(dialogue.IsOpen);
        Assert.Null(executor.Context.PendingChoiceMenu);
        Assert.Equal(WorldEventPhase.SuspendedForDelay, executor.Context.Phase);
        Resume(false);
        Assert.True(host.InputLocked);
        Assert.Equal(1, executor.Context.DelayRemaining);
        Resume(false);
        Assert.Equal(WorldEventPhase.Completed, executor.Context.Phase);
        Assert.Equal(1, host.ReleaseCount);
        Assert.Equal("prompt", Assert.Single(dialogue.History));
        Assert.Empty(executor.Context.Flags);
        Assert.Equal(new[] { 0, 1, 2, 5, 6, 6, 8, 9, 3, 4 }, executor.Context.Trace.Select(t => t.Pc));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void InterruptedBattleReleasesOneOwnerAndRetainsTheFaultLocationOnlyOnFailure(bool failed)
    {
        var host = new RecordingEventHostService();
        var battle = new PendingBattle();
        var services = new NativeEventServices(new RecordingDialogueService(), host) { WildBattles = battle };
        var executor = new EventScriptExecutor([
            new(EventOpCode.AuthoredWildBattle) { WildBattle = new(new(1, 5, true, false, false), 1, null, 1, 1) },
            new(EventOpCode.End)
        ], "session");

        executor.RunUntilSuspendedOrComplete(() => null, services: services);
        Assert.Equal(WorldEventPhase.SuspendedForWildBattle, executor.Context.Phase);
        Assert.True(host.InputLocked);
        if (failed)
            executor.Fail("interrupted", services);
        else
            executor.Cancel("interrupted", services);
        Assert.Equal(failed ? WorldEventPhase.Failed : WorldEventPhase.Cancelled, executor.Context.Phase);
        Assert.Equal(failed ? 0 : 2, executor.ProgramCounter);
        Assert.Equal("session", Assert.Single(battle.Cancellations));
        Assert.Equal(1, host.ReleaseCount);
        Assert.Throws<InvalidOperationException>(() => executor.RunUntilSuspendedOrComplete(() => null, services: services));
    }

    [Theory]
    [InlineData(EventOpCode.Call, 33)]
    [InlineData(EventOpCode.Jump, 4095)]
    public void RecursiveAndLoopingProgramsAreBoundedAndRecoverable(EventOpCode code, int traceLength)
    {
        var executor = new EventScriptExecutor([new(code, "0")]);
        Assert.Throws<InvalidOperationException>(() => executor.RunUntilSuspendedOrComplete(() => null));
        Assert.Equal(traceLength, executor.Context.Trace.Count);
        executor.Fail("limit");
        Assert.Equal(WorldEventPhase.Failed, executor.Context.Phase);
        Assert.Equal(0, executor.ProgramCounter);
    }

    private sealed class PendingBattle : IEventWildBattles
    {
        public List<string> Cancellations { get; } = [];
        public EventWildBattleOutcome Update(string executionId, EventWildBattleRequest request) =>
            EventWildBattleOutcome.Pending;
        public void Cancel(string executionId) => Cancellations.Add(executionId);
    }
}
