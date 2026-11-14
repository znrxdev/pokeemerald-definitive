using Emerald.Application;
using Godot;

public partial class BattleOverlay066
{
    private (SourceWildEntrance002 Animation,SourceWildFrame002 Frame,int Tick)? NativeWild002=>
        Visual003 is {Event.NativeWild002:{ } wild} sample?(wild,wild.At(sample.Tick),sample.Tick):null;
    private bool DrawNativeWild002(Texture2D original,int x,int y,bool player)
    {
        if(player||NativeWild002 is not { } current)return false;
        var (wild,frame,tick)=current;
        var tinted=_capturePalette008.Texture(original,frame.Palette,8);
        if(wild.AffineAt(tick) is {DoubleSize:true} affine)DrawAffineReaction002(tinted,x,y,affine,false);
        else base.DrawTexture(tinted,new(x+frame.X,y+frame.Y));
        _geometry.Add(new{kind="nativeWildSprite",X=x,Y=y,Resource=original.ResourcePath,Tick=tick,
            Frame=frame,Affine=wild.AffineAt(tick),wild.MotionEnd,wild.Duration});
        return true;
    }
}
