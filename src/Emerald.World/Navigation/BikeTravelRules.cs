using System.Text.Json;
using Emerald.Content;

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

    public const int BumpySlope = 0xD1;
    public const int IsolatedVerticalRail = 0xD3;
    public const int IsolatedHorizontalRail = 0xD4;
    public const int VerticalRail = 0xD5;
    public const int HorizontalRail = 0xD6;

    public static bool IsCycling(WorldTravelMode mode) =>
        mode is WorldTravelMode.Cycling or WorldTravelMode.Acro or WorldTravelMode.AcroHop or WorldTravelMode.AcroSideHop;

    public static NativeTerrain? ProjectTerrain(int behavior) => behavior switch
    {
        BumpySlope => NativeTerrain.BumpySlope,
        IsolatedVerticalRail => NativeTerrain.IsolatedVerticalBikeRail,
        IsolatedHorizontalRail => NativeTerrain.IsolatedHorizontalBikeRail,
        VerticalRail => NativeTerrain.VerticalBikeRail,
        HorizontalRail => NativeTerrain.HorizontalBikeRail,
        _ => null
    };

    public static bool AllowsCell(WorldCell cell, byte elevation, WorldTravelMode mode = WorldTravelMode.Cycling) =>
        cell.Collision == 0 && (ProjectTerrain(cell.Behavior) is not null
            ? mode is WorldTravelMode.Acro or WorldTravelMode.AcroHop or WorldTravelMode.AcroSideHop
            : TerrainRules.SupportsWalking(cell) && TerrainRules.AllowsRunning(cell.Behavior, elevation));

    public static WorldMovementBlockReason Check(WorldCell source, WorldCell destination, Facing direction,
        byte elevation, WorldTravelMode mode = WorldTravelMode.Cycling)
    {
        var origin = ProjectTerrain(source.Behavior);
        var arrival = ProjectTerrain(destination.Behavior);
        if (origin is not null || arrival is not null)
        {
            if (!AllowsCell(source, elevation, mode) || !AllowsCell(destination, elevation, mode))
                return WorldMovementBlockReason.UnsupportedMode;
            if (!AllowsDirection(origin, direction, mode, entering: false) ||
                !AllowsDirection(arrival, direction, mode, entering: true))
                return WorldMovementBlockReason.Directional;

            // El pie de la pendiente enlaza dos alturas mediante una casilla de
            // transición (0). Una pendiente de altura fija no permite ese cambio.
            if (origin == NativeTerrain.BumpySlope && source.Elevation == 0)
                elevation = 0;
            if (origin is not null) source = source with { Behavior = 0 };
            if (arrival is not null) destination = destination with { Behavior = 0 };
        }
        var ordinary = TerrainRules.Check(source, destination, direction, elevation);
        return ordinary == WorldMovementBlockReason.None &&
            (!AllowsCell(source, elevation, mode) || !AllowsCell(destination, elevation, mode))
            ? WorldMovementBlockReason.UnsupportedMode : ordinary;
    }

    private static bool AllowsDirection(NativeTerrain? terrain, Facing direction, WorldTravelMode mode, bool entering)
    {
        bool vertical = IsVertical(direction);
        if (mode == WorldTravelMode.AcroSideHop)
        {
            // El salto conserva la orientación. En una barandilla el avance
            // lateral cruza su eje, mientras la bicicleta sigue paralela a él.
            return terrain switch
            {
                NativeTerrain.VerticalBikeRail or NativeTerrain.IsolatedVerticalBikeRail => !vertical,
                NativeTerrain.HorizontalBikeRail or NativeTerrain.IsolatedHorizontalBikeRail => vertical,
                NativeTerrain.BumpySlope => false,
                _ => true
            };
        }
        return terrain switch
        {
            NativeTerrain.BumpySlope => vertical && (!entering || mode == WorldTravelMode.AcroHop),
            NativeTerrain.VerticalBikeRail => vertical,
            NativeTerrain.HorizontalBikeRail => !vertical,
            NativeTerrain.IsolatedVerticalBikeRail => mode == WorldTravelMode.AcroHop && vertical,
            NativeTerrain.IsolatedHorizontalBikeRail => mode == WorldTravelMode.AcroHop && !vertical,
            _ => true
        };
    }

    public static bool CanFaceOnRail(int behavior, Facing direction) => behavior switch
    {
        VerticalRail or IsolatedVerticalRail => IsVertical(direction),
        HorizontalRail or IsolatedHorizontalRail => !IsVertical(direction),
        _ => true
    };

    public static bool IsPerpendicular(Facing facing, Facing direction) => IsVertical(facing) != IsVertical(direction);

    private static bool IsVertical(Facing direction) => direction is Facing.Up or Facing.Down;
}
