using Emerald.Content;

namespace Emerald.World;

public sealed record WorldCellVariant(string Flag, bool WhenSet, bool Blocked);

public static partial class NativeWorldAdapter
{
    private static IReadOnlyDictionary<(int X, int Y), WorldCellVariant[]>? AdaptCellVariants(
        NativeMap map, string progressPrefix) =>
        map.CellVariants?.GroupBy(variant => (variant.At.X, variant.At.Y)).ToDictionary(group => group.Key,
            group => group.Select(variant => new WorldCellVariant(FlagKey(progressPrefix + variant.Flag), variant.WhenSet,
                variant.Terrain == NativeTerrain.Blocked)).ToArray());
}
