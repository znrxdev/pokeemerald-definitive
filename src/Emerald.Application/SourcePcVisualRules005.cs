namespace Emerald.Application;

public sealed record PcScreenWindow005(int Left, int Top, int Right, int Bottom, bool White);

/// <summary>fldeff_misc.c computer window registers at increment 20.</summary>
public static partial class SourcePcVisualRules005
{
    public const int ScreenEffectTicks = 13;
    public const int PortraitMosaicTicks = 10;

    public static PcScreenWindow005 ScreenWindow(bool opening, int tick)
    {
        tick = Math.Clamp(tick, 0, ScreenEffectTicks - 1);
        if (opening)
        {
            int halfWidth = Math.Clamp(tick - 1, 0, 6) * 20;
            int halfHeight = Math.Clamp(tick - 7, 0, 4) * 20;
            return new(120 - halfWidth, 80 - halfHeight, 120 + halfWidth,
                Math.Min(160, 81 + halfHeight), tick is >= 1 and < 7);
        }
        int vertical = Math.Clamp(tick - 1, 0, 4) * 20;
        int horizontal = Math.Clamp(tick - 5, 0, 6) * 20;
        return new(horizontal, Math.Min(80, vertical), 240 - horizontal,
            Math.Max(81, 160 - vertical), tick is >= 5 and < 11);
    }

    // SpriteCB_DisplayMonMosaic decrements register 10 to zero once per tick.
    public static int PortraitMosaicSize(int elapsed) =>
        Math.Max(0, 10 - Math.Max(0, elapsed)) + 1;
}
