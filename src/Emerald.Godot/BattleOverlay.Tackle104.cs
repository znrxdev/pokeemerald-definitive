using Emerald.Application;
using Godot;

public partial class BattleOverlay066
{
    private Image? _tackleSplat104;
    private readonly Dictionary<string,ImageTexture> _tacklePatches104=[];
    private void ClearTackle104()
    {
        foreach(var texture in _tacklePatches104.Values)texture.Dispose();
        _tacklePatches104.Clear();
        _tackleSplat104?.Dispose();_tackleSplat104=null;
    }
    private void DrawTackle104(BattleVisualEvent003 clip,int tick)
    {
        var frame=SourceTacklePresentation104.At(tick,clip.Actor);
        if(!frame.SplatVisible)return;
        int target=clip.Actor^1;
        var species=(target==0?clip.Before.Player:clip.Before.Opponent)
            ??throw new InvalidDataException("Tackle target absent.");
        if (SpriteFor(species, target == 0) is not { } source) return;
        var placed=BattleLayout001.Place(source.Ink,target==0);
        var center=new Vector2I(placed.DrawX+source.Texture.GetWidth()/2,
            placed.DrawY+source.Texture.GetHeight()/2+(target==0?8:0));
        DrawNativeImpact104(source.Texture, placed, center, target == 0, frame.TargetX, true);
        var origin = center - new Vector2I(16,16);
        _geometry.Add(new{kind="tackle104",tick,actor=clip.Actor,target,originX=origin.X,originY=origin.Y,
            frame.TargetX,frame.AttackerX,SourceTacklePresentation104.Matrix,
            SourceTacklePresentation104.FirstBlend,SourceTacklePresentation104.SecondBlend,
            sourceX=placed.DrawX,sourceY=placed.DrawY,Sprite=source.Texture.ResourcePath});
    }

    private void DrawNativeImpact104(Texture2D target, BattleSpritePlacement placed, Vector2I center,
        bool player, int targetX, bool targetVisible)
    {
        var origin=center-new Vector2I(16,16);
        string key=$"{target.GetInstanceId()}:{_background.GetInstanceId()}:{targetX}:{origin}:{targetVisible}";
        if(!_tacklePatches104.TryGetValue(key,out var texture))
        {
            if(_tackleSplat104 is null)
            {
                using var sheet=Effect003("impact").GetImage();
                using var original=sheet.GetRegion(new Rect2I(0,0,32,32));
                _tackleSplat104=NativeObjAffineSampler002.Raster(original,32,32,32,32,
                    SourceTacklePresentation104.Matrix,SourceTacklePresentation104.Matrix);
            }
            using var battler=target.GetImage();
            using var background=_background.GetImage();
            using var patch=Image.CreateEmpty(32,32,false,Image.Format.Rgba8);
            patch.Fill(Colors.Transparent);
            for(int py=0;py<32;py++)
            for(int px=0;px<32;px++)
            {
                var first=_tackleSplat104.GetPixel(px,py);
                if(first.A==0)continue;
                int dx=origin.X+px,dy=origin.Y+py;
                var behind=dx>=0&&dx<background.GetWidth()&&dy>=0&&dy<background.GetHeight()
                    ?background.GetPixel(dx,dy):Colors.Black;
                int sx=dx-placed.DrawX-targetX,sy=dy-placed.DrawY;
                if(targetVisible&&sx>=0&&sx<battler.GetWidth()&&sy>=0&&sy<battler.GetHeight()&&
                    (!player||dy<BattleLayout001.Commands.Y))
                {
                    var pokemon=battler.GetPixel(sx,sy);
                    if(pokemon.A>0)behind=pokemon;
                }
                static float Mix(float a,float b)=>SourceRgb5Blend104.Channel(
                    (byte)Mathf.RoundToInt(a*255),(byte)Mathf.RoundToInt(b*255),
                    SourceTacklePresentation104.FirstBlend,SourceTacklePresentation104.SecondBlend)/255f;
                patch.SetPixel(px,py,new Color(Mix(first.R,behind.R),Mix(first.G,behind.G),Mix(first.B,behind.B),1));
            }
            _tacklePatches104.Add(key,texture=ImageTexture.CreateFromImage(patch));
        }
        base.DrawTexture(texture,origin);
    }
}

