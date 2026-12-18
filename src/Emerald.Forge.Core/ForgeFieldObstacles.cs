using Emerald.Content;

namespace Emerald.Forge.Core;

public static partial class ForgeWorkspace
{
    // Expand to ordinary editable actors, conditions and actions. No runtime prefab lookup.
    public static NativeProject PlaceCutTree(NativeProject project, string mapId, string id, NativePoint at)
    {
        var map = Map(project, mapId);
        string eventId = id + "-cut";
        if (!NativeContentValidation.IsId(eventId) || !NativeContentValidation.IsId(id))
            throw new ArgumentException("Use a valid actor ID with room for the -cut suffix.");
        if (map.Actors.Any(a => a.Id.Equals(id, StringComparison.OrdinalIgnoreCase) || a.At == at) ||
            map.Events.Any(e => e.Id.Equals(eventId, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("Choose an empty tile and unused actor and event IDs.");

        var tree = new NativeActor(id, at, NativeFacing.Down, null, eventId)
        {
            CampaignGraphics = "OBJ_EVENT_GFX_CUTTABLE_TREE",
            VisibleWhen = new NativeActorVisibility(eventId, false) { ResetOnExit = true }
        };
        NativeAction[] cut =
        [
            new SayAction("{CUT_USER} used CUT!"),
            new CloseDialogueAction(),
            new SetActorVisibleAction(id, false), new WaitAction(5),
            new SetActorVisibleAction(id, true), new WaitAction(5),
            new SetFlagAction(eventId)
        ];
        var prompt = new ChoiceAction("Cut down this tree?",
            [new NativeChoiceOption("cut", "Yes", cut), new NativeChoiceOption("leave", "No", [])], "leave");
        var access = new AllCondition([new HasBadgeCondition(1), new FieldMoveCondition(FieldMove.Cut)]);
        var interaction = new NativeEvent(eventId,
            [new IfAction(access, [prompt], [new SayAction("A small tree blocks the path. It can be cut down.")])]);
        return ReplaceMap(project, map with { Actors = [.. map.Actors, tree], Events = [.. map.Events, interaction] });
    }
}
