using Emerald.Application;
using Godot;

public partial class BattleOverlay
{
    private void DrawWildPlayerEntrance()
    {
        if(Visual is not {TrainerSymbol:null,PlayerVisible:false,Event:{ } clip} sample ||
            clip.Before.CatchTutorial || clip.Kind is not (BattleVisualKind.WildEntrance or BattleVisualKind.AppearanceMessage))return;
        int x=clip.Kind==BattleVisualKind.WildEntrance
            ?SourceWildEntrance.PlayerTrainerX(sample.Tick, BattleVisualPlayback.EntranceSlideEnd(clip))
            :SourceWildEntrance.PlayerTrainerRestX;
        DrawPlayerTrainerBack(sample.PlayerGender,x,3);
        _geometry.Add(new{kind="wildPlayerTrainer",sample.PlayerGender,CenterX=x,CenterY=80,Frame=3});
    }
    private (SourceWildEntrance Animation,SourceWildFrame Frame,int Tick)? NativeWild=>
        Visual is {Event.NativeWild:{ } wild} sample?(wild,wild.At(sample.Tick),sample.Tick):null;
    private bool DrawNativeWild(Texture2D original,int x,int y,bool player)
    {
        if(player||NativeWild is not { } current)return false;
        var (wild,frame,tick)=current;
        var tinted=_capturePalette.Texture(original,frame.Palette,8);
        if(wild.AffineAt(tick) is {DoubleSize:true} affine)DrawAffineReaction(tinted,x,y,affine,false);
        else base.DrawTexture(tinted,new(x+frame.X,y+frame.Y));
        _geometry.Add(new{kind="nativeWildSprite",X=x,Y=y,Resource=original.ResourcePath,Tick=tick,
            Frame=frame,Affine=wild.AffineAt(tick),wild.MotionEnd,wild.Duration});
        return true;
    }
}
