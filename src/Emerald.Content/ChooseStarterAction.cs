namespace Emerald.Content;

/// <summary>Selección inicial y primer rescate mediante el servicio de campaña existente.</summary>
public sealed record ChooseStarterAction : NativeAction
{
    public const string MapId = "MAP_ROUTE101";
    public const string EventId = "Route101_EventScript_BirchsBag";

    public static bool CanUse(NativeMap map, NativeEvent entry) =>
        IsBag(map, entry.Id) && entry.Story is { Step: null };

    public static bool CanUseInLinkedScene(NativeMap map, NativeEvent entry) =>
        IsBag(map, entry.Id) && entry is { CampaignScript: EventId, Story: null, Scene: not null,
            CampaignDialogue: null, PokemonCenter: null, ConditionalDialogue: null };

    public static bool IsBag(NativeMap map, string eventId) =>
        map.Id == MapId && map.CampaignBase == "Route101" && eventId == EventId &&
        map.Actors.Any(actor => actor is { Id: "LOCALID_3", CampaignGraphics: "OBJ_EVENT_GFX_BIRCHS_BAG" } &&
            actor.Event == eventId);
}
