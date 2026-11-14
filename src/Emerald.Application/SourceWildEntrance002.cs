using Emerald.Core;

namespace Emerald.Application;

public readonly record struct SourceWildFrame002(int X,int Y,int Palette,int? HealthboxOffset);

/// <summary>Wild singles callbacks, local tick0 at SpriteCB_WildMon.
/// Reuses one front request and never emits a ball release.</summary>
public sealed class SourceWildEntrance002
{
    public const int SlideEnd=120,HealthboxStart=121,ShinyStart=121,CryTick=137,FirstMotion=138;
    public const int PlayerTrainerRestX=80;
    private static readonly int[] Fade=BuildFade();
    private readonly SourceEntryMotion002 _motion;
    public SpeciesId Species {get;}
    public int MotionEnd=>FirstMotion+_motion.Duration;
    public int Duration=>Math.Max(HealthboxStart+23,MotionEnd+1);
    public SourceWildEntrance002(SpeciesId species,uint personality,bool scenes)
    {Species=species;_motion=new(species,false,personality,scenes);}

    public static int PlayerTrainerX(int tick,int slideEnd=SlideEnd)
    {
        if(tick<0||slideEnd<=0)throw new ArgumentOutOfRangeException();
        return PlayerTrainerRestX+240-240*Math.Min(tick,slideEnd)/slideEnd;
    }

    public SourceWildFrame002 At(int tick)
    {
        if(tick<0)throw new ArgumentOutOfRangeException(nameof(tick));
        var (x,y)=_motion.At(tick-FirstMotion);
        int shade=tick<HealthboxStart?10:Fade[Math.Min(tick-HealthboxStart,Fade.Length-1)];
        int? hud=tick<HealthboxStart?null:-Math.Max(0,22-(tick-HealthboxStart))*5;
        return new(-240+Math.Min(SlideEnd,tick)*2+x,y,shade,hud);
    }
    public SourceAffinePose002? AffineAt(int tick)=>_motion.AffineAt(tick-FirstMotion);
    public string? FrameResourceAt(int tick,bool shiny,bool female)=>_motion.FrameResourceAt(tick-CryTick,shiny,female);

    private static int[] BuildFade()
    {
        var frames=new List<int>();var fade=new SourcePaletteFade005(10,0);
        while(fade.Active){fade.Tick();frames.Add(fade.Sprites);}
        return frames.ToArray();
    }
}
