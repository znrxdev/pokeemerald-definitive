using Emerald.Application;
using Godot;

/// <summary>Original Hoenn BG2 and OBJ pixels. Application supplies the modal
/// cursor and palette state. This view owns no map, save, or input rules.</summary>
public partial class FieldRegionMapOverlay008 : Control,INativePaletteCanvas005
{
    private const string Root="res://RegionMapOriginal008/";
    private SourceMenuArt001 _art=null!;
    private Texture2D _background=null!,_cursor=null!,_brendan=null!,_may=null!;
    private readonly NativePaletteCache008 _palette=new();
    private FieldRegionMapSnapshot008? _view;
    private int _windowFrame;

    public override void _Ready()
    {
        Size=new(240,160);TextureFilter=TextureFilterEnum.Nearest;MouseFilter=MouseFilterEnum.Ignore;
        _art=new();
        _background=Read("background",240,160);_cursor=Read("cursor",16,32);
        _brendan=Read("brendan",16,16);_may=Read("may",16,16);
        Visible=false;
    }

    private static Texture2D Read(string name,int width,int height)
    {
        var texture=GD.Load<Texture2D>(Root+name+".png");
        if(texture is null||texture.GetWidth()!=width||texture.GetHeight()!=height)
            throw new InvalidDataException("Invalid original Hoenn map asset "+name);
        return texture;
    }

    public void Present(FieldRegionMapSnapshot008? view,int frame)
    {
        if(view is null&&_view is not null)_palette.Clear();
        _view=view;_windowFrame=frame;Visible=view is not null;QueueRedraw();
    }

    public Texture2D PaletteTexture005(Texture2D texture,bool sprite=false)
        =>_palette.Texture(texture,sprite?_view?.SpriteFade??0:_view?.BackgroundFade??0);
    public Color PaletteColor005(Color color,bool sprite=false)
        =>NativePaletteCache008.Color(color,sprite?_view?.SpriteFade??0:_view?.BackgroundFade??0);

    public override void _Draw()
    {
        if(_view is not {} view)return;
        DrawTexture(PaletteTexture005(_background),Vector2.Zero);
        DrawTexture(PaletteTexture005(view.Avatar==PlayerAvatar.May?_may:_brendan,true),new(view.PlayerX-8,view.PlayerY-8));
        DrawTextureRectRegion(PaletteTexture005(_cursor,true),new(view.CursorX-8,view.CursorY-8,16,16),new(0,16*view.CursorFrame,16,16));
        _art.Window(this,new(176,8,56,16),_windowFrame);
        _art.Window(this,new(136,136,96,16),_windowFrame);
        DrawName("HOENN",176+(56-_art.Measure("HOENN"))/2,9);
        DrawName(view.SectionName,136,137);
    }

    private void DrawName(string name,int x,int y)=>_art.Text(this,name,x,y,"normal",
        _art.Color("StandardMenuPalette",2),_art.Color("StandardMenuPalette",3));

    public override void _ExitTree()=>_palette.Clear();
}
