namespace Emerald.Application;

/// <summary>Effective Tackle callbacks; frame zero executes monbg. No rule/RNG state.</summary>
public static class SourceTacklePresentation104
{
    public const int SoundTick=11, SplatStart=11, SplatEnd=22, CleanupTick=24;
    // 60Hz source SE track-status model; PCM release tails do not extend the script.
    public const int Duration=38;
    public const string Sound="SE_M_COMET_PUNCH";
    public const int CanvasSize=32,Matrix=372,FirstBlend=12,SecondBlend=8;
    public const int HitFeedbackTicks=34;
    public static int HealthboxYDuringHitFeedback(int tick)
        =>tick<20?(tick%2==0?1:-1):0;
    public static bool TargetVisibleDuringHitFeedback(int tick)
    {
        if(tick is <0 or >=HitFeedbackTicks)throw new ArgumentOutOfRangeException(nameof(tick));
        return tick==0||tick==33||((tick-1)/4)%2==1;
    }
    public readonly record struct Frame(int AttackerX,int TargetX,bool SplatVisible,bool MonBackground,bool BlendEnabled);
    public static Frame At(int tick,int actor)
    {
        if(tick<0||tick>=Duration||actor is <0 or >1)throw new ArgumentOutOfRangeException(nameof(tick));
        int lunge=tick switch
        {
            3=>4,4=>8,5=>12,6 or 7 or 8=>16,9=>12,10=>8,11=>4,_=>0
        };
        int shake=tick is 13 or 14 or 17 or 18?3:0;
        return new(lunge*(actor==0?1:-1),shake,tick>=SplatStart&&tick<SplatEnd,
            tick<CleanupTick,tick>=3&&tick<23);
    }
}

/// <summary>GBA saturating blend. Coefficients are independent (they need not sum to16).</summary>
public static class SourceRgb5Blend104
{
    public static byte Channel(byte first,byte second,int eva,int evb)
    {
        if(eva is <0 or >16||evb is <0 or >16)throw new ArgumentOutOfRangeException(nameof(eva));
        int value=Math.Min(31,((first>>3)*eva+(second>>3)*evb)>>4);
        return (byte)((value<<3)|(value>>2));
    }
}

