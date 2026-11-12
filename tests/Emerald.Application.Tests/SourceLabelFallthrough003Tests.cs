using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class SourceLabelFallthrough003Tests
{
    [Theory]
    [InlineData("Entry::\n setvar VAR_0x8004, 1\nTail::\n setvar VAR_0x8004, 3\n end\n", 3)]
    [InlineData("Entry::\nAlias:\n setvar VAR_0x8004, 7\n end\n", 7)]
    [InlineData("Entry::\n @ comment\nAlias:: @ another entry\n setvar VAR_0x8004, 9\n end\n", 9)]
    public void LabelsDoNotTerminateTheExistingExecutorProgram(string text, int expected)
    {
        var program = Compile(text);
        Assert.Equal("control-flow", program.Backend);
        Assert.True(program.IsSupported, string.Join(',', program.UnsupportedCommands));
        var world = new WorldState("UNIT", 0, 0);
        var executor = new EventScriptExecutor(program.Operations, "fallthrough");
        executor.RunUntilSuspendedOrComplete(() => null, world);
        Assert.Equal(WorldEventPhase.Completed, executor.Context.Phase);
        Assert.Equal(expected, world.GetVar("VAR_0x8004"));
    }

    [Fact]
    public void ExplicitEndDoesNotImportAnUnreachableNextEntry()
    {
        var program = Compile("Entry::\n setvar VAR_0x8004, 1\n end\nOther::\n unavailable_later_operation\n end\n");
        Assert.Equal("linear-event", program.Backend);
        Assert.True(program.IsSupported);
        Assert.DoesNotContain(program.Operations, op => op.Argument.Contains("unavailable"));
    }

    private static UnifiedSourceProgram Compile(string text)
    {
        string root = Path.Combine(Path.GetTempPath(), "SourceFallthrough003", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "data/maps/LittlerootTown"));
        Directory.CreateDirectory(Path.Combine(root, "asm/macros"));
        File.WriteAllText(Path.Combine(root, "data/maps/LittlerootTown/scripts.inc"), text);
        File.WriteAllText(Path.Combine(root, "asm/macros/event.inc"), "@ fixture has no macros\n");
        return NativeSourceScriptCompiler.Compile("Entry", root);
    }
}
