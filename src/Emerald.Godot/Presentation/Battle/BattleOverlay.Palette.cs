using Emerald.Application;
using Godot;

public partial class BattleOverlay : INativePaletteCanvas
{
    private readonly NativePaletteCache _capturePalette=new();
    public override void _ExitTree()
    {
        ClearAffineReactions();
        ClearTackle();
        ClearTrainerSummary();
        _capturePalette.Clear();_starterPalette.Clear();_starterText?.Dispose();ClearRipplePlanes();
        _statTexture?.Dispose();_statTexture=null;
        _worldBefore?.Dispose();_worldBefore=null;
    }
    private CaptureDexFrame? DexFrame=>Visual?.Event?.DexTransition is {} clip?clip.Frames[Visual.Tick]:null;
    public Texture2D PaletteTexture(Texture2D texture,bool sprite=false)=>
        _capturePalette.Texture(texture,DexFrame is {} frame?sprite?frame.Sprites:frame.Background:
            _starterEntry is {} entry?sprite?entry.Sprites:entry.Background:0);
    public Color PaletteColor(Color color,bool sprite=false)=>
        NativePaletteCache.Color(color,DexFrame is {} frame?sprite?frame.Sprites:frame.Background:
            _starterEntry is {} entry?sprite?entry.Sprites:entry.Background:0);
    private new void DrawTexture(Texture2D texture,Vector2 position,Color? modulate=null)=>
        base.DrawTexture(PaletteTexture(texture),position,modulate);
    private new void DrawTextureRectRegion(Texture2D texture,Rect2 rect,Rect2 source,Color? modulate=null,bool transpose=false,bool clipUv=true)=>
        base.DrawTextureRectRegion(PaletteTexture(texture),rect,source,modulate,transpose,clipUv);
    private new void DrawRect(Rect2 rect,Color color,bool filled=true,float width=-1,bool antialiased=false)=>
        base.DrawRect(rect,PaletteColor(color),filled,width,antialiased);
}
