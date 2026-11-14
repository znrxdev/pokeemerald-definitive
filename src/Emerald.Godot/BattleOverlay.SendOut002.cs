using Emerald.Application;
using Emerald.Core;
using Godot;

public partial class BattleOverlay066
{
    private (SourceSendOut002 Animation,SourceSendOutFrame002 Frame,int Tick)? NativeSendOut002 =>
        Visual003 is {Event.NativeSendOut002:{ } source} sample
            ?(source,source.At(sample.Tick+sample.Event.NativeSendOutOffset002),sample.Tick+sample.Event.NativeSendOutOffset002):null;

    private void DrawNativeSendOut002()
    {
        if(NativeSendOut002 is not { } current)return;
        var (source,frame,tick)=current;
        if(source.Player&&source.InitialTrainer&&SourceWallyPresentation002.SendingTrainerX(tick) is { } x)
        {
            var back=Effect003(Visual003!.PlayerGender==0?"player-brendan-back":"player-may-back");
            int image=SourceWallyPresentation002.BackFrame(tick);
            DrawTextureRectRegion(back,new(x-32,48,64,64),new(0,image*64,64,64));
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
        if(NativeSendOut002 is not { } current||current.Animation.Player!=player)return false;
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
