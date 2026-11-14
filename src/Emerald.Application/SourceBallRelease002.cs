namespace Emerald.Application;

public readonly record struct SourceBallReleaseFrame002(int BallX,int BallY,int BallImage,int BallRotation,
    int ParticleAge,int MonScale,int MonY,int MonPalette,int BackgroundPalette,string? Sound);

/// <summary>Shared native singles ball arc, emerge and palette callbacks.
/// Its local clock begins at the controller's send-out request.</summary>
public sealed class SourceBallRelease002
{
    private readonly record struct FlightFrame(int X,int Y,int Rotation);
    private static readonly (int Mon,int Background)[] Palettes=BuildPalettes();
    private readonly FlightFrame[] _flight;
    private readonly int _throwTick,_firstBall;
    public int OpenTick {get;}
    public int CryTick=>OpenTick+14;
    public int PaletteEndTick=>OpenTick+Palettes.Length;

    public SourceBallRelease002(int delay,int startX,int startY,int targetX,int targetY)
    {
        if(delay<0)throw new ArgumentOutOfRangeException(nameof(delay));
        _throwTick=delay+1;_firstBall=_throwTick+1;
        _flight=BuildFlight(startX,startY,targetX,targetY);
        OpenTick=_firstBall+_flight.Length+1;
    }

    public SourceBallReleaseFrame002 At(int tick)
    {
        if(tick<0)throw new ArgumentOutOfRangeException(nameof(tick));
        int age=tick-OpenTick;
        var ball=_flight[Math.Clamp(tick-_firstBall,0,_flight.Length-1)];
        int image=tick<_firstBall||age>=10?-1:age<0?0:age<5?1:2;
        var palette=age<0?default:Palettes[Math.Min(age,Palettes.Length-1)];
        int scale=age<=0?0:Math.Min(256,0x28+0x12*age);
        int y=age is >0 and <14?(0x1000-288*age)>>8:0;
        return new(ball.X,ball.Y,image,tick>=_firstBall+_flight.Length?0:ball.Rotation,
            age-1,scale,y,palette.Mon,palette.Background,
            tick==_throwTick?"SE_BALL_THROW":age==0?"SE_BALL_OPEN":null);
    }

    private static FlightFrame[] BuildFlight(int startX,int startY,int targetX,int targetY)
    {
        const int steps=25,phaseDelta=0x8000/steps;
        var frames=new List<FlightFrame>{new(startX,startY,0)};
        int remaining=steps,phase=0,slowSteps=0,rotation=0,x=0,y=0;
        // InitAnimLinearTranslation stores the sign in bit0 of an unsigned
        // magnitude. That bit also accumulates; a signed delta differs by a
        // pixel for leftward throws and loses the flag during the slow arc.
        int dx=((Math.Abs(targetX-startX)<<8)/steps)&~1;
        int dy=((Math.Abs(targetY-startY)<<8)/steps)&~1;
        if(targetX<startX)dx|=1;
        if(targetY<startY)dy|=1;
        while(remaining>0)
        {
            if((phase>>8) is >=35 and <80)
            {
                if(slowSteps==0){dx=((dx/3)&~1)|(dx&1);dy=((dy/3)&~1)|(dy&1);}
                x=(x+dx)&0xffff;y=(y+dy)&0xffff;phase+=phaseDelta/3;rotation=(rotation+25)&255;
                if(++slowSteps%3==0)remaining--;
                if((phase>>8)>=80){dx=((dx*3)&~1)|(dx&1);dy=((dy*3)&~1)|(dy&1);}
            }
            else
            {
                x=(x+dx)&0xffff;y=(y+dy)&0xffff;phase+=phaseDelta;remaining--;
                if(slowSteps>0)rotation=(rotation+25)&255;
            }
            frames.Add(new(startX+((dx&1)!=0?-(x>>8):x>>8),
                startY+((dy&1)!=0?-(y>>8):y>>8)+CaptureVisual006.Sin(phase>>8,-30),rotation));
        }
        return frames.ToArray();
    }

    private static (int Mon,int Background)[] BuildPalettes()
    {
        var frames=new List<(int Mon,int Background)>();
        var fade=new SourcePaletteFade005(0,16);
        while(fade.Active){fade.Tick();frames.Add((16,fade.Background));}
        fade=new SourcePaletteFade005(16,0);
        for(int age=0;fade.Active||age<=16;age++)
        {fade.Tick();frames.Add((Math.Max(0,16-age),fade.Background));}
        return frames.ToArray();
    }
}
