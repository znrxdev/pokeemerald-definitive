using System.Text.Json.Serialization;

namespace Emerald.Content;

public sealed record NativeCellVariant(NativePoint At, string Flag,
    [property: JsonRequired] bool WhenSet, NativeTerrain Terrain, string?[] Tiles);

public static partial class NativeContentValidation
{
    private static void ValidateCellVariants(NativeMap map, HashSet<string> tiles, string path,
        Action<string, string, string> error)
    {
        if (map.CellVariants is not { } variants) return;
        if (variants.Length > 256)
        {
            error("cell-variant-count", path + "/cellVariants", "Use at most 256 cells with variants.");
            return;
        }

        var seen = new HashSet<(NativePoint At, string Flag, bool WhenSet)>();
        for (int index = 0; index < variants.Length; index++)
        {
            string at = $"{path}/cellVariants/{index}";
            if (variants[index] is not { } variant || !map.Contains(variant.At) || !seen.Add((variant.At, variant.Flag, variant.WhenSet)) ||
                variant.At == map.Spawn || map.Terrain[map.Index(variant.At)] is not (NativeTerrain.Walk or NativeTerrain.Blocked) ||
                variant.Terrain is not (NativeTerrain.Walk or NativeTerrain.Blocked) ||
                (variant.Terrain != NativeTerrain.Walk || map.Terrain[map.Index(variant.At)] != NativeTerrain.Walk) &&
                    ((map.Actors ?? []).Any(actor => actor is not null && actor.At == variant.At) ||
                     (map.StepTriggers ?? []).Any(trigger => trigger is not null && trigger.At == variant.At)) ||
                (map.InteractPoints ?? []).Any(point => point is not null && point.At == variant.At))
            {
                error("cell-variant-position", at, "Choose an ordinary floor or blocked cell. Actors and step triggers require walkable terrain in every state.");
                continue;
            }

            if (!IsId(variant.Flag))
                error("cell-variant-flag", at, "Provide a package-local event flag.");
            if (variant.Tiles is null || variant.Tiles.Length != map.Layers?.Length ||
                variant.Tiles.Any(tile => tile is not null && !tiles.Contains(tile)))
                error("cell-variant-tiles", at, "Supply one valid tile or null for each visual layer in order.");
        }
    }
}
