using Godot;
using System.Text.Json;

/// <summary>Original Expansion UI pixels and glyph metrics. No system font,
/// invented icon, flattened screenshot of data, or ownership of game state.</summary>
public sealed class SourceMenuArt001
{
    private const string Root="res://UiCampaignSource001/";
    private readonly JsonDocument _layout=JsonDocument.Parse(Godot.FileAccess.GetFileAsString(Root+"layout.json"));
    private readonly JsonDocument _party=JsonDocument.Parse(Godot.FileAccess.GetFileAsString(Root+"party-palette.json"));
    private readonly JsonDocument _scroll=JsonDocument.Parse(Godot.FileAccess.GetFileAsString(Root+"SCROLL-LAYOUT.json"));
    private readonly Dictionary<string,Texture2D> _textures=[];
    private readonly Dictionary<string,Texture2D> _fonts=[];
    private readonly Dictionary<string,(Texture2D Mask,int[] Widths)> _additionalFonts=[];
    private Texture2D? _fieldFrameWithoutWhiteRim008;
    public void RegisterFont(string name,string maskPath,int[] widths)
    {
        if(widths.Length!=512||_additionalFonts.ContainsKey(name))throw new InvalidDataException("Invalid original font extension.");
        _additionalFonts.Add(name,(GD.Load<Texture2D>(maskPath)??throw new InvalidDataException(maskPath),widths));
    }
    public Texture2D Texture(string name)
    {
        if(!_textures.TryGetValue(name,out var texture))
            _textures[name]=texture=GD.Load<Texture2D>(Root+name+".png")??throw new InvalidDataException("Missing original UI asset: "+name);
        return texture;
    }
    public Color Color(string table,int index)
    {
        var row=(table=="Party"?_party.RootElement.GetProperty("Colors"):_layout.RootElement.GetProperty(table))[index];
        return new(row[0].GetInt32()/255f,row[1].GetInt32()/255f,row[2].GetInt32()/255f);
    }
    // Private code points carry reviewed source glyph tokens, never a replacement font.
    private int Index(char c)=>c switch
    {
        '↑'=>0x79,'↓'=>0x7A,'←'=>0x7B,'→'=>0x7C,
        >= '\uE100' and <= '\uE1FF' => c-'\uE000',
        '\'' => 0xB4, // native apostrophe/right-single-quote glyph
        '¥' => 0xB7,
        '\uE034'=>0x34,'\uE053'=>0x53,'\uE054'=>0x54,'\uE077'=>0x77,
        >= '\uE055' and <= '\uE059' => c - '\uE000',
        _=>_layout.RootElement.GetProperty("LatinCharmap").TryGetProperty(c.ToString(),out var index)?index.GetInt32():_layout.RootElement.GetProperty("LatinCharmap").GetProperty("?").GetInt32()
    };
    private int Width(string font,int index)=>_additionalFonts.TryGetValue(font,out var added)?added.Widths[index]:_layout.RootElement.GetProperty("Font-"+font).GetProperty("Widths")[index].GetInt32();
    public int Measure(string text,string font="normal")=>text.Split('\n').Select(line=>line.Sum(c=>Width(font,Index(c)))).DefaultIfEmpty().Max();
    private Texture2D Font(string font,Color foreground,Color shadow)
    {
        string key=font+foreground.ToHtml()+shadow.ToHtml();
        if(_fonts.TryGetValue(key,out var texture))return texture;
        using var image=(_additionalFonts.TryGetValue(font,out var added)?added.Mask:Texture("font-"+font+"-mask")).GetImage();
        for(int y=0;y<image.GetHeight();y++)for(int x=0;x<image.GetWidth();x++)
        {
            var channel=image.GetPixel(x,y);
            image.SetPixel(x,y,channel.A==0?Colors.Transparent:channel.R>0?foreground:shadow);
        }
        return _fonts[key]=ImageTexture.CreateFromImage(image);
    }
    public void Text(CanvasItem canvas,string text,int x,int y,string font,Color foreground,Color shadow,Rect2? clip=null,bool sprite=false)
    {
        int left=x;var texture=NativePaletteCanvas005.Texture(canvas,Font(font,foreground,shadow),sprite);
        foreach(char c in text)
        {
            if(c=='\n'){x=left;y+=16;continue;}
            int index=Index(c);
            int width=Width(font,index);
            var destination=new Rect2(x,y,width,16);
            var visible=clip is {} bounds?destination.Intersection(bounds):destination;
            if(visible.HasArea())
                canvas.DrawTextureRectRegion(texture,visible,
                    new Rect2(new Vector2(index%16*16,index/16*16)+visible.Position-destination.Position,visible.Size));
            x+=width;
        }
    }
    public void Selector(CanvasItem canvas,int x,int y,Color foreground,Color shadow)
        =>canvas.DrawTextureRectRegion(NativePaletteCanvas005.Texture(canvas,Font("narrow",foreground,shadow)),new(x,y,16,16),new(15*16,14*16,16,16));
    public void Glyph(CanvasItem canvas,int index,int x,int y,string font,Color foreground,Color shadow,bool sprite=false)
        =>canvas.DrawTextureRectRegion(NativePaletteCanvas005.Texture(canvas,Font(font,foreground,shadow),sprite),new(x,y,16,16),new(index%16*16,index/16*16,16,16));
    public int ScrollOffset(long tick)
        =>(int)(_scroll.RootElement.GetProperty("Bounce").GetProperty("SineQ8")[(int)(Math.Max(0,tick-1)*8%256)].GetInt32()*2/256f);
    public void Window(CanvasItem canvas,Rect2I interior,int frame,bool transparentFieldExterior=false)
    {
        if(frame is <0 or >19||interior.Position.X<8||interior.Position.Y<8||interior.End.X>232||interior.End.Y>152)
            throw new InvalidDataException("Source menu window outside its native tile bounds.");
        canvas.DrawRect(interior,NativePaletteCanvas005.Color(canvas,Color("StandardMenuPalette",1)));
        var artwork=Texture($"source-frame-{frame+1:00}");
        if(transparentFieldExterior&&frame==1)
            artwork=_fieldFrameWithoutWhiteRim008??=RemoveWhiteExterior008(artwork);
        var texture=NativePaletteCanvas005.Texture(canvas,artwork);
        for(int y=-8;y<interior.Size.Y+8;y+=8)for(int x=-8;x<interior.Size.X+8;x+=8)
        {
            if(x>=0&&y>=0&&x<interior.Size.X&&y<interior.Size.Y)continue;
            int sx=x<0?0:x>=interior.Size.X?16:8,sy=y<0?0:y>=interior.Size.Y?16:8;
            canvas.DrawTextureRectRegion(texture,new(interior.Position.X+x,interior.Position.Y+y,8,8),new(sx,sy,8,8));
        }
    }

    private static Texture2D RemoveWhiteExterior008(Texture2D artwork)
    {
        using var image=artwork.GetImage();
        image.Convert(Image.Format.Rgba8);
        int width=image.GetWidth(),height=image.GetHeight();
        var pending=new Queue<Vector2I>();

        // Type 2 paints the outside white as well as the paper inside its
        // dark outline. Only the white connected to the artwork's exterior
        // should reveal the live map. Leave the enclosed trim intact.
        void Visit(int x,int y)
        {
            if(x<0||x>=width||y<0||y>=height||image.GetPixel(x,y)!=Colors.White)return;
            image.SetPixel(x,y,Colors.Transparent);
            pending.Enqueue(new(x,y));
        }

        for(int x=0;x<width;x++){Visit(x,0);Visit(x,height-1);}
        for(int y=0;y<height;y++){Visit(0,y);Visit(width-1,y);}
        while(pending.TryDequeue(out var pixel))
        {
            Visit(pixel.X-1,pixel.Y);
            Visit(pixel.X+1,pixel.Y);
            Visit(pixel.X,pixel.Y-1);
            Visit(pixel.X,pixel.Y+1);
        }
        return ImageTexture.CreateFromImage(image);
    }
}
