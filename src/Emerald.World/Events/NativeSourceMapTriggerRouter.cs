using System.Globalization;

namespace Emerald.World;

/// <summary>Resolves source map coordinate triggers without embedding story
/// labels in a host. Definitions come from the generated Expansion map
/// catalog; an event is eligible only when its coordinate and source variable
/// condition match the current WorldState. Unsupported source expressions are
/// rejected by the importer and never guessed here.</summary>
public readonly record struct NativeSourceTriggerMatch(
    string Map, ushort X, ushort Y, string Script, string? Variable,
    string? ExpectedValue, string SourceCatalog);

public static class NativeSourceMapTriggerRouter
{
    public static NativeSourceTriggerMatch? Resolve(WorldState world)
    {
        ArgumentNullException.ThrowIfNull(world);
        var map = world.Maps.Find(world.CurrentMap);
        var position = world.Position;
        var candidate = map?.CoordEvents.FirstOrDefault(entry =>
            entry.X == position.X && entry.Y == position.Y &&
            (entry.Elevation == 0 || entry.Elevation == world.Elevation) &&
            (string.IsNullOrWhiteSpace(entry.Variable) || world.GetVar(entry.Variable) == entry.Value));
        if (candidate is null)
            return null;

        var match = new NativeSourceTriggerMatch(world.CurrentMap, position.X, position.Y,
            candidate.Script, candidate.Variable, candidate.Value.ToString(CultureInfo.InvariantCulture),
            $"data/maps/{map!.Name}/map.json");
        return world.HasConsumedSourceTrigger(Key(match)) ? null : match;
    }

    public static bool TryConsume(NativeSourceTriggerMatch match, WorldState world) =>
        world.TryCommitSourceTrigger(Key(match));

    private static string Key(NativeSourceTriggerMatch match) =>
        $"{match.Map}:{match.X},{match.Y}:{match.Script}";
}
