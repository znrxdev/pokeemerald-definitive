namespace Emerald.World;

public sealed record UnifiedSourceProgram(string Label, string Backend, string SourcePath, int SourceLine,
    string SourceSha256, IReadOnlyList<EventOperation> Operations, IReadOnlyList<string> UnsupportedCommands)
{
    public bool IsSupported => Operations.Count > 0 && UnsupportedCommands.Count == 0;
}

/// <summary>Single entry point for source event generation. It selects the
/// control-flow lowering when the source block contains real branches/calls;
/// otherwise it preserves the established linear event compiler. Both paths
/// return the same executor-facing operation representation and provenance.</summary>
public static class NativeSourceScriptCompiler
{
    private static readonly string[] FlowCommands = ["goto", "call", "return", "goto_if_"];

    public static UnifiedSourceProgram Compile(string label, string? repositoryRoot = null, bool timedMovements = false)
    {
        var root = SourceTextResolver.FindRepositoryRoot(repositoryRoot ?? Directory.GetCurrentDirectory());
        var flow = HasControlFlow(label, root);
        if (flow)
        {
            var program = NativeSourceControlFlowCompiler.Compile(label, root, timedMovements);
            return new(program.Label, "control-flow", program.SourcePath, program.SourceLine,
                program.SourceSha256, program.Operations, program.UnsupportedCommands);
        }
        var linear = NativeSourceEventCompiler.Compile(label, root, timedMovements);
        return new(linear.Label, "linear-event", linear.SourcePath, linear.SourceLine,
            linear.SourceSha256, linear.Operations, linear.UnsupportedCommands);
    }

    private static bool HasControlFlow(string label, string root)
    {
        foreach (var file in NativeSourceMovementCompiler.EnumerateSourceScriptFiles(root))
        {
            var lines = File.ReadAllLines(file); var active = false;
            foreach (var line in lines)
            {
                var trimmed = line.Trim();
                if (trimmed.StartsWith(label + ":", StringComparison.Ordinal)) { active = true; continue; }
                if (active && trimmed.EndsWith("::", StringComparison.Ordinal) && !trimmed.StartsWith("@", StringComparison.Ordinal)) break;
                if (active && FlowCommands.Any(command => trimmed.StartsWith(command, StringComparison.Ordinal))) return true;
            }
        }
        return false;
    }
}
