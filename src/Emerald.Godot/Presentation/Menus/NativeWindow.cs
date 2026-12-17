using Godot;

/// <summary>Original24x24 nine-tile window artwork, drawn at integer logical coordinates.</summary>
public sealed class NativeWindow
{
    private static readonly string[] TransparentKeys=System.Text.Json.JsonSerializer.Deserialize<string[]>(Godot.FileAccess.GetFileAsString("res://Frontend003/window-transparent-keys.json"))??throw new InvalidDataException("Native transparency keys missing");
    private readonly Texture2D[] _frames=Enumerable.Range(1,20).Select(i=>CleanFrame(i)).ToArray();
    private static Texture2D CleanFrame(int index)
    {
        using var image=GD.Load<Texture2D>($"res://Startup001/native-frame-{index}.png").GetImage();
        // Native palette index0 is the transparent padding, not a luminous green outline.
        if(TransparentKeys.Length!=20)throw new InvalidDataException("Native transparency key count mismatch");var key=new Color(TransparentKeys[index-1]);for(int y=0;y<image.GetHeight();y++)for(int x=0;x<image.GetWidth();x++)if(image.GetPixel(x,y)==key)image.SetPixel(x,y,Colors.Transparent);
        return ImageTexture.CreateFromImage(image);
    }
    public void Draw(CanvasItem canvas,Rect2I rectangle,int frame=0)
    {
        if(frame is <0 or >19||rectangle.Size.X<24||rectangle.Size.Y<24)throw new ArgumentOutOfRangeException(nameof(frame));
        var texture = NativePaletteCanvas.Texture(canvas, _frames[frame]);
        for(int y=0;y<3;y++)for(int x=0;x<3;x++)
        {
            int left=x switch{0=>rectangle.Position.X,1=>rectangle.Position.X+8,_=>rectangle.End.X-8};
            int top=y switch{0=>rectangle.Position.Y,1=>rectangle.Position.Y+8,_=>rectangle.End.Y-8};
            int width=x==1?rectangle.Size.X-16:8,height=y==1?rectangle.Size.Y-16:8;
            // Repeat original8px tiles instead of stretching decorative border pixels.
            for(int dy=0;dy<height;dy+=8)for(int dx=0;dx<width;dx+=8)
            {int w=Math.Min(8,width-dx),h=Math.Min(8,height-dy);canvas.DrawTextureRectRegion(texture,new(left+dx,top+dy,w,h),new(x*8,y*8,w,h));}
        }
    }
}
