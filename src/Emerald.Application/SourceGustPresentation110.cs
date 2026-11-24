namespace Emerald.Application;

/// <summary>Source callback order for the move, measured from the mon background command.</summary>
public static class SourceGustPresentation110
{
    public const int TornadoStart = 3, TornadoEnd = 72, ImpactStart = 73, ImpactEnd = 83;
    public const int Duration = 124;
    public const string WindSound = "SE_M_GUST", ImpactSound = "SE_M_GUST2";

    public readonly record struct Frame(bool TornadoVisible, int TornadoX, int TornadoY,
        int PaletteRotation, bool ImpactVisible, int TargetX);

    public static Frame At(int tick)
    {
        if (tick is < 0 or >= Duration) throw new ArgumentOutOfRangeException(nameof(tick));
        bool visible = tick is >= TornadoStart and < TornadoEnd;
        int angle = 191 + (tick - TornadoStart + 1) * 5;
        int rotations = Math.Clamp((tick - 2) / 2, 0, 35);
        int shake = tick is >= ImpactStart and < 85 ? ((tick - ImpactStart) / 2 % 2 == 0 ? -1 : 1) : 0;
        return new(visible, visible ? CaptureVisual006.Sin(angle, 32) : 0,
            visible ? CaptureVisual006.Sin(angle + 64, 8) : 0, rotations,
            tick is >= ImpactStart and < ImpactEnd, shake);
    }
}
