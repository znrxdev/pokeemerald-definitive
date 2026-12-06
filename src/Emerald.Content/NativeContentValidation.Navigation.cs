namespace Emerald.Content;

public static partial class NativeContentValidation
{
    private static void ValidateLedges(NativeMap map, string at, Action<string, string, string> error)
    {
        for (int index = 0; index < map.Terrain.Length; index++)
        {
            var (dx, dy) = map.Terrain[index] switch
            {
                NativeTerrain.LedgeRight => (1, 0),
                NativeTerrain.LedgeLeft => (-1, 0),
                NativeTerrain.LedgeUp => (0, -1),
                NativeTerrain.LedgeDown => (0, 1),
                _ => (0, 0)
            };
            if (dx == 0 && dy == 0) continue;
            int x = index % map.Width, y = index / map.Width;
            var approach = new NativePoint(x - dx, y - dy);
            var landing = new NativePoint(x + dx, y + dy);
            if (!IsWalkable(map, approach) || !IsWalkable(map, landing) ||
                !CompatibleLedgeHeight(map.ElevationAt(map.Index(approach)), map.ElevationAt(map.Index(landing))))
                error("ledge-landing", $"{at}/terrain/{x},{y}",
                    "Provide a reachable approach and landing on ordinary ground at compatible heights.");
        }
    }

    private static bool CompatibleLedgeHeight(byte approach, byte landing) =>
        approach != 15 && landing != 15 && (approach == 0 || landing == 0 || approach == landing);
}
