using Emerald.Content;

namespace Emerald.World;

public static partial class NativeWorldAdapter
{
    // Solo se convierten las dos ramas sencillas, sin alterar escenas con otras consecuencias.
    public static NativeConditionalDialogue? ConditionalConversation(UnifiedSourceProgram program, EventContentCatalog catalog)
    {
        var ops = program.Operations;
        // Algunos investigadores vuelven a mirar la casilla examinada al cerrar el primer texto.
        bool turnBack = ops.Count == 12 && ops[4].Code == EventOpCode.CloseMessage &&
            ops[5] is { Code: EventOpCode.ApplyMovement, Argument: "Common_Movement_FaceOriginalDirection" } &&
            ops[6] is { Code: EventOpCode.WaitMovement, Target: "LAST_MOVED" };
        if ((!turnBack && ops.Count != 9) || ops is not [
            { Code: EventOpCode.LockAll }, { Code: EventOpCode.FacePlayer, Target: "SELECTED" },
            { Code: EventOpCode.BranchIfFlagSet, Argument: var flag, Target: var target },
            { Code: EventOpCode.Message, Argument: var before, Value: 0 },
            ..,
            { Code: EventOpCode.ReleaseAll }, { Code: EventOpCode.End },
            { Code: EventOpCode.Message, Argument: var after, Value: 0 },
            { Code: EventOpCode.ReleaseAll }, { Code: EventOpCode.End }
        ] || target != (turnBack ? "9" : "6") || !NativeConditionalDialogue.Supports(flag) || before == after)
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
        Revise(operations[^3].Argument, dialogue.After);
        string before = origin + "/before";
        string after = origin + "/after";
        string?[] sources = Enumerable.Repeat<string?>(before, operations.Length).ToArray();
        sources[0] = sources[1] = origin;
        sources[2] = origin + "/flag";
        Array.Fill(sources, after, sources.Length - 3, 3);
        programs.Add(program with
        {
            SourcePath = origin, SourceLine = 0, SourceSha256 = fingerprint,
            Operations = Array.AsReadOnly(operations),
            ActionSources = Array.AsReadOnly(sources)
        });

        void Revise(string id, string text)
        {
            if (!revisions.TryAdd(id, text) && revisions[id] != text)
                throw new InvalidDataException($"{origin}: conflicting text for '{id}'.");
        }
    }
}
