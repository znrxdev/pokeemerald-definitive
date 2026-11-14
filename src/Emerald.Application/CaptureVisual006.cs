namespace Emerald.Application;

public sealed record CaptureVisualFrame006(string Phase, int BallX, int BallY, int BallFrame = 0,
    int Rotation = 0, int MonScale = 256, int MonY = 0, bool MonVisible = true,
    int BallAlpha = 256, int Darken = 0, int ParticleAge = -1, int StarAge = -1,
    string? Cue = null);
public sealed record CaptureVisualClip006(CapturePresentation006 Capture,
    IReadOnlyList<CaptureVisualFrame006> Frames, int ControllerTicks);

/// <summary>Finite visual projection of the active battle_anim_throw.c callbacks.
/// No party, item, catch decision or RNG lives here. Coordinates are the existing
/// battle layout; callback arithmetic and timing use 60Hz logical ticks.</summary>
public static partial class CaptureVisual006
{
    public static int Sin(int angle, int amplitude) => (Sine[angle & 255] * amplitude) >> 8;
    public static CaptureVisualClip006 Build(CapturePresentation006 capture)
    {
        var (x,y)=BattleLayout001.CaptureRestingCenter101;
        return capture.ThrowOrigin002 is null ? Build(capture,x,48,y) : Build(capture,184,48);
    }

    public static CaptureVisualClip006 Build(CapturePresentation006 capture, int targetX, int targetY)
        => Build(capture,targetX,targetY,null);

    private static CaptureVisualClip006 Build(CapturePresentation006 capture, int targetX, int targetY, int? restingY)
    {
        if (!capture.Result.Eligible || capture.Result.Checks > 4)
            throw new ArgumentException("Only confirmed eligible throws have a presentation.", nameof(capture));
        var frames = new List<CaptureVisualFrame006>();
        bool critical = capture.Result.CriticalAnimation || capture.Result.CriticalRoll;
        var origin=capture.ThrowOrigin002;
        if(origin is not null && (origin.X is <0 or >239 || origin.Y is <0 or >159 || origin.PreparationTicks is <0 or >600))
            throw new ArgumentException("Invalid reviewed throw origin.",nameof(capture));
        int startX=origin?.X??32,startY=origin?.Y??80;
        // The standing tutorial keeps its source anchor. For ordinary captures,
        // the backing platform determines where the closed ball rests.
        bool centerOnPlatform = restingY.HasValue;
        int x = startX, y = startY;
        void Add(string phase, int frame = 0, int rotation = 0, int scale = 256, int monY = 0,
            bool visible = true, int alpha = 256, int darken = 0, int particles = -1,
            int stars = -1, string? cue = null) => frames.Add(new(phase, x, y, frame, rotation,
                scale, monY, visible, alpha, darken, particles, stars, cue));

        // InitAnimLinearTranslation + InitAnimArcTranslation. The low bit is
        // direction, the upper bytes accumulate unsigned Q8.8 distance.
        int endY = targetY - 16;
        int dx = Math.Abs(targetX - x) * 256 / 34;
        int dy = Math.Abs(endY - y) * 256 / 34;
        dx = targetX < x ? dx | 1 : dx & ~1;
        dy = endY < y ? dy | 1 : dy & ~1;
        for(int i=0;i<(origin?.PreparationTicks??0);i++)Add("TrainerPreparation",alpha:0);
        Add("ThrowInit", cue: critical ? "SE_FALL" : "SE_BALL_THROW");
        int ax = 0, ay = 0, phase = 0;
        for (int i = 0; i < 34; i++)
        {
            ax = (ax + dx) & 65535; ay = (ay + dy) & 65535; phase += 32768 / 34;
            x = startX + ((dx & 1) != 0 ? -(ax >> 8) : ax >> 8);
            y = startY + ((dy & 1) != 0 ? -(ay >> 8) : ay >> 8) + Sin(phase >> 8, -40);
            Add("Throw");
        }
        // Q8.8 travel can finish one pixel short. The ordinary throw snaps to
        // its actual target as it opens, preserving the source opening height.
        int openX = centerOnPlatform ? targetX : x;
        int openY = centerOnPlatform ? endY : y;
        x=openX;y=openY;
        for (int i = 0; i < 10; i++) Add("Open", i < 5 ? 1 : 2, particles: i,
            cue: i == 0 ? "SE_BALL_OPEN" : null);
        Add("ShrinkInit", 2, particles: 10);
        int shrinkY = 0, shrinkDelta = (targetY - openY) * 256 / 28;
        for (int i = 1; i <= 28; i++)
        {
            shrinkY += shrinkDelta;
            Add("Shrink", 2, scale: 65536 / (256 + 32 * i), monY: -shrinkY >> 8,
                particles: i + 10, cue: i == 10 ? "SE_BALL_TRADE" : null);
        }
        Add("ShrinkHide", 2, visible: false); Add("ShrinkFree", 2, visible: false);
        for (int i = 0; i < 10; i++) Add("Close", i < 5 ? 1 : 0, visible: false);
        int floor = restingY ?? openY + 40;
        int bounceHeight = floor - openY;
        if (critical)
        {
            // CB_CriticalCaptureThrownBallMovement, six air oscillations.
            int count = 0, direction = 0, timer = 0, offset = 0;
            while (true)
            {
                bool done = false;
                if (direction == 0)
                { if (count < 3) offset++; if (++timer >= 3) { count++; direction = 1; } }
                else
                {
                    if (count < 3 || offset != 0) offset--;
                    if (--timer <= 0) { timer = 0; direction = 0; }
                    done = count >= 6;
                }
                x = openX + offset; y = openY; Add("CriticalAir", visible: false,
                    cue: count == 0 && timer == 1 ? "SE_BALL" : null);
                if (done) break;
            }
        }
        x = openX;
        int bounce = 0, angle = 0; bool rising = false;
        while (true)
        {
            // Sample the original four relative heights on the reviewed layout.
            y = floor - Sin(angle + 64, bounceHeight * (4 - bounce) / 4);
            string? cue = null; bool last = false;
            if (!rising)
            {
                angle += bounce + 4;
                if (angle >= 64) { bounce++; rising = true;
                    cue = "SE_BALL_BOUNCE_" + bounce; last = bounce == 4; }
            }
            else { angle -= bounce + 4; if (angle <= 0) { angle = 0; rising = false; } }
            Add("Bounce", visible: false, cue: cue);
            if (last) break;
        }
        y = floor; int rotation = 0, offsetX = 0, directionX = 1;
        int shakes = capture.Result.Success ? critical ? 1 : 3 : capture.Result.Checks;
        for (int shake = 0; shake < shakes; shake++)
        {
            for (int i = 0; i < 31; i++) Add("ShakeWait", rotation: rotation, visible: false);
            int subpixel = 0;
            void Roll(int ticks, string label, bool playCue = false)
            {
                for (int i = 0; i < ticks; i++)
                {
                    if (subpixel > 255) { offsetX += directionX; subpixel &= 255; }
                    else subpixel += 176;
                    rotation -= directionX * 3; x = openX + offsetX;
                    Add(label, rotation: rotation, visible: false, cue: playCue && i == 0 ? "SE_BALL" : null);
                }
                subpixel = 0;
            }
            Roll(8, "Roll1", true);
            directionX = -directionX; Add("Pivot1", rotation: rotation, visible: false);
            Roll(13, "Roll2"); directionX = -directionX;
            Roll(5, "Roll3"); directionX = -directionX;
            Add("NextShake", rotation: rotation, visible: false);
        }
        if (centerOnPlatform) x = targetX;
        int controllerTicks;
        if (capture.Result.Success)
        {
            Add("CaptureInit", rotation: rotation, visible: false);
            for (int i = 1; i <= 315; i++)
                Add("Captured", rotation: rotation, visible: false,
                    darken: i < 40 ? 0 : i < 60 ? 6 : Math.Max(0, 6 - (i - 60) / 3),
                    stars: i is >= 40 and < 64 ? i - 40 : -1,
                    cue: i == 40 ? "SE_RG_BALL_CLICK" : i == 95 ? "MUS_RG_CAUGHT_INTRO" : null);
            controllerTicks = frames.Count - 220; // gDoingBattleAnim FALSE at timer95; the ball fades independently.
            for (int i = 0; i < 34; i++) Add("BallFade", visible: false, alpha: Math.Max(0, 256 - i / 2 * 16));
        }
        else
        {
            for (int i = 0; i < 31; i++) Add("ReleaseWait", rotation: rotation, visible: false);
            for (int i = 0; i < 16; i++) Add("Release", i < 5 ? 1 : 2,
                scale: Math.Min(256, 40 + i * 18),
                monY: i < 12 ? (4096 - (i + 1) * 288) >> 8 : 0, alpha: i < 10 ? 256 : 0,
                particles: i, cue: i == 0 ? "SE_BALL_OPEN" : null);
            controllerTicks = frames.Count;
        }
        return new(capture, frames.AsReadOnly(), controllerTicks);
    }
}
