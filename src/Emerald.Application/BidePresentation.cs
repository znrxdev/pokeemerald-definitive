namespace Emerald.Application;

/// <summary>Battle playback for Bide, composed from integrated palette, hit and sound resources.</summary>
public static class BidePresentation
{
    public const int ChargeTicks = 35, ReleaseTicks = 87;
    public const string ChargeSound = "SE_M_HARDEN", ImpactSound = "SE_M_COMET_PUNCH";
    public static IReadOnlyList<int> ChargeCues { get; } = Array.AsReadOnly(new[] { 0, 9 });

    public readonly record struct Impact(int Tick, int X, int Y);
    public readonly record struct Frame(int AttackerX, int TargetX, int Red);
    public static IReadOnlyList<Impact> Impacts { get; } = Array.AsReadOnly(new Impact[]
    {
        new(36, 18, -8), new(41, -18, 8), new(46, -8, -5),
    });

    public static Frame At(bool release, int tick)
    {
        if (!release)
        {
            int phase = tick % 16;
            return new(tick < 32 ? Shake(tick, 1) : 0, 0, (phase <= 8 ? phase : 16 - phase) * 11 / 8);
        }
        int x = tick switch
        {
            < 32 => Shake(tick, 1),
            < 36 => (tick - 31) * 6,
            < 48 => 24 + Shake(tick - 36, 2),
            < 59 => 24,
            < 66 => 24 * (66 - tick) / 7,
            _ => 0,
        };
        int target = tick is >= 36 and < 52 ? Shake(tick - 36, 3) : 0;
        int red = tick < 22 ? tick / 2 : tick < 66 ? 11 : Math.Max(0, (88 - tick) / 2);
        return new(x, target, red);
    }

    private static int Shake(int tick, int pixels) => (tick & 1) == 0 ? pixels : -pixels;
}
