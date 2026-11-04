namespace Emerald.Application;

/// <summary>Read-only geometry/frame tables from starter_choose.c. No party,
/// identity, random stream or starter selection is owned by this projection.</summary>
public static class SourceStarterVisual008
{
    private static readonly (int X,int Y)[] Balls=[(60,64),(120,88),(180,64)];
    private static readonly (int X,int Y)[] Hands=[(60,32),(120,56),(180,32)];
    private static readonly (int Frame,int Ticks)[] BallAnimation=
    [(1,4),(0,4),(2,4),(0,4),(1,4),(0,4),(2,4),(0,4),(0,32),
     (1,8),(0,8),(2,8),(0,8),(1,8),(0,8),(2,8),(0,8)];
    public static (int X,int Y) Ball(int selected)=>selected is >=0 and <3?Balls[selected]:
        throw new ArgumentOutOfRangeException(nameof(selected));
    public static (int X,int Y) Hand(int selected,long age)
    {
        if(age<0)throw new ArgumentOutOfRangeException(nameof(age));
        var point=Hands[selected];return(point.X,point.Y+CaptureVisual006.Sin((int)(age*4&255),8));
    }
    public static int BallFrame(long age)
    {
        if(age<0)throw new ArgumentOutOfRangeException(nameof(age));
        int tick=(int)(age%128);
        foreach(var frame in BallAnimation){if(tick<frame.Ticks)return frame.Frame;tick-=frame.Ticks;}
        throw new InvalidOperationException("Starter ball cycle differs from source.");
    }
    public static (int X,int Y,int MonScale,int CircleScale) Reveal(int selected,int tick)
    {
        var point=Ball(selected);int age=Math.Clamp(tick,0,15);
        static int Toward(int current,int target,int distance)=>current+Math.Sign(target-current)*Math.Min(Math.Abs(target-current),distance);
        return(Toward(point.X,120,age*4),Toward(point.Y,64,age*2),16*(age+1),20*(age+1));
    }
}
