using System.Text.Json;
using Emerald.Content;

namespace Emerald.World;

public static partial class NativeWorldAdapter
{
    // La campaña mantiene sus saltos, esperas y operaciones de historia. Forge ofrece los
    // textos propios del mapa y las caminatas contiguas, sin convertir giros en pasos.
    public static NativeCampaignScene? CampaignScene(UnifiedSourceProgram program, EventContentCatalog catalog, string map)
    {
        var walks = new Dictionary<string, MovementSegment[]>(StringComparer.Ordinal);
        var lines = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var operation in program.Operations)
        {
            string id = operation.Argument;
            if (operation.Code == EventOpCode.Message && id.StartsWith(map + "_Text_", StringComparison.Ordinal))
                lines[id] = catalog.Dialogue(id).RawText;
            if (operation.Code != EventOpCode.ApplyMovement || !id.StartsWith(map + "_Movement_", StringComparison.Ordinal) ||
                string.IsNullOrEmpty(operation.Argument2) || walks.ContainsKey(id))
                continue;
            var timed = catalog.Movement(operation.Argument2);
            var steps = timed.Instructions.Where(IsWalk).ToArray();
            if (steps.Length is 0 or > MoveActorAction.MaxSteps) continue;
            int first = Array.FindIndex(timed.Instructions, IsWalk);
            if (!timed.Instructions.Skip(first).Take(steps.Length).All(IsWalk)) continue;
            var directions = steps.Select(step => step.Direction switch
            {
                Facing.Left => NativeFacing.Left, Facing.Right => NativeFacing.Right,
                Facing.Up => NativeFacing.Up, Facing.Down => NativeFacing.Down,
                _ => throw new InvalidDataException($"Invalid direction in {id}.")
            }).ToArray();
            walks.Add(id, new MoveActorAction(operation.Target, directions).Segments);
        }
        return walks.Count > 0 && lines.Count > 0 ? new(lines, walks) : null;
    }

    private static EventOperation CompileStarterSelection() => new(EventOpCode.Special, "ChooseStarter");

    private static bool IsWalk(SourceMovementInstruction step) =>
        step.Command is "walk_left" or "walk_right" or "walk_up" or "walk_down";

    private static void BindScene(NativeMap map, NativeEvent entry, EventContentCatalog catalog,
        List<UnifiedSourceProgram> programs, Dictionary<string, string> revisions, string package, string hash)
    {
        string origin = $"forge://{package}/{map.Id}/{entry.Id}/scene";
        var source = catalog.PrepareScript(entry.CampaignScript!);
        var expected = CampaignScene(source, catalog, map.CampaignBase!);
        var scene = entry.Scene!;
        if (expected is null || !expected.Lines.Keys.ToHashSet().SetEquals(scene.Lines.Keys) ||
            !expected.Walks.Keys.ToHashSet().SetEquals(scene.Walks.Keys))
            throw new InvalidDataException($"{origin}: keep all original dialogue and walk IDs.");

        foreach (var (id, text) in scene.Lines)
            if (!revisions.TryAdd(id, text) && revisions[id] != text)
                throw new InvalidDataException($"{origin}/lines/{id}: conflicting dialogue.");

        var operations = source.Operations.ToArray();
        var locations = Enumerable.Repeat<string?>(origin, operations.Length).ToArray();
        if (entry.Actions is not { Length: 0 })
        {
            if (!ChooseStarterAction.CanUseInLinkedScene(map, entry) || entry.Actions is not [ChooseStarterAction])
                throw new InvalidDataException($"{origin}: unsupported interactive action in a linked scene.");

            // La preparación y la salida del rescate siguen en el programa enlazado.
            // Sustituimos solo la llamada al selector. Los índices de salto se conservan.
            var instruction = CompileStarterSelection();
            var slots = Enumerable.Range(0, operations.Length).Where(index => operations[index] == instruction).ToArray();
            if (slots is not [var slot])
                throw new InvalidDataException($"{origin}: the campaign starter selection slot changed.");
            operations[slot] = instruction;
            locations[slot] = $"forge://{package}/{map.Id}/{entry.Id}/0";
        }
        for (int pc = 0; pc < operations.Length; pc++)
        {
            var op = operations[pc];
            if (op.Code == EventOpCode.Message && scene.Lines.ContainsKey(op.Argument))
                locations[pc] = $"{origin}/lines/{op.Argument}";
            if (op.Code != EventOpCode.ApplyMovement || !scene.Walks.TryGetValue(op.Argument, out var path))
                continue;
            string at = $"{origin}/walks/{op.Argument}";
            locations[pc] = at;
            if (pc + 1 < operations.Length && operations[pc + 1].Code == EventOpCode.WaitMovement)
                locations[pc + 1] = at;

            var original = catalog.Movement(op.Argument2);
            var walk = CompileWalk(MoveActorAction.FromPath(op.Target, path), op.Argument, at, hash);
            int first = Array.FindIndex(original.Instructions, IsWalk);
            int last = Array.FindLastIndex(original.Instructions, IsWalk);
            // Solo la coreografía original está autorizada a cruzar el borde o solaparse.
            // Las variantes del diseñador siempre pasan por las colisiones nativas.
            if (original.Instructions[first..(last + 1)].SequenceEqual(walk.Instructions))
                continue;
            if (op.Target != "PLAYER" && !map.EventActorIds().Contains(op.Target, StringComparer.Ordinal))
                throw new InvalidDataException($"{at}: missing actor '{op.Target}'.");
            if (walk.Instructions.Length != last - first + 1)
                throw new InvalidDataException($"{at}: keep {last - first + 1} tiles to preserve the scene timing.");
            var instructions = original.Instructions.ToArray();
            walk.Instructions.CopyTo(instructions, first);
            var revised = walk with
            {
                Instructions = instructions,
                SegmentLengths = instructions.Length == walk.Instructions.Length ? walk.SegmentLengths : null
            };
            operations[pc] = new(EventOpCode.AuthoredMove, Target: op.Target, Argument2: JsonSerializer.Serialize(revised));
        }
        programs.Add(source with
        {
            Operations = Array.AsReadOnly(operations), ActionSources = Array.AsReadOnly(locations),
            SourcePath = origin, SourceLine = 0, SourceSha256 = hash
        });
    }
}
