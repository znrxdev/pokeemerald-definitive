using Godot;
using System.Text.Json;
public sealed class SourceBitmapFont
{
    private sealed record Glyph(int Index,int Width);
    private sealed record Metrics(int Schema,Dictionary<string,Glyph> Glyphs,int X,int Y,int LineHeight);
    private readonly Metrics _metrics=JsonSerializer.Deserialize<Metrics>(Godot.FileAccess.GetFileAsString("res://Dialogue066/metrics.json"))!;
    private readonly Texture2D _font,_lightFont;
    private int[]? _arrowWidths;
    private Glyph GlyphFor(char c)
    {
        if(Emerald.World.SourceTextGlyphs.Index(c) is >=0 and var index)
        {
            if(_arrowWidths is null)
            {
                using var layout=JsonDocument.Parse(Godot.FileAccess.GetFileAsString("res://UiCampaignSource001/layout.json"));
                _arrowWidths=layout.RootElement.GetProperty("Font-normal").GetProperty("Widths").EnumerateArray().Select(v=>v.GetInt32()).ToArray();
            }
            return new(index,_arrowWidths[index]);
        }
        return _metrics.Glyphs.TryGetValue(c.ToString(),out var glyph)?glyph:_metrics.Glyphs["?"];
    }
    public int Measure(string text)=>text.Split('\n').Select(line=>line.Sum(c=>GlyphFor(c).Width)).DefaultIfEmpty().Max();
    public static string[] Wrap(string text, int width, Func<string, int> measure)
    {
        var lines = new List<string>();
        foreach (string paragraph in text.Replace("\f", "\n").Split('\n'))
        {
            string line = "";
            foreach (string word in paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                string candidate = line.Length == 0 ? word : line + " " + word;
                if (measure(candidate) > width)
                {
                    lines.Add(line);
                    line = word;
                }
                else line = candidate;
            }
            lines.Add(line);
        }
        return lines.ToArray();
    }

    public SourceBitmapFont()
    {
        using var image=GD.Load<Texture2D>("res://Dialogue066/normal.png").GetImage();
        // Solo la copia runtime: el blanco de fondo de celda no pertenece a la tinta del glifo.
        for(int y=0;y<image.GetHeight();y++)for(int x=0;x<image.GetWidth();x++)
        {
            var c=image.GetPixel(x,y);
            if(c.R==1&&c.G==1&&c.B==1)image.SetPixel(x,y,Colors.Transparent);
        }
        _font=ImageTexture.CreateFromImage(image);
        // Runtime-only palette for the original white battle prompt; original font resource is unchanged.
        using var light=(Image)image.Duplicate();
        for(int y=0;y<light.GetHeight();y++)for(int x=0;x<light.GetWidth();x++)
        {
            var c=light.GetPixel(x,y);if(c.A>0)light.SetPixel(x,y,c.R<.6f?new Color("f8f8f8"):new Color("406068"));
        }
        _lightFont=ImageTexture.CreateFromImage(light);
    }
    public void Draw(CanvasItem canvas,string text,int left,int top,int maxY=160,bool light=false)
    {
        int x=left,y=top;
        foreach(char c in text)
        {
            if(c=='\n'){x=left;y+=_metrics.LineHeight;continue;}
            var glyph=GlyphFor(c);
            if(y+16<=maxY)canvas.DrawTextureRectRegion(NativePaletteCanvas.Texture(canvas,light?_lightFont:_font),new(x,y,16,16),new(glyph.Index%16*16,glyph.Index/16*16,16,16));x+=glyph.Width;
        }
    }
}
