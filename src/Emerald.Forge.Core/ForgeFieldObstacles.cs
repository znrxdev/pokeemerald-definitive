using Emerald.Content;

namespace Emerald.Forge.Core;

public static partial class ForgeWorkspace
{
    public static NativeProject PlaceRockObstacle(NativeProject project, string mapId, string id, NativePoint at,
        string? graphics = null, string? tile = null)
    {
        var map = Map(project, mapId);
        string eventId = id + "-smash";
        if (!NativeContentValidation.IsId(id) || !NativeContentValidation.IsId(eventId))
            throw new ArgumentException("Use a valid actor ID with room for the -smash suffix.");
        if (!NativeContentValidation.IsWalkable(map, at) || map.Spawn == at ||
            map.Actors.Any(actor => actor.Id.Equals(id, StringComparison.OrdinalIgnoreCase) || actor.At == at) ||
            map.Warps.Any(warp => warp.At == at) || (map.StepTriggers ?? []).Any(trigger => trigger.At == at) ||
            map.Events.Any(entry => entry.Id.Equals(eventId, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("Choose an empty walkable tile and unused actor and event IDs.");

        if ((graphics is null) == (tile is null))
            throw new ArgumentException("Choose exactly one campaign sprite or tileset tile.");
        if (graphics is not null && (!NativeContentValidation.IsId(graphics) ||
            !graphics.StartsWith("OBJ_EVENT_GFX_", StringComparison.Ordinal) || graphics.Length == "OBJ_EVENT_GFX_".Length))
            throw new ArgumentException("Choose a campaign sprite ID.");
        if (tile is not null && (map.CampaignBase is not null || !Tileset(project, map.Tileset).Tiles.Any(art => art.Id == tile)))
            throw new ArgumentException("Choose a tile in the map tileset. Adapted campaign maps require a campaign sprite.");

        var obstacle = new NativeActor(id, at, NativeFacing.Down, tile, eventId)
        {
            CampaignGraphics = graphics,
            VisibleWhen = new NativeActorVisibility(eventId, false) { ResetOnExit = true }
        };
        NativeAction[] clear = [new CloseDialogueAction(), new SetFlagAction(eventId)];
        var prompt = new ChoiceAction("Break this rock?",
            [new NativeChoiceOption("break", "Yes", clear), new NativeChoiceOption("leave", "No", [])], "leave");
        var access = new AllCondition([new HasBadgeCondition(3), new FieldMoveCondition(FieldMove.RockSmash)]);
        var interaction = new NativeEvent(eventId,
            [new IfAction(access, [prompt], [new SayAction("A rock blocks the path. ROCK SMASH is required.")])]);
        return ReplaceMap(project, map with { Actors = [.. map.Actors, obstacle], Events = [.. map.Events, interaction] });
    }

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
