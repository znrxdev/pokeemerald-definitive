namespace Emerald.Application;

public sealed record PcCursorPoint005(int X, int Y, bool Flipped);

public static partial class SourcePcVisualRules005
{
    public static PcCursorPoint005 CursorPoint(string area,int position,bool holding) => area switch
    {
        "Box" when position is >=0 and <30 => new(100+position%6*24,32+position/6*24,false),
        "Party" when position==0 => new(104,52,false),
        "Party" when position is >0 and <6 => new(152,4+(position-1)*24,false),
        "Party" when position==6 => new(152,132,false),
        "Title" when position==0 => new(162,12,false),
        "Buttons" when position is 0 or 1 => new(120+position*88,holding?8:14,true),
        _ => throw new ArgumentOutOfRangeException(nameof(position),"Invalid PC cursor location.")
    };

    public static int CursorSteps(string fromArea,int from,string toArea,int to) =>
        CursorWrap(fromArea,from,toArea,to) != (0,0) ? 12 : 6;

    private static (int X,int Y) CursorWrap(string fromArea,int from,string toArea,int to)
    {
        if(fromArea=="Box"&&toArea=="Box"&&from/6==to/6)
        {
            if(from%6==0&&to%6==5)return(-1,0);
            if(from%6==5&&to%6==0)return(1,0);
        }
        if(fromArea=="Box"&&from>=24&&toArea=="Buttons")return(0,1);
        if(fromArea=="Buttons"&&toArea=="Box"&&to>=24)return(0,-1);
        return(0,0);
    }

    /// <summary>InitCursorMove Q8 division and UpdateCursorPos; elapsed zero is the initial sprite.</summary>
    public static PcCursorPoint005 CursorFrame(string fromArea,int from,string toArea,int to,bool holding,int elapsed)
    {
        var start=CursorPoint(fromArea,from,holding);
        var end=CursorPoint(toArea,to,holding);
        var wrap=CursorWrap(fromArea,from,toArea,to);
        int steps=CursorSteps(fromArea,from,toArea,to);
        if(elapsed>=steps)return end;
        elapsed=Math.Max(0,elapsed);
        int dx=((end.X+wrap.X*192-start.X)<<8)/steps;
        int dy=((end.Y+wrap.Y*192-start.Y)<<8)/steps;
        int x=((start.X<<8)+dx*elapsed)>>8,y=((start.Y<<8)+dy*elapsed)>>8;
        if(x>256)x-=192;
        if(x<64)x+=192;
        if(y>176)y-=192;
        if(y< -16)y+=192;
        bool flipped=elapsed<steps/2?start.Flipped:end.Flipped;
        return new(x,y,flipped);
    }
}
