namespace Emerald.World;
public readonly record struct SourceObjectEvent(
    string Map, string LocalId, string GraphicsId, ushort X, ushort Y,
    Facing Facing, string MovementType, string ScriptSymbol, string MessageId,
    string SourcePath, string VisibilityFlag, byte MovementRangeX = 0, byte MovementRangeY = 0,
    string? SourceItem = null)
{
    public bool IsAuthored { get; init; }
    public SourceActorVisibility? AuthoredVisibility { get; init; }
}

public sealed record SourceActorVisibility(string Flag, bool Value);
public enum SourceObjectVisibilityKind : byte { AlwaysVisible, RequiredFlag, Unsupported }
public readonly record struct SourceObjectVisibility(SourceObjectVisibilityKind Kind, bool IsVisible, bool IsSupported, string Reason);
public static class SourceObjectVisibilityPolicy
{
    public static SourceObjectVisibility EvaluateVisibility(SourceObjectEvent definition, WorldState world)
    {
        if (definition.AuthoredVisibility is { } authored)
            return new(SourceObjectVisibilityKind.RequiredFlag, world.HasFlag(authored.Flag) == authored.Value, true,
                $"Authored visibility requires {authored.Flag} = {authored.Value}.");
        // Owner-approved edition choice: keep the rival's decorative ball after
        // the meeting. The native scene still owns its flags and progression;
        // the player's bedroom and collectible item balls retain their rules.
        bool rivalBedroom = world.PlayerGender == 0
            ? definition.Map == "MAP_LITTLEROOT_TOWN_MAYS_HOUSE_2F"
            : definition.Map == "MAP_LITTLEROOT_TOWN_BRENDANS_HOUSE_2F";
        if (rivalBedroom && definition.ScriptSymbol.EndsWith("_EventScript_RivalsPokeBall", StringComparison.Ordinal)
            && definition.VisibilityFlag.EndsWith("_2F_POKE_BALL", StringComparison.Ordinal)
            && world.GetVar("VAR_LITTLEROOT_RIVAL_STATE") >= 3)
            return new(SourceObjectVisibilityKind.AlwaysVisible, true, true, "edition: rival's decorative ball remains after meeting");
        if (string.IsNullOrWhiteSpace(definition.VisibilityFlag) || definition.VisibilityFlag == "0")
            return new(SourceObjectVisibilityKind.AlwaysVisible, true, true, "source flag 0");
        if (definition.VisibilityFlag.StartsWith("FLAG_", StringComparison.Ordinal))
            // Expansion's object-event loader uses !FlagGet(template->flagId):
            // an object is present while its hide/collected flag is clear and
            // is removed after the flag is set.  This polarity is source
            // semantics, not a test convention.
            return new(SourceObjectVisibilityKind.RequiredFlag, !world.HasFlag(definition.VisibilityFlag), true,
                $"visible while {definition.VisibilityFlag} is clear");
        return new(SourceObjectVisibilityKind.Unsupported, false, false,
            $"unsupported visibility predicate '{definition.VisibilityFlag}'");
    }

}
