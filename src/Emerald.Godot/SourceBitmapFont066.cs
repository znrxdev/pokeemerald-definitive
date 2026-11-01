using Godot;
using System.Text.Json;
public sealed class SourceBitmapFont066
{
    private sealed record Glyph(int Index,int Width);
    private sealed record Metrics(int Schema,Dictionary<string,Glyph> Glyphs,int X,int Y,int LineHeight);
    private readonly Metrics _metrics=JsonSerializer.Deserialize<Metrics>(Godot.FileAccess.GetFileAsString("res://Dialogue066/metrics.json"))!;
    private readonly Texture2D _font=GD.Load<Texture2D>("res://Dialogue066/normal.png");
    public void Draw(CanvasItem canvas,string text,int left,int top,int maxY=160)
    {
        int x=left,y=top;
        foreach(char c in text)
        {
            if(c=='\n'){x=left;y+=_metrics.LineHeight;continue;}
            if(!_metrics.Glyphs.TryGetValue(c.ToString(),out var glyph))throw new InvalidDataException("Source font glyph unavailable: "+c);
            if(y<=maxY)canvas.DrawTextureRectRegion(_font,new(x,y,16,16),new(glyph.Index%16*16,glyph.Index/16*16,16,16));x+=glyph.Width;
        }
    }
}
