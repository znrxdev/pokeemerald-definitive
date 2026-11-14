using Emerald.Core;

namespace Emerald.Application;

public static partial class SourceWallyPresentation002
{
    private static readonly SourceBallRelease002 BallRelease=new(Data.SendOutDelay,24,68,72,118);
    public static int SendOutOpenTick=>BallRelease.OpenTick;
    public static int BallReleaseCompleteTick=>BallRelease.CryTick;
    public static int SendOutCryTick=>BallRelease.CryTick;

    public readonly record struct SendOutFrame(
        int BallX,int BallY,int BallImage,int BallRotation,int ParticleAge,
        int MonScale,int MonX,int MonY,int MonPalette,int BackgroundPalette,
        int? HealthboxOffset,string? Sound);

    /// <summary>The tutorial waits for its back callback before showing the
    /// healthbox. Ordinary intros use a separate controller gate.</summary>
    public sealed class SendOut
    {
        private readonly SourceTriangleDown002 _motion;
        public int HealthboxStart {get;}
        public int Duration=>HealthboxStart+Data.HealthboxSlideSteps;

        public SendOut(uint personality,bool animateBack)
        {
            _motion=new(personality,animateBack);
            HealthboxStart=SendOutCryTick+_motion.Duration;
        }

        public SendOutFrame At(int tick)
        {
            var ball=BallRelease.At(tick);
            var (x,y)=_motion.At(tick-SendOutCryTick);
            int? hud=tick<HealthboxStart?null:Math.Max(0,Data.HealthboxSlideSteps-1-(tick-HealthboxStart))*5;
            return new(ball.BallX,ball.BallY,ball.BallImage,ball.BallRotation,ball.ParticleAge,
                ball.MonScale,x,y+ball.MonY,ball.MonPalette,ball.BackgroundPalette,hud,ball.Sound);
        }
    }

    public static int? SendingTrainerX(int tick)
    {
        int steps=Data.SendOutTranslationSteps,start=Data.TrainerCenter[0];
        int delta=(((start+40)<<8)/steps)|1;
        return tick>=steps?null:start-((delta*(tick+1))>>8);
    }
}
