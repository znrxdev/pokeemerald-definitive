using Emerald.Application;
using Emerald.Core;
using Godot;

public partial class BattleOverlay066
{
    private (SourceSendOut Animation,SourceSendOutFrame Frame,int Tick)? NativeSendOut =>
        Visual003 is {Event.NativeSendOut:{ } source} sample
            ?(source,source.At(sample.Tick+sample.Event.NativeSendOutOffset),sample.Tick+sample.Event.NativeSendOutOffset):null;

    private void DrawNativeSendOut002()
    {
        if(NativeSendOut is not { } current)return;
        var (source,frame,tick)=current;
        if(source.Player&&source.InitialTrainer&&SourceWallyPresentation.SendingTrainerX(tick) is { } x)
        {
            int image=SourceWallyPresentation.BackFrame(tick);
            DrawPlayerTrainerBack002(Visual003!.PlayerGender,x,image);
            _geometry.Add(new{kind="sendingTrainer",source.Player,Frame=image,CenterX=x,CenterY=80});
        }
        var ball=frame.Ball;
        var center=new Vector2(ball.BallX,ball.BallY);
        if(ball.BallImage>=0)DrawCaptureBallSprite006(source.Ball.Resource,center,ball.BallImage,-ball.BallRotation,Colors.White);
        DrawCaptureOpenParticles006(center-new Vector2(0,5),(ItemId)source.Ball.Item,ball.ParticleAge);
        _geometry.Add(new{kind="nativeSendOut",source.Player,source.Species,Tick=tick,Frame=frame,
            source.OpenTick,source.CryTick,source.MotionEndTick,source.Duration,source.Ball});
    }

    private bool DrawNativeSendOutBattler002(Texture2D original,int x,int y,bool player)
    {
        if(NativeSendOut is not { } current||current.Animation.Player!=player)return false;
        var (animation,frame,tick)=current;
        if(frame.Ball.MonScale==0)return true;
        var ball=animation.Ball;
        var tinted=_capturePalette008.Texture(original,frame.Ball.MonPalette,ball.Red,ball.Green,ball.Blue);
        _geometry.Add(new {kind="entrySprite",player,X=x,Y=y,Resource=original.ResourcePath,
            Frame=frame,Affine=animation.AffineAt(tick)});
        if(animation.AffineAt(tick) is {DoubleSize:true} affine)
            DrawAffineReaction002(tinted,x,y,affine,player);
        else
        {
            Vector2 size=original.GetSize(),scaled=size*(frame.Ball.MonScale/256f);
            var position=new Vector2(x+frame.MonX,y+frame.MonY)+(size-scaled)/2;
            base.DrawTextureRectRegion(tinted,new(position.Round(),scaled),new(Vector2.Zero,size));
        }
        return true;
    }
}
