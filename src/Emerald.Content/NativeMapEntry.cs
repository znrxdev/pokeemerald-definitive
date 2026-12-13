namespace Emerald.Content;

// Datos de la entrada normal. La restauración utiliza las posiciones de la partida.
public sealed record NativeMapEntry(string? VisitedFlag, NativeEntryPlacement[] Placements,
    NativeEntryVariable[] Variables, NativeAvatarGraphics? AvatarGraphics = null);

public sealed record NativeEntryPlacement(string Actor, NativePoint At, NativeFacing Facing, string UntilFlag);
public sealed record NativeEntryVariable(string Variable, ushort Value, string WhenFlag);
public sealed record NativeAvatarGraphics(string Actor, NativeEntryGraphic ForBrendan, NativeEntryGraphic ForMay);
public sealed record NativeEntryGraphic(ushort Id, string Symbol);

public static partial class NativeContentValidation
{
    public static string? EntryError(NativeMap map)
    {
        if (map.OnTransition is not { } entry) return null;
        if (map.CampaignBase is null || map.Events.Any(e => e?.Id == map.CampaignBase + "_OnTransition"))
            return "Use a campaign map with one transition callback.";
        if (entry.VisitedFlag is { } visited && !IsCatalogId(visited, "FLAG_"))
            return "Use a valid campaign visited flag.";
        if (entry.Placements is not { Length: <= 64 } || entry.Variables is not { Length: <= 64 })
            return "Provide arrays with at most 64 placements and 64 variables.";

        var actors = new HashSet<string>(StringComparer.Ordinal);
        var occupied = new HashSet<NativePoint>();
        foreach (var placement in entry.Placements)
        {
            if (placement is null || !IsId(placement.Actor) || !actors.Add(placement.Actor) ||
                !map.Actors.Any(a => a?.Id == placement.Actor) || !Enum.IsDefined(placement.Facing) ||
                !IsCatalogId(placement.UntilFlag ?? "", "FLAG_"))
                return "Choose a distinct map actor, facing and campaign flag for each placement.";
            if (!IsWalkable(map, placement.At) || !occupied.Add(placement.At) ||
                map.Actors.Any(a => a is not null && a.Id != placement.Actor && a.At == placement.At))
                return $"Choose an unoccupied walkable tile for '{placement.Actor}'.";
        }
        foreach (var variable in entry.Variables)
            if (variable is null || !IsCatalogId(variable.Variable ?? "", "VAR_") ||
                !IsCatalogId(variable.WhenFlag ?? "", "FLAG_"))
                return "Choose a campaign variable and its enabling flag.";

        if (entry.AvatarGraphics is { } graphics &&
            (!map.Actors.Any(a => a is not null && a.Id == graphics.Actor &&
                IsCatalogId(a.CampaignGraphics ?? "", "OBJ_EVENT_GFX_VAR_")) ||
             !IsCatalogId(graphics.ForBrendan?.Symbol ?? "", "OBJ_EVENT_GFX_") ||
             !IsCatalogId(graphics.ForMay?.Symbol ?? "", "OBJ_EVENT_GFX_")))
            return "Choose an actor with a dynamic graphics slot and a graphic for each player avatar.";
        return null;
    }
}
