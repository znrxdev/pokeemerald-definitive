using Emerald.Core;

namespace Emerald.Application;

/// <summary>General stat animation task passes used by the opening campaign's X items.</summary>
public readonly record struct SourceStatItemPresentation002(Stat Stat, int Stages)
{
    public const int UsePauseTicks = 48;
    public const int MessageWaitTicks = 64;
    public const int SoundTick = 2;
    private int PeakAlpha => Math.Abs(Stages) > 1 ? 13 : 10;
    private int HoldTicks => Math.Abs(Stages) > 1 ? 30 : 20;
    public int Duration => 4 + PeakAlpha * 4 + HoldTicks;
    public string Sound => Stages > 0 ? "SE_M_STAT_INCREASE" : "SE_M_STAT_DECREASE";

    public (int X, int Y, int Alpha) At(int tick)
    {
        int pass = Math.Clamp(tick - SoundTick, 0, Duration - SoundTick - 2);
        int fadeTicks = PeakAlpha * 2;
        int fadeOutPass = Math.Max(0, pass - fadeTicks - HoldTicks);
        int alpha = Math.Min(PeakAlpha, pass / 2) - fadeOutPass / 2;
        if (tick >= Duration - 1) return (0, 0, 0);
        return Stages > 0 ? (0, pass * 3, alpha) : (64, -pass * 3, alpha);
    }

    public string Message(string pokemon) => $"{pokemon}'s {Stat} " + (Stages switch
    {
        >= 3 => "rose drastically!",
        2 => "rose sharply!",
        1 => "rose!",
        -1 => "fell!",
        -2 => "harshly fell!",
        _ => "severely fell!"
    });

    public static byte BlendChannel(byte animation, byte battler, int alpha)
    {
        int component = ((animation >> 3) * alpha + (battler >> 3) * (16 - alpha)) >> 4;
        return (byte)((component << 3) | (component >> 2));
    }
}
