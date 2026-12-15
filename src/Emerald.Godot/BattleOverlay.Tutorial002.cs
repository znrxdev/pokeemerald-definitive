using Emerald.Application;
using Emerald.Core;
using Godot;

public partial class BattleOverlay066
{
    private Texture2D? _tutorialBack002;
    private SourceWallyPresentation.RecallFrame? WallyRecallFrame002 =>
        Visual003 is { Event.WallyRecall:true } sample ? SourceWallyPresentation.RecallAt(sample.Tick) : null;
    private SourceWallyPresentation.SendOutFrame? WallySendOutFrame002 =>
        Visual003 is { Event.WallySendOut: { } sendOut } sample ? sendOut.At(sample.Tick) : null;

    private void DrawWallyRecall002()
    {
        var sample=Visual003!;
        DrawCaptureOpenParticles006(new(SourceWallyPresentation.RecallParticleX,SourceWallyPresentation.RecallParticleY),
            ItemId.PokeBall,sample.Tick-1);
        var frame=WallyRecallFrame002!.Value;
        _geometry.Add(new { kind="wallyRecall",sample.Tick,frame.Matrix,frame.MonPalette,frame.BackgroundPalette,frame.MonVisible });
    }

    private void DrawWallySendOut002(SourceWallyPresentation.SendOutFrame frame)
    {
        Vector2 center = new(frame.BallX, frame.BallY);
        if (frame.BallImage >= 0)
            DrawCaptureBallSprite006("poke", center, frame.BallImage, -frame.BallRotation, Colors.White);
        DrawCaptureOpenParticles006(center - new Vector2(0,5), ItemId.PokeBall, frame.ParticleAge);
        _geometry.Add(new { kind = "wallySendOut", Frame = frame });
    }
    private void DrawTutorialTrainer002()
    {
        if(_snapshot is not {CatchTutorial:true,PlayerTrainerSymbol:"TRAINER_PIC_WALLY"} view)return;
        var clip=Visual003?.Event;int t=Visual003?.Tick??0;
        int centerX=SourceWildEntrance.PlayerTrainerRestX,centerY=80,frame=3;
        if(clip?.Kind==BattleVisualKind.WildEntrance)centerX=SourceWildEntrance.PlayerTrainerX(t);
        else if(clip?.MessageTag=="WallyWild") { }
        else if(clip is {Kind:BattleVisualKind.SendOut,Actor:0})
        {
            if (SourceWallyPresentation.SendingTrainerX(t) is not { } x) return;
            centerX = x;
            frame = SourceWallyPresentation.BackFrame(t);
        }
        else if(clip is {Kind:BattleVisualKind.TrainerEntrance,Actor:0})centerX-=96-Math.Min(48,t)*2;
        else if(clip?.Kind==BattleVisualKind.SceneReveal)return;
        else if(!view.PlayerTrainerStanding)return;
        if(clip?.Kind==BattleVisualKind.Capture)frame=SourceWallyPresentation.BackFrame(t);
        _tutorialBack002??=GD.Load<Texture2D>(SourceWallyPresentation.Resource)
            ??throw new InvalidDataException("Original Wally back is unavailable.");
        DrawTextureRectRegion(_tutorialBack002,new(centerX-32,centerY-32,64,64),new(0,frame*64,64,64));
        _geometry.Add(new{kind="tutorialTrainer",symbol=view.PlayerTrainerSymbol,frame,centerX,centerY,
            originalResource=SourceWallyPresentation.Resource});
    }
}
