using System.Text.Json;

namespace Emerald.World;

/// <summary>Common field vehicle restrictions. Imported maps retain their source permission.</summary>
public static class BikeTravelRules
{
    public static bool AllowsMap(WorldMap map)
    {
        if (map.AllowCycling is { } authored) return authored;
        using var header = JsonDocument.Parse(map.OriginalHeaderJson);
        return header.RootElement.TryGetProperty("allow_cycling", out var cycling) &&
            cycling.ValueKind == JsonValueKind.True;
    }

    public static bool AllowsCell(WorldCell cell, byte elevation) =>
        TerrainRules.SupportsWalking(cell) && TerrainRules.AllowsRunning(cell.Behavior, elevation);

    public static WorldMovementBlockReason Check(WorldCell source, WorldCell destination, Facing direction, byte elevation)
    {
        var ordinary = TerrainRules.Check(source, destination, direction, elevation);
        return ordinary == WorldMovementBlockReason.None &&
            (!AllowsCell(source, elevation) || !AllowsCell(destination, elevation))
            ? WorldMovementBlockReason.UnsupportedMode : ordinary;
    }
}
