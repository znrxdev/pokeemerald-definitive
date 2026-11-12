namespace Emerald.Application;

/// <summary>The ordinary field Ripple task, sampled at its logical update boundary.</summary>
public static class SourceWaterRipple002
{
    public const int VerticalMargin = 33, FadeStart = 80, ScanlineTicks = 95;
    public const int Duration = SourceWaterWave002.IntroTicks + ScanlineTicks;
    private static readonly (int Background, int Sprites)[] Fade = BuildFade();

    public static bool Applies(CampaignBattleSnapshot battle, bool trainer) =>
        !trainer && SourceWaterIntro002.Applies(battle) && battle.OpponentLevel >= battle.PlayerLevel;

    public static int VerticalOffset(int tick, int scanline)
    {
        if (tick is < 0 or >= ScanlineTicks) throw new ArgumentOutOfRangeException(nameof(tick));
        if (scanline is < 0 or >= SourceWaterWave002.Height) throw new ArgumentOutOfRangeException(nameof(scanline));
        // Ripple_Main adds 0x180 while the Q8.8 amplitude is at most 0x1FFF.
        int amplitude = (Math.Min(tick, 22) * 0x180) >> 8;
        int angle = ((tick * 0x400 + scanline * 0x180) & 0xFFFF) >> 8;
        return CaptureVisual006.Sin(angle, amplitude);
    }

    public static (int Background, int Sprites) Palette(int tick)
    {
        if (tick is < 0 or >= ScanlineTicks) throw new ArgumentOutOfRangeException(nameof(tick));
        return tick < FadeStart ? (0, 0) : Fade[tick - FadeStart];
    }

    private static (int Background, int Sprites)[] BuildFade()
    {
        var frames = new (int, int)[ScanlineTicks - FadeStart];
        var fade = new SourcePaletteFade005(0, 16, -2);
        for (int tick = 0; tick < frames.Length; tick++)
        {
            fade.Tick();
            frames[tick] = (fade.Background, fade.Sprites);
        }
        return frames;
    }
}
