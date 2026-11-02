using Godot;

/// <summary>Original24x24 nine-tile window artwork, drawn at integer logical coordinates.</summary>
public sealed class NativeWindow001
{
    private readonly Texture2D[] _frames=Enumerable.Range(1,20).Select(i=>GD.Load<Texture2D>($"res://Startup001/native-frame-{i}.png")).ToArray();
    public void Draw(CanvasItem canvas,Rect2I rectangle,int frame=0)
    {
        if(frame is <0 or >19||rectangle.Size.X<24||rectangle.Size.Y<24)throw new ArgumentOutOfRangeException(nameof(frame));
        for(int y=0;y<3;y++)for(int x=0;x<3;x++)
        {
            int left=x switch{0=>rectangle.Position.X,1=>rectangle.Position.X+8,_=>rectangle.End.X-8};
            int top=y switch{0=>rectangle.Position.Y,1=>rectangle.Position.Y+8,_=>rectangle.End.Y-8};
            int width=x==1?rectangle.Size.X-16:8,height=y==1?rectangle.Size.Y-16:8;
            // Repeat original8px tiles instead of stretching decorative border pixels.
            for(int dy=0;dy<height;dy+=8)for(int dx=0;dx<width;dx+=8)
            {int w=Math.Min(8,width-dx),h=Math.Min(8,height-dy);canvas.DrawTextureRectRegion(_frames[frame],new(left+dx,top+dy,w,h),new(x*8,y*8,w,h));}
        }
    }
}
