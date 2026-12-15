using Emerald.Application;
using Godot;

public partial class BattleOverlay066 : INativePaletteCanvas005
{
    private readonly NativePaletteCache008 _capturePalette008=new();
    public override void _ExitTree()
    {
        ClearAffineReactions002();
        ClearTackle104();
        ClearTrainerSummary002();
        _capturePalette008.Clear();_starterPalette008.Clear();_starterText008?.Dispose();ClearRipplePlanes002();
        _statTexture002?.Dispose();_statTexture002=null;
        _worldBefore003?.Dispose();_worldBefore003=null;
    }
    private CaptureDexFrame? DexFrame008=>Visual003?.Event?.DexTransition is {} clip?clip.Frames[Visual003.Tick]:null;
    public Texture2D PaletteTexture005(Texture2D texture,bool sprite=false)=>
        _capturePalette008.Texture(texture,DexFrame008 is {} frame?sprite?frame.Sprites:frame.Background:
            _starterEntry008 is {} entry?sprite?entry.Sprites:entry.Background:0);
    public Color PaletteColor005(Color color,bool sprite=false)=>
        NativePaletteCache008.Color(color,DexFrame008 is {} frame?sprite?frame.Sprites:frame.Background:
            _starterEntry008 is {} entry?sprite?entry.Sprites:entry.Background:0);
    private new void DrawTexture(Texture2D texture,Vector2 position,Color? modulate=null)=>
        base.DrawTexture(PaletteTexture005(texture),position,modulate);
    private new void DrawTextureRectRegion(Texture2D texture,Rect2 rect,Rect2 source,Color? modulate=null,bool transpose=false,bool clipUv=true)=>
        base.DrawTextureRectRegion(PaletteTexture005(texture),rect,source,modulate,transpose,clipUv);
    private new void DrawRect(Rect2 rect,Color color,bool filled=true,float width=-1,bool antialiased=false)=>
        base.DrawRect(rect,PaletteColor005(color),filled,width,antialiased);
}
