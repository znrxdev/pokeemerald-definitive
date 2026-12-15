using Emerald.Application;
using Godot;

public partial class BattleOverlay066
{
    private void DrawWildPlayerEntrance101()
    {
        if(Visual003 is not {TrainerSymbol:null,PlayerVisible:false,Event:{ } clip} sample ||
            clip.Before.CatchTutorial || clip.Kind is not (BattleVisualKind.WildEntrance or BattleVisualKind.AppearanceMessage))return;
        int x=clip.Kind==BattleVisualKind.WildEntrance
            ?SourceWildEntrance.PlayerTrainerX(sample.Tick, BattleVisualPlayback.EntranceSlideEnd(clip))
            :SourceWildEntrance.PlayerTrainerRestX;
        DrawPlayerTrainerBack002(sample.PlayerGender,x,3);
        _geometry.Add(new{kind="wildPlayerTrainer",sample.PlayerGender,CenterX=x,CenterY=80,Frame=3});
    }
    private (SourceWildEntrance Animation,SourceWildFrame Frame,int Tick)? NativeWild=>
        Visual003 is {Event.NativeWild:{ } wild} sample?(wild,wild.At(sample.Tick),sample.Tick):null;
    private bool DrawNativeWild002(Texture2D original,int x,int y,bool player)
    {
        if(player||NativeWild is not { } current)return false;
        var (wild,frame,tick)=current;
        var tinted=_capturePalette008.Texture(original,frame.Palette,8);
        if(wild.AffineAt(tick) is {DoubleSize:true} affine)DrawAffineReaction002(tinted,x,y,affine,false);
        else base.DrawTexture(tinted,new(x+frame.X,y+frame.Y));
        _geometry.Add(new{kind="nativeWildSprite",X=x,Y=y,Resource=original.ResourcePath,Tick=tick,
            Frame=frame,Affine=wild.AffineAt(tick),wild.MotionEnd,wild.Duration});
        return true;
    }
}
