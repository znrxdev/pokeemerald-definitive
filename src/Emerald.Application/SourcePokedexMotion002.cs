namespace Emerald.Application;

public readonly record struct PokedexCarouselPose002(bool Visible,int CenterY,int AffineY);
public readonly record struct PokedexWheelPose002(int CenterX,int CenterY,int Cos,int Sin)
{
    public bool TrySourcePixel(int screenX,int screenY,out int x,out int y)
    {
        int dx=screenX-CenterX,dy=screenY-CenterY;
        // Normal affine OBJ has a fixed 32x32 destination box.
        x=y=0;
        if(dx is < -16 or >=16 || dy is < -16 or >=16)return false;
        x=((Cos*dx+Sin*dy)>>8)+16;
        y=((-Sin*dx+Cos*dy)>>8)+16;
        return x is >=0 and <32 && y is >=0 and <32;
    }
}

/// <summary>Classic source Pokédex sprite callbacks, Q8.8 sine and C signed division.
/// This is transient UI geometry, never acquisition, a clock or RNG owner.</summary>
public static class SourcePokedexMotion002
{
    private static int Sine(int angle)=>CaptureVisual006.Sin(angle,256);
    public static int ArrowOffset(int tick,bool down)
        =>Sine((tick&31)*8+(down?0:128))/64;
    public static PokedexCarouselPose002 Carousel(int rowDelta,int scrollOffset)
    {
        int angle=checked(rowDelta*32+scrollOffset*2);
        if(angle is <=-64 or >=64)return new(false,0,0);
        int cosine=Sine(angle+64);
        return new(true,80+Sine(angle)*76/256,Math.Min(65535,65536/cosine));
    }
    public static int WheelRotation(int selection,int scrollOffset)
        =>(64+checked(selection*16)-scrollOffset)&255;
    public static PokedexWheelPose002 Wheel(int rotation,int half)
    {
        if(half is <0 or >1)throw new ArgumentOutOfRangeException(nameof(half));
        int phase=rotation+half*128,position=phase+64;
        return new(Sine(position+64)*40/256,80+Sine(position)*40/256,
            Sine(phase+64),Sine(phase));
    }
}
