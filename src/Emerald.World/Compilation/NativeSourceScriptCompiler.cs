namespace Emerald.World;

public sealed record UnifiedSourceProgram(string Label, string Backend, string SourcePath, int SourceLine,
    string SourceSha256, IReadOnlyList<EventOperation> Operations, IReadOnlyList<string> UnsupportedCommands)
{
    public IReadOnlyDictionary<string,int>? EntryConditions {get;init;}
    public IReadOnlyDictionary<string,int[]>? EntryDomains {get;init;}
    // Se genera solo al montar acciones de Forge. No forma parte del formato histórico ni de la partida.
    internal IReadOnlyList<string?>? ActionSources { get; init; }
    public string? ActionSource(int pc) =>
        ActionSources is { } sources && pc >= 0 && pc < sources.Count ? sources[pc] : null;
    public bool IsSupported => Operations.Count > 0 && UnsupportedCommands.Count == 0;
}

/// <summary>Single entry point for source event generation. It selects the
/// control-flow lowering when the source block contains real branches/calls;
/// otherwise it preserves the established linear event compiler. Both paths
/// return the same executor-facing operation representation and provenance.</summary>
public static class NativeSourceScriptCompiler
{
    private static readonly string[] FlowCommands = ["goto", "call", "return", "goto_if_", "switch ", "case ", "trainerbattle_no_intro ",
        "hideobjectat ", "showobjectat ", "giveitem ", "checkitem ", "turnobject "];

    public static UnifiedSourceProgram Compile(string label, string? repositoryRoot = null, bool timedMovements = false,IReadOnlyDictionary<string,int>? entryConditions=null,IReadOnlyDictionary<string,int[]>? entryDomains=null)
    {
        var root = SourceTextResolver.FindRepositoryRoot(repositoryRoot ?? Directory.GetCurrentDirectory());
        if (label == SourceQuestionnaireLowering.Entry)
        {
            if (entryConditions is not null || entryDomains is not null)
                throw new NotSupportedException("The questionnaire uses its source branches without entry fixtures.");
            return SourceQuestionnaireLowering.Compile(root);
        }
        if (label == SourceTelevisionLowering.Entry)
        {
            if (entryConditions is not null || entryDomains is not null)
                throw new NotSupportedException("The ordinary television profile validates its source context.");
            return SourceTelevisionLowering.Compile(root);
        }
        if (label == SourceItemBallLowering.Entry)
        {
            if (entryConditions is not null || entryDomains is not null)
                throw new NotSupportedException("Item-ball operands belong to the selected original template, not an entry fixture.");
            return SourceItemBallLowering.Compile(root);
        }
        var flow = entryDomains is not null||entryConditions is{Count:>0}||HasControlFlow(label, root);
        if (flow)
        {
            var program = NativeSourceControlFlowCompiler.Compile(label, root, timedMovements,entryConditions,entryDomains);
            return new(program.Label, entryDomains is not null?SourceEntryDomains.Backend:entryConditions is{Count:>0}?entryConditions.Keys.Any(k=>k.StartsWith("FLAG_",StringComparison.Ordinal))?"control-flow-constraints-v2":"control-flow-constraints-v1":"control-flow", program.SourcePath, program.SourceLine,
                program.SourceSha256, program.Operations, program.UnsupportedCommands){EntryConditions=entryConditions,EntryDomains=entryDomains};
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
                // Assembly labels are aliases/entry points, not terminators.
                // The flow backend already preserves their fallthrough edge.
                if (active && System.Text.RegularExpressions.Regex.IsMatch(trimmed,@"^[A-Za-z_][A-Za-z0-9_]*:{1,2}(?:\s*@.*)?$"))
                    return true;
                if (active && System.Text.RegularExpressions.Regex.IsMatch(trimmed, @"^trainerbattle_single\s+[^@]*,[^@]*,[^@]*,"))
                    return true;
                if (active && FlowCommands.Any(command => trimmed.StartsWith(command, StringComparison.Ordinal))) return true;
                if (active && (trimmed=="end" || trimmed.StartsWith("end @",StringComparison.Ordinal))) return false;
            }
        }
        return false;
    }
}
