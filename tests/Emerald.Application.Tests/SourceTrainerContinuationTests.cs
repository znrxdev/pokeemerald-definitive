using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class SourceTrainerContinuationTests
{
    [Theory]
    [InlineData(NativeTrainerBattleProgress.Won, "FLAG_VICTORY_BRANCH")]
    [InlineData(NativeTrainerBattleProgress.Skipped, "FLAG_ORDINARY_BRANCH")]
    public void FourthOperandCompilesToAVictoryBranchAndRetainsTheOrdinaryRevisit(
        NativeTrainerBattleProgress outcome, string expectedFlag)
    {
        const string source = """
            TestTrainer_Event::
                trainerbattle_single TRAINER_RICK, TestTrainer_Intro, TestTrainer_Defeat, TestTrainer_AfterWin
                setflag FLAG_ORDINARY_BRANCH
                release
                end

            TestTrainer_AfterWin::
                setflag FLAG_VICTORY_BRANCH
                release
                end
            """;
        var program = Compile(source);
        Assert.True(program.IsSupported, string.Join(", ", program.UnsupportedCommands));
        var data = DataDrivenEventProgramCodec.FromCompiled(program);
        var operations = DataDrivenEventProgramCodec.ToCompiled(data).Operations;
        Assert.Equal(TrainerBattleEntry.WithVictoryScript, operations[0].Value);
        var trainer = new BattleService(NativeTrainerBattleProgress.Pending);
        var host = new RecordingEventHostService();
        var services = new NativeEventServices(new RecordingDialogueService(), host, trainerBattles: trainer);
        var executor = new EventScriptExecutor(operations, "continuation-test");
        executor.RunUntilSuspendedOrComplete(() => null, services: services);
        Assert.Equal(WorldEventPhase.SuspendedForBattle, executor.Context.Phase);
        Assert.Empty(executor.Context.Flags);
        trainer.Progress = outcome;
        executor.RunUntilSuspendedOrComplete(() => null, services: services);
        Assert.Equal(WorldEventPhase.Completed, executor.Context.Phase);
        Assert.Equal(expectedFlag, Assert.Single(executor.Context.Flags));
        Assert.Equal(1, host.LockCount);
        Assert.Equal(1, host.ReleaseCount);
    }

    [Fact]
    public void AnUnresolvedVictoryLabelBlocksTheWholeScript()
    {
        var program = Compile("""
            TestTrainer_Event::
                trainerbattle_single TRAINER_RICK, TestTrainer_Intro, TestTrainer_Defeat, MissingAfterWin
                end
            """);
        Assert.False(program.IsSupported);
        Assert.Contains("missing-label:MissingAfterWin", program.UnsupportedCommands);
    }

    private static UnifiedSourceProgram Compile(string contents)
    {
        var directory = Directory.CreateTempSubdirectory("emerald-event-");
        try
        {
            var map = directory.CreateSubdirectory(Path.Combine("data", "maps", "LittlerootTown"));
            File.WriteAllText(Path.Combine(map.FullName, "scripts.inc"), contents);
            return NativeSourceScriptCompiler.Compile("TestTrainer_Event", directory.FullName);
        }
        finally { directory.Delete(recursive: true); }
    }

    private sealed class BattleService(NativeTrainerBattleProgress progress) : INativeTrainerBattleService098
    {
        public NativeTrainerBattleProgress Progress { get; set; } = progress;
        public NativeTrainerBattleProgress Update(NativeTrainerBattleRequest098 request) => Progress;
        public void Cancel(string executionId) => throw new InvalidOperationException("Unexpected battle cancellation.");
    }
}
