using Godot;

/// <summary>Optional projection for original BG/OBJ draw calls. Other canvases retain their original pixels.</summary>
public interface INativePaletteCanvas005
{
    Texture2D PaletteTexture005(Texture2D texture,bool sprite=false);
    Color PaletteColor005(Color color,bool sprite=false);
}

public static class NativePaletteCanvas005
{
    public static Texture2D Texture(CanvasItem canvas,Texture2D texture,bool sprite=false)=>
        canvas is INativePaletteCanvas005 palette?palette.PaletteTexture005(texture,sprite):texture;
    public static Color Color(CanvasItem canvas,Color color,bool sprite=false)=>
        canvas is INativePaletteCanvas005 palette?palette.PaletteColor005(color,sprite):color;
}

/// <summary>Cached RGB5 projection shared by the existing PC and capture views.</summary>
internal sealed class NativePaletteCache008
{
    private readonly Dictionary<ulong,(byte[] Pixels,int Width,int Height)> _pixels=[];
    private readonly Dictionary<(ulong Id,int Coefficient,byte Red,byte Green,byte Blue),Texture2D> _textures=[];
    public Texture2D Texture(Texture2D texture,int coefficient,byte target5=0) =>
        Texture(texture,coefficient,target5,target5,target5);
    public Texture2D Texture(Texture2D texture,int coefficient,byte red,byte green,byte blue)
    {
        if(coefficient==0)return texture;
        ulong id=texture.GetInstanceId();var key=(id,coefficient,red,green,blue);
        if(_textures.TryGetValue(key,out var cached))return cached;
        if(!_pixels.TryGetValue(id,out var raw))
        {
            using var original=texture.GetImage();
            if(original.GetFormat()!=Image.Format.Rgba8)original.Convert(Image.Format.Rgba8);
            _pixels[id]=raw=(original.GetData(),original.GetWidth(),original.GetHeight());
        }
        var pixels=(byte[])raw.Pixels.Clone();
        for(int i=0;i<pixels.Length;i+=4)
        {
            pixels[i]=Emerald.Application.SourcePaletteFade005.BlendChannel(pixels[i],coefficient,red);
            pixels[i+1]=Emerald.Application.SourcePaletteFade005.BlendChannel(pixels[i+1],coefficient,green);
            pixels[i+2]=Emerald.Application.SourcePaletteFade005.BlendChannel(pixels[i+2],coefficient,blue);
        }
        using var picture=Image.CreateFromData(raw.Width,raw.Height,false,Image.Format.Rgba8,pixels);
        return _textures[key]=ImageTexture.CreateFromImage(picture);
    }
    public static Color Color(Color color,int coefficient)=>coefficient==0?color:new Color(
        Emerald.Application.SourcePaletteFade005.BlendChannel((byte)Mathf.RoundToInt(color.R*255),coefficient)/255f,
        Emerald.Application.SourcePaletteFade005.BlendChannel((byte)Mathf.RoundToInt(color.G*255),coefficient)/255f,
        Emerald.Application.SourcePaletteFade005.BlendChannel((byte)Mathf.RoundToInt(color.B*255),coefficient)/255f,color.A);
    public void Clear()
    {
        foreach(var texture in _textures.Values)texture.Dispose();
        _textures.Clear();_pixels.Clear();
    }
}
