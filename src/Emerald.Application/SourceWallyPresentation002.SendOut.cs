using Emerald.Core;

namespace Emerald.Application;

public static partial class SourceWallyPresentation002
{
    private const int FlightStartX = 24, FlightStartY = 68;
    private const int FlightTargetX = 72, FlightTargetY = 118;
    private const int FlightSteps = 25, FlightPhaseDelta = 0x8000 / FlightSteps;
    private const int HealthboxStep = 5;
    private static readonly FlightFrame[] Flight = BuildFlight();
    private static readonly (int Mon, int Background)[] ReleasePalettes = BuildReleasePalettes();

    // The Wally controller schedules a second task after its 31 waits. That
    // task waits once before creating the ball, then sprites update its arc.
    private static int ThrowTick => Data.SendOutDelay + 1;
    private static int FirstBallTick => ThrowTick + 1;
    public static int SendOutOpenTick => FirstBallTick + Flight.Length + 1;
    // The controller observes ballAnimActive cleared on the frame after the
    // affine END command. The cry task independently reaches the same tick.
    public static int BallReleaseCompleteTick => SendOutOpenTick + 14;
    public static int SendOutCryTick => BallReleaseCompleteTick;
    private static int FirstBackMotionTick => SendOutCryTick;

    private readonly record struct FlightFrame(int X, int Y, int Rotation);

    public readonly record struct SendOutFrame(
        int BallX, int BallY, int BallImage, int BallRotation, int ParticleAge,
        int MonScale, int MonX, int MonY, int MonPalette, int BackgroundPalette,
        int? HealthboxOffset, string? Sound);

    /// <summary>Logical presentation only. Nature selects the source back animation.
    /// Healthbox motion follows the release and battler callbacks.</summary>
    public sealed class SendOut
    {
        private readonly int _step, _cycles;
        private int TriangleSteps => 12 / _step;
        private int TriangleLength => 3 * TriangleSteps;
        public int HealthboxStart { get; }
        public int Duration => HealthboxStart + Data.HealthboxSlideSteps;

        public SendOut(uint personality, bool animateBack)
        {
            // gNaturesInfo.backAnim maps Zigzagoon's BACK_ANIM_TRIANGLE_DOWN
            // to two fast cycles, one normal cycle, or one slow cycle.
            var nature = (NatureId)(personality % 25);
            _step = nature is NatureId.Lonely or NatureId.Timid or NatureId.Modest or NatureId.Mild
                or NatureId.Quiet or NatureId.Bashful or NatureId.Gentle or NatureId.Careful ? 1 : 2;
            _cycles = nature is NatureId.Hardy or NatureId.Brave or NatureId.Adamant or NatureId.Naughty
                or NatureId.Impish or NatureId.Hasty or NatureId.Jolly or NatureId.Naive ? 2 : 1;
            if (!animateBack) _cycles = 0;
            int motionTicks = _cycles == 0 ? 0 : _cycles * (TriangleLength + 1) + 1;
            HealthboxStart = FirstBackMotionTick + motionTicks;
        }

        public SendOutFrame At(int tick)
        {
            if (tick < 0) throw new ArgumentOutOfRangeException(nameof(tick));
            int age = tick - SendOutOpenTick;
            var ball = Flight[Math.Clamp(tick - FirstBallTick, 0, Flight.Length - 1)];
            int image = tick < FirstBallTick || age >= 10 ? -1 : age < 0 ? 0 : age < 5 ? 1 : 2;
            var palettes = age < 0 ? default : ReleasePalettes[Math.Min(age, ReleasePalettes.Length - 1)];
            var (x, y) = BackOffset(tick - FirstBackMotionTick);
            int scale = age <= 0 ? 0 : Math.Min(256, 0x28 + 0x12 * age);
            if (age is > 0 and < 14) y += (0x1000 - 288 * age) >> 8;
            // The healthbox is made visible at x+115, then its sprite
            // callback moves it by five before that frame's OAM is built.
            int? hud = tick < HealthboxStart ? null
                : Math.Max(0, Data.HealthboxSlideSteps - 1 - (tick - HealthboxStart)) * HealthboxStep;
            string? sound = tick == ThrowTick ? "SE_BALL_THROW" : age == 0 ? "SE_BALL_OPEN" : null;
            return new(ball.X, ball.Y, image, tick >= FirstBallTick + Flight.Length ? 0 : ball.Rotation,
                age - 1, scale, x, y, palettes.Mon, palettes.Background, hud, sound);
        }

        private (int X, int Y) BackOffset(int age)
        {
            if (age < 0 || age >= _cycles * (TriangleLength + 1)) return (0, 0);
            int step = age % (TriangleLength + 1) + 1;
            int down = Math.Min(step, TriangleSteps);
            int across = Math.Clamp(step - TriangleSteps, 0, TriangleSteps);
            int up = Math.Clamp(step - 2 * TriangleSteps, 0, TriangleSteps);
            return ((down - 2 * across + up) * _step, (down - up) * _step);
        }
    }

    public static int? SendingTrainerX(int tick)
    {
        int steps = Data.SendOutTranslationSteps;
        int start = Data.TrainerCenter[0];
        int delta = (((start + 40) << 8) / steps) | 1;
        return tick >= steps ? null : start - ((delta * (tick + 1)) >> 8);
    }

    private static FlightFrame[] BuildFlight()
    {
        var frames = new List<FlightFrame> { new(FlightStartX, FlightStartY, 0) };
        int remaining = FlightSteps, phase = 0, slowSteps = 0, rotation = 0;
        int x = 0, y = 0;
        int dx = (((FlightTargetX - FlightStartX) << 8) / FlightSteps) & ~1;
        int dy = (((FlightTargetY - FlightStartY) << 8) / FlightSteps) & ~1;
        while (remaining > 0)
        {
            if ((phase >> 8) is >= 35 and < 80)
            {
                if (slowSteps == 0)
                {
                    dx = (dx / 3) & ~1;
                    dy = (dy / 3) & ~1;
                }
                x += dx;
                y += dy;
                phase += FlightPhaseDelta / 3;
                rotation = (rotation + 25) & 255;
                if (++slowSteps % 3 == 0) remaining--;
                if ((phase >> 8) >= 80)
                {
                    dx *= 3;
                    dy *= 3;
                }
            }
            else
            {
                x += dx;
                y += dy;
                phase += FlightPhaseDelta;
                remaining--;
                if (slowSteps > 0) rotation = (rotation + 25) & 255;
            }
            frames.Add(new(FlightStartX + (x >> 8),
                FlightStartY + (y >> 8) + CaptureVisual006.Sin(phase >> 8, -30), rotation));
        }
        return frames.ToArray();
    }

    private static (int Mon, int Background)[] BuildReleasePalettes()
    {
        var frames = new List<(int Mon, int Background)>();
        var fade = new SourcePaletteFade005(0, 16);
        while (fade.Active)
        {
            fade.Tick();
            frames.Add((16, fade.Background));
        }
        fade = new SourcePaletteFade005(16, 0);
        for (int age = 0; fade.Active || age <= 16; age++)
        {
            fade.Tick();
            frames.Add((Math.Max(0, 16 - age), fade.Background));
        }
        return frames.ToArray();
    }
}
