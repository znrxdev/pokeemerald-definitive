using Emerald.Content;

namespace Emerald.World;

public static partial class NativeWorldAdapter
{
    // Solo se convierten las dos ramas sencillas, sin alterar escenas con otras consecuencias.
    public static NativeConditionalDialogue? ConditionalConversation(UnifiedSourceProgram program, EventContentCatalog catalog)
    {
        if (program.Operations is not [
            { Code: EventOpCode.LockAll }, { Code: EventOpCode.FacePlayer, Target: "SELECTED" },
            { Code: EventOpCode.BranchIfFlagSet, Argument: var flag, Target: "6" },
            { Code: EventOpCode.Message, Argument: var before, Value: 0 },
            { Code: EventOpCode.ReleaseAll }, { Code: EventOpCode.End },
            { Code: EventOpCode.Message, Argument: var after, Value: 0 },
            { Code: EventOpCode.ReleaseAll }, { Code: EventOpCode.End }
        ] || !NativeConditionalDialogue.Supports(flag) || before == after)
            return null;

        return new(flag, catalog.Dialogue(before).RawText, catalog.Dialogue(after).RawText);
    }

    private static void BindConversation(string map, NativeEvent entry, EventContentCatalog campaign,
        List<UnifiedSourceProgram> programs, Dictionary<string, string> revisions, string package, string fingerprint)
    {
        string origin = $"forge://{package}/{map}/{entry.Id}/conditionalDialogue";
        var program = campaign.PrepareScript(entry.CampaignScript!);
        var dialogue = entry.ConditionalDialogue!;
        if (ConditionalConversation(program, campaign) is null || !NativeConditionalDialogue.Supports(dialogue.Flag))
            throw new InvalidDataException($"{origin}: expected a supported two-branch conversation.");

        // El salto consulta la bandera que ya utiliza la partida, sin prefijo de paquete.
        var operations = program.Operations.ToArray();
        operations[2] = operations[2] with { Argument = dialogue.Flag };
        Revise(operations[3].Argument, dialogue.Before);
        Revise(operations[6].Argument, dialogue.After);
        string before = origin + "/before";
        string after = origin + "/after";
        programs.Add(program with
        {
            SourcePath = origin, SourceLine = 0, SourceSha256 = fingerprint,
            Operations = Array.AsReadOnly(operations),
            ActionSources = Array.AsReadOnly<string?>([origin, origin, origin + "/flag", before, before, before, after, after, after])
        });

        void Revise(string id, string text)
        {
            if (!revisions.TryAdd(id, text) && revisions[id] != text)
                throw new InvalidDataException($"{origin}: conflicting text for '{id}'.");
        }
    }
}
