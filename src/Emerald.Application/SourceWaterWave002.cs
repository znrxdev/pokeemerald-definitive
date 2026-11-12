namespace Emerald.Application;

/// <summary>Native logical frames of Task_Intro and Wave_Main for an ordinary water encounter.</summary>
public static class SourceWaterWave002
{
    public const int Width = 240, Height = 160;
    public const int IntroTicks = 48, ScanlineTicks = 35, Duration = IntroTicks + ScanlineTicks + 1;
    public const byte IntroGray5 = 11;

    public static bool Applies(CampaignBattleSnapshot battle, bool trainer) =>
        !trainer && SourceWaterIntro002.Applies(battle) && battle.OpponentLevel < battle.PlayerLevel;

    public static int GrayBlend(int tick)
    {
        if (tick is < 0 or >= IntroTicks) throw new ArgumentOutOfRangeException(nameof(tick));
        int phase = tick % 16;
        return phase < 8 ? (phase + 1) * 2 : (15 - phase) * 2;
    }

    public static int LeftBoundary(int tick, int scanline)
    {
        if (tick is < 0 or >= ScanlineTicks) throw new ArgumentOutOfRangeException(nameof(tick));
        if (scanline is < 0 or >= Height) throw new ArgumentOutOfRangeException(nameof(scanline));
        // WIN0H leaves pixels from this x to the right edge visible.
        int angle = tick * 16 + scanline * 4;
        return Math.Clamp((tick + 1) * 8 + CaptureVisual006.Sin(angle, 40), 0, Width);
    }
}
