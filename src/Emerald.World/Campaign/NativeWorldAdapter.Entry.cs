using Emerald.Content;

namespace Emerald.World;

public static partial class NativeWorldAdapter
{
    private static SourceMapScriptDefinition? CompileLifecycle(NativeMap map, string package, string fingerprint)
    {
        var conditions = new List<SourceMapConditional>();
        foreach (var entry in map.Events)
        {
            if (entry.Story?.Activation is not { } activation) continue;
            string kind = activation.Phase switch
            {
                ActivationPhase.Warp => "MAP_SCRIPT_ON_WARP_INTO_MAP_TABLE",
                ActivationPhase.Frame => "MAP_SCRIPT_ON_FRAME_TABLE",
                _ => throw new InvalidDataException($"Invalid activation phase for {entry.Id}.")
            };
            conditions.Add(new(kind, activation.Variable, activation.Value, entry.Id));
        }
        if (conditions.Count == 0 && (map.OnTransition is null || map.CampaignBase is not null)) return null;
        SourceMapCallback[] callbacks = map.OnTransition is null ? [] :
            [new("MAP_SCRIPT_ON_TRANSITION", TransitionCallback(map))];
        return new(map.Id, $"forge://{package}/{map.Id}/activation", fingerprint, callbacks, conditions.ToArray());
    }

    // MapLifecycleSession conserva la selección y el orden de callbacks. El mismo
    // identificador resuelve este programa antes que el respaldo histórico.
    private static UnifiedSourceProgram CompileEntry(NativeMap map, NativeMapEntry entry,
        string package, string fingerprint)
    {
        string origin = $"forge://{package}/{map.Id}/onTransition";
        if (NativeContentValidation.EntryError(map) is { } error)
            throw new InvalidDataException($"{origin}: {error}");
        var operations = new List<EventOperation>();
        var sources = new List<string?>();
        void Emit(string path, EventOperation operation)
        {
            operations.Add(operation);
            sources.Add($"{origin}/{path}");
        }

        if (entry.AvatarGraphics is { } graphics)
        {
            string slot = map.Actors.Single(a => a.Id == graphics.Actor).CampaignGraphics!;
            string variable = "VAR_OBJ_GFX_ID_" + slot["OBJ_EVENT_GFX_VAR_".Length..];
            Emit("avatarGraphics", new(EventOpCode.Special, "CheckPlayerGender"));
            void Select(int avatar, NativeEntryGraphic graphic)
            {
                Emit("avatarGraphics", new(EventOpCode.BranchIfNot, "VAR_RESULT", avatar, Address(operations.Count + 2)));
                Emit("avatarGraphics", new(EventOpCode.SetGraphicsVariable, variable, graphic.Id, Argument2: graphic.Symbol));
            }
            Select(0, graphics.ForBrendan);
            Select(1, graphics.ForMay);
        }
        if (entry.VisitedFlag is { } visited)
            Emit("visitedFlag", new(EventOpCode.SetFlag, visited));
        for (int index = 0; index < entry.Placements.Length; index++)
        {
            var placement = entry.Placements[index];
            string path = $"placements/{index}";
            Emit(path, new(EventOpCode.BranchIfFlagSet, placement.UntilFlag, Target: Address(operations.Count + 3)));
            Emit(path, new(EventOpCode.SetObjectPermanentPosition, Value: placement.At.X, Target: placement.Actor,
                Value2: placement.At.Y));
            Emit(path, new(EventOpCode.SetObjectMovementType,
                "MOVEMENT_TYPE_FACE_" + placement.Facing.ToString().ToUpperInvariant(), Target: placement.Actor));
        }
        for (int index = 0; index < entry.Variables.Length; index++)
        {
            var assignment = entry.Variables[index];
            string path = $"variables/{index}";
            Emit(path, new(EventOpCode.BranchIfFlagUnset, assignment.WhenFlag, Target: Address(operations.Count + 2)));
            Emit(path, new(EventOpCode.SetVar, assignment.Variable, assignment.Value));
        }
        Emit("end", new(EventOpCode.End));
        return new(TransitionCallback(map), "forge-native-v1", origin, 0, fingerprint,
            operations.AsReadOnly(), []) { ActionSources = sources.AsReadOnly() };
    }

    private static string TransitionCallback(NativeMap map) => (map.CampaignBase ?? map.Id) + "_OnTransition";
}
