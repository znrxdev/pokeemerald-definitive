namespace Emerald.World;

/// <summary>Resolves source map coordinate triggers without embedding story
/// labels in a host. Definitions come from the generated Expansion map
/// catalog; an event is eligible only when its coordinate and source variable
/// condition match the current WorldState. Unsupported source expressions are
/// rejected by the importer and never guessed here.</summary>
public readonly record struct NativeSourceTriggerMatch(
    string Map, ushort X, ushort Y, string Script, string? Variable,
    string? ExpectedValue, string SourceCatalog);

public sealed class NativeSourceMapTriggerRouter
{
    private readonly HashSet<string> _consumed = new(StringComparer.Ordinal);

    public IReadOnlyCollection<string> Consumed => _consumed;

    public NativeSourceTriggerMatch? Resolve(WorldState world)
    {
        ArgumentNullException.ThrowIfNull(world);
        var source = ResolveSource(world);
        if (source is null) return null;
        var (x, y, script, variable, expected) = source.Value;
        var key = Key(world, x, y, script);
        if (_consumed.Contains(key) || world.HasConsumedSourceTrigger(key)) return null;
        return new NativeSourceTriggerMatch(world.CurrentMap, x, y, script, variable, expected,
            $"data/maps/{world.Maps.Find(world.CurrentMap)!.Name}/map.json");
    }

    private static (ushort X, ushort Y, string Script, string? Variable, string? Expected)? ResolveSource(WorldState world)
    {
        var map = world.Maps.Find(world.CurrentMap);
        var candidate = map?.CoordEvents.FirstOrDefault(e => e.X == world.Position.X && e.Y == world.Position.Y && (e.Elevation == 0 || e.Elevation == world.Elevation) && IsVariableEligible(world,e.Variable,e.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        return candidate is null ? null : (checked((ushort)candidate.X),checked((ushort)candidate.Y),candidate.Script,candidate.Variable,candidate.Value.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    public bool TryConsume(NativeSourceTriggerMatch match, WorldState? world = null)
    {
        var key = Key(match.Map, match.X, match.Y, match.Script);
        var added = _consumed.Add(key);
        if (added) world?.TryCommitSourceTrigger(key);
        return added;
    }

    public void RestoreConsumed(IEnumerable<string> keys)
    {
        foreach (var key in keys ?? []) if (!string.IsNullOrWhiteSpace(key)) _consumed.Add(key);
    }

    private static bool IsVariableEligible(WorldState world, string? variable, string? expected)
    {
        if (string.IsNullOrWhiteSpace(variable)) return true;
        if (string.IsNullOrWhiteSpace(expected) || !int.TryParse(expected, out var value)) return false;
        return world.GetVar(variable) == value;
    }

    private static string Key(WorldState world, int x, int y, string script)
        => Key(world.CurrentMap, checked((ushort)x), checked((ushort)y), script);

    private static string Key(string map, ushort x, ushort y, string script)
        => $"{map}:{x},{y}:{script}";
}
