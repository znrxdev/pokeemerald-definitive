using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class SourceMacroTests
{
    [Fact]
    public void OnlyReachableSwitchesRequireTheReviewedMacroPair()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var map = root.CreateSubdirectory("data/maps/LittlerootTown");
            File.WriteAllText(Path.Combine(map.FullName, "scripts.inc"), """
                Simple::
                 end
                Branch::
                 switch VAR_STORY
                 case 2, Found
                 end
                Found::
                 setflag FLAG_FOUND
                 end
                """);
            Assert.True(NativeSourceControlFlowCompiler.Compile("Simple", root.FullName).IsSupported);

            var macros = root.CreateSubdirectory("asm/macros");
            var path = Path.Combine(macros.FullName, "event.inc");
            const string definitions = """
                .macro switch var:req
                  copyvar VAR_0x8000, \var
                .endm
                .macro case condition:req, dest:req
                  compare VAR_0x8000, \condition
                  goto_if_eq \dest
                .endm
                """;
            File.WriteAllText(path, definitions);
            var branch = NativeSourceControlFlowCompiler.Compile("Branch", root.FullName);
            Assert.True(branch.IsSupported);
            Assert.Equal(EventOpCode.CopyVar, branch.Operations[0].Code);
            Assert.Equal("VAR_0x8000", branch.Operations[0].Argument);
            Assert.Equal(EventOpCode.Compare, branch.Operations[1].Code);
            Assert.Equal(EventOpCode.BranchIfComparison, branch.Operations[2].Code);

            File.WriteAllText(path, definitions.Replace("goto_if_eq", "goto_if_ne"));
            Assert.Throws<NotSupportedException>(() =>
                NativeSourceControlFlowCompiler.Compile("Branch", root.FullName));
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }
}
