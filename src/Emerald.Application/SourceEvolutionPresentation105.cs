namespace Emerald.Application;

/// <summary>
/// Pure evolution graphics on the 60 Hz source callback clock. Tick zero launches
/// the moving background and spiral. At returns the OAM built in that callback,
/// before RunTasks changes sprite visibility or matrices. Text, cries, audio
/// guards, species commitment and gameplay RNG belong to the caller.
/// </summary>
public static class SourceEvolutionPresentation105
{
    public const int ArcStart = 163;
    public const int AffineStart = 262;
    public const int AffineLastCall = 406;
    public const int CircleStart = 672;
    public const int SprayStart = 723;
    public const int SprayEnd = 906;
    public const int ExpSoundTick = 907;
    // The caller waits on the source IsSEPlaying guard before advancing to this tick.
    public const int RestoreTick = 908;
    public const int PostCryTick = 930;
    public const int SprayDrawCount = 160;
    public const int FrontX = 120;
    public const int FrontY = 64;

    public enum Stage
    {
        Spiral, Arc, Affine, Circle, Spray, EvolutionSound,
        RestoreScreen, ReadyForPostCry, CancelAffine, CancelFade, ReadyForPreCry
    }

    public enum CycleCallback { Init, TryEnd, UpdateSize, DestroyedPost }
    public enum ParticleKind { Spiral, Arc, Circle, Spray }

    public readonly record struct CycleFrame(
        CycleCallback Callback, CycleCallback Next, int PreScale, int PostScale,
        int ScaleSpeed, bool ShowingPost, int PreMatrix, int PostMatrix,
        bool AffineEnabled, bool PreVisible, bool PostVisible);

    public readonly record struct CreatureFrame(
        bool Visible, bool AffineEnabled, int PA, int PD, int WhiteCoefficient)
    {
        public int X => FrontX;
        public int Y => FrontY;
        public (int X, int Y) SourcePixel(int dx, int dy) =>
            SourceObjAffine002.Sample(dx, dy, PA, PD, 64, 64);
    }

    public readonly record struct BackgroundFrame(
        bool Visible, int PaletteRow, int InnerX, int InnerY,
        int OuterX, int OuterY, int WhiteCoefficient)
    {
        public int FirstBlend => 8;
        public int SecondBlend => 8;
    }

    /// <summary>The age is relative to SprayStart and is the task spawn callback.</summary>
    public readonly record struct SprayParticle(int Ordinal, int LocalSpawnAge, int Speed, int Amplitude);

    public readonly record struct ParticleFrame(
        ParticleKind Kind, int Ordinal, int X, int Y, int Matrix,
        int MatrixCoefficient, int Subpriority)
    {
        public int Priority => 1;
        public (int X, int Y) SourcePixel(int dx, int dy) =>
            SourceObjAffine002.Sample(dx, dy, MatrixCoefficient, MatrixCoefficient, 8, 8);
    }

    public readonly record struct CancellationFrame(
        int AcceptedTick, int AffineEndsAt, int FadeStartsAt, int CryStartsAt);

    public sealed record Frame(
        Stage Phase, CreatureFrame Pre, CreatureFrame Post, BackgroundFrame Background,
        IReadOnlyList<ParticleFrame> Particles, int ParticleWhiteCoefficient,
        int PlainWhiteCoefficient, int PlainBlackCoefficient);

    private static readonly int[] SparkleMatrices =
        [960, 896, 832, 768, 704, 640, 576, 512, 448, 384, 320, 256];
    private static readonly CycleFrame[] Cycle = BuildCycle();
    private static readonly (int Row, int LoadedAt)[] BackgroundRows = BuildBackgroundRows();

    public static CycleFrame CycleAt(int localCall)
    {
        if (localCall < 0 || localCall > AffineLastCall)
            throw new ArgumentOutOfRangeException(nameof(localCall));
        return Cycle[localCall];
    }

    public static bool CanCancel(int tick, bool bHeld, bool otherKeyHeld, bool canStop = true) =>
        bHeld && !otherKeyHeld && canStop &&
        tick > AffineStart && tick <= AffineStart + AffineLastCall;

    public static CancellationFrame CancellationAt(int acceptedTick)
    {
        if (!CanCancel(acceptedTick, true, false))
            throw new ArgumentOutOfRangeException(nameof(acceptedTick));
        bool needsEndCallback = CycleAt(acceptedTick - AffineStart).Callback == CycleCallback.UpdateSize;
        int end = acceptedTick + (needsEndCallback ? 1 : 0);
        return new(acceptedTick, end, end + 1, end + 1 + FadeEndAge(0));
    }

    /// <summary>Explicit Random() calls at a spray task age, including its unused id argument.</summary>
    public static int SprayDrawCountAt(int localAge)
    {
        if (localAge == 1) return 16;
        return localAge >= 2 && localAge <= 50 && localAge != 33 ? 3 : 0;
    }

    /// <summary>Accepts a completed spawn prefix: empty, or 16 + 3*n draws, up to 160.</summary>
    public static IReadOnlyList<SprayParticle> CreateSpray(ReadOnlySpan<ushort> availableDraws)
    {
        if (availableDraws.Length == 0) return Array.Empty<SprayParticle>();
        if (availableDraws.Length < 16 || availableDraws.Length > SprayDrawCount ||
            (availableDraws.Length - 16) % 3 != 0)
            throw new ArgumentException("Supply complete source spawn batches.", nameof(availableDraws));

        var particles = new SprayParticle[8 + (availableDraws.Length - 16) / 3];
        for (int i = 0; i < 8; i++)
            particles[i] = new(i, 1, 3 - availableDraws[2 * i] % 7, 48 + (availableDraws[2 * i + 1] & 63));
        for (int i = 8; i < particles.Length; i++)
        {
            int draw = 16 + (i - 8) * 3;
            particles[i] = new(i, SpraySpawnAge(i), 3 - availableDraws[draw + 1] % 7,
                48 + (availableDraws[draw + 2] & 63));
        }
        return Array.AsReadOnly(particles);
    }

    public static Frame At(int tick, IReadOnlyList<SprayParticle> spray, int? canceledAt = null)
    {
        ArgumentNullException.ThrowIfNull(spray);
        if (tick < 0) throw new ArgumentOutOfRangeException(nameof(tick));
        CancellationFrame? cancellation = canceledAt is int accepted ? CancellationAt(accepted) : null;
        bool cancelActive = cancellation is { } plan && tick >= plan.AcceptedTick;
        Stage stage = StageAt(tick, cancelActive ? cancellation : null);

        int monWhite = tick < AffineStart ? FadeCoefficientAt(tick, 10, 0, 16) : 16;
        if (cancelActive)
            monWhite = FadeCoefficientAt(tick - cancellation!.Value.FadeStartsAt, 0, 16, 0);
        else if (tick >= SprayStart + 33)
            monWhite = FadeCoefficientAt(tick - (SprayStart + 33), 16, 16, 0);

        CycleFrame cycle = Cycle[0];
        bool nativePre = tick <= AffineStart;
        bool nativePost = tick > AffineStart + AffineLastCall;
        if (tick > AffineStart && !nativePost)
            cycle = Cycle[tick - AffineStart - 1];

        if (cancelActive)
        {
            var cancel = cancellation!.Value;
            nativePre = tick > cancel.AffineEndsAt;
            nativePost = false;
            if (!nativePre) cycle = Cycle[cancel.AcceptedTick - AffineStart - 1];
        }

        CreatureFrame pre;
        CreatureFrame post;
        if (nativePre)
        {
            pre = new(true, false, 256, 256, monWhite);
            post = new(false, false, 256, 256, monWhite);
        }
        else if (nativePost)
        {
            pre = new(false, false, 256, 256, monWhite);
            post = new(true, false, 256, 256, monWhite);
        }
        else
        {
            pre = new(cycle.PreVisible, true, cycle.PreMatrix, cycle.PreMatrix, monWhite);
            post = new(cycle.PostVisible, true, cycle.PostMatrix, cycle.PostMatrix, monWhite);
        }

        var particles = new List<ParticleFrame>();
        AddSpiral(tick, particles);
        AddArc(tick, particles);
        if (!cancelActive && canceledAt is null)
        {
            AddCircle(tick, particles);
            AddSpray(tick, spray, particles);
        }

        int particleWhite = canceledAt is null ? FlashWhiteAt(tick) : 0;
        BackgroundFrame background = BackgroundAt(tick, cancelActive);
        int plainWhite = cancelActive && tick >= cancellation!.Value.FadeStartsAt
            ? FadeCoefficientAt(tick - cancellation!.Value.FadeStartsAt, 0, 16, 0) : 0;
        int plainBlack = cancelActive ? tick < cancellation!.Value.FadeStartsAt ? 16 : 0
            : tick >= RestoreTick ? FadeCoefficientAt(tick - RestoreTick, 0, 16, 0) : 16;
        return new(stage, pre, post, background, particles.AsReadOnly(), particleWhite,
            plainWhite, plainBlack);
    }

    public static int FadeEndAge(int delay)
    {
        if (delay is < 0 or > 63) throw new ArgumentOutOfRangeException(nameof(delay));
        return 8 * (delay + 2) + 6;
    }

    /// <summary>Full-mask pass at age zero, OBJ repeat next, then delay before the next full pass.</summary>
    public static int FadeCoefficientAt(int age, int delay, int from, int to)
    {
        if (delay is < 0 or > 63) throw new ArgumentOutOfRangeException(nameof(delay));
        if (from is < 0 or > 16 || to is < 0 or > 16 || Math.Abs(from - to) != 16)
            throw new ArgumentOutOfRangeException(nameof(from));
        if (age < 0) return from;
        int distance = Math.Min(16, 2 * (age / (delay + 2)));
        return from < to ? from + distance : from - distance;
    }

    private static Stage StageAt(int tick, CancellationFrame? cancellation)
    {
        if (cancellation is { } cancel)
        {
            if (tick < cancel.FadeStartsAt) return Stage.CancelAffine;
            return tick < cancel.CryStartsAt ? Stage.CancelFade : Stage.ReadyForPreCry;
        }
        return tick switch
        {
            < ArcStart => Stage.Spiral,
            < AffineStart => Stage.Arc,
            < CircleStart => Stage.Affine,
            < SprayStart => Stage.Circle,
            < ExpSoundTick => Stage.Spray,
            < RestoreTick => Stage.EvolutionSound,
            < PostCryTick => Stage.RestoreScreen,
            _ => Stage.ReadyForPostCry
        };
    }

    private static BackgroundFrame BackgroundAt(int tick, bool cancelActive)
    {
        var row = BackgroundRows[Math.Min(tick, BackgroundRows.Length - 1)];
        int angle = 5 * ((tick % 256 + 1) % 256);
        int innerX = tick < 733 ? 8 + Cos(angle, 4) : 0;
        int innerY = tick < 733 ? 16 + Sin(angle, 4) : 0;
        int outerX = tick < 733 ? 8 + Cos(angle + 128, 4) : 256;
        int outerY = tick < 733 ? 16 + Sin(angle + 128, 4) : 0;

        int white = FlashWhiteAt(tick);
        // Palette loads run after the fade task and replace both palette buffers.
        int latestFullPass = tick >= SprayStart + 33
            ? SprayStart + 33 + (tick - SprayStart - 33) / 18 * 18
            : tick >= SprayStart ? SprayStart + (tick - SprayStart) / 2 * 2 : -1;
        if (row.LoadedAt >= latestFullPass) white = 0;
        return new(!cancelActive && tick < RestoreTick, row.Row, innerX, innerY, outerX, outerY, white);
    }

    private static int FlashWhiteAt(int tick)
    {
        if (tick < SprayStart) return 0;
        return tick < SprayStart + 33
            ? FadeCoefficientAt(tick - SprayStart, 0, 0, 16)
            : FadeCoefficientAt(tick - SprayStart - 33, 16, 16, 0);
    }

    private static void AddSpiral(int tick, List<ParticleFrame> frames)
    {
        for (int batch = 0; batch < 8; batch++)
        {
            int age = tick - (1 + 8 * batch) - 1;
            if (age is < 0 or > 80) continue;
            int amplitude = 48 - age / 2;
            int matrix = Math.Min(31, (48 - (age + 1) / 2) / 4 + 20);
            for (int i = 0; i < 4; i++)
            {
                int phase = batch * 16 + i * 64 + 4 * age;
                int y = Sin(phase, amplitude) / 4;
                frames.Add(Particle(ParticleKind.Spiral, batch * 4 + i,
                    120 + Cos(phase, amplitude), 88 - age * age / 80 + y,
                    matrix, y > 0 ? 1 : 20));
            }
        }
    }

    private static void AddArc(int tick, List<ParticleFrame> frames)
    {
        for (int batch = 0; batch < 6; batch++)
        {
            int age = tick - (ArcStart + 1 + batch) - 1;
            if (age is < 0 or > 20) continue;
            int amplitude = age == 0 ? 8 : 8 + Sin((age - 1) * 4, 40);
            for (int i = 0; i < 9; i++)
                frames.Add(Particle(ParticleKind.Arc, batch * 9 + i,
                    120 + Cos(i * 16, amplitude), 8 + age * age / 5 + Sin(i * 16, amplitude) / 4, 25, 1));
        }
    }

    private static void AddCircle(int tick, List<ParticleFrame> frames)
    {
        for (int batch = 0; batch < 2; batch++)
        {
            int age = tick - (CircleStart + 1 + batch * 32) - 1;
            int speed = batch == 0 ? 4 : 8;
            if (age < 0 || age >= (120 - 8) / speed) continue;
            int amplitude = 120 - speed * age;
            for (int i = 0; i < 16; i++)
                frames.Add(Particle(ParticleKind.Circle, batch * 16 + i,
                    120 + Cos(i * 16 + 4 * age, amplitude),
                    56 + Sin(i * 16 + 4 * age, amplitude), 31, 1));
        }
    }

    private static void AddSpray(int tick, IReadOnlyList<SprayParticle> spray, List<ParticleFrame> frames)
    {
        foreach (var particle in spray)
        {
            if (particle.Ordinal is < 0 or > 55 || particle.LocalSpawnAge != SpraySpawnAge(particle.Ordinal) ||
                particle.Speed is < -3 or > 3 || particle.Amplitude is < 48 or > 111)
                throw new ArgumentException("Invalid source spray particle parameters.", nameof(spray));
            int age = tick - SprayStart - particle.LocalSpawnAge - 1;
            if (age is < 0 or >= 128) continue;
            int matrix = Math.Max(20, 31 - (age + 1) * 12 / 128);
            frames.Add(Particle(ParticleKind.Spray, particle.Ordinal,
                120 + particle.Speed * age / 3,
                57 + age / 4 - Sin(age, particle.Amplitude), matrix, age + 1 > 64 ? 1 : 20));
        }
    }

    private static int SpraySpawnAge(int ordinal) => ordinal < 8 ? 1 : ordinal < 39 ? ordinal - 6 : ordinal - 5;

    private static ParticleFrame Particle(ParticleKind kind, int ordinal, int x, int y, int matrix, int subpriority) =>
        new(kind, ordinal, x, y, matrix, SparkleMatrices[matrix - 20], subpriority);

    private static int Sin(int phase, int amplitude) => CaptureVisual006.Sin(phase, amplitude);
    private static int Cos(int phase, int amplitude) => CaptureVisual006.Sin(phase + 64, amplitude);

    private static CycleFrame[] BuildCycle()
    {
        var frames = new List<CycleFrame>(AffineLastCall + 1);
        int pre = 256, post = 16, speed = 8;
        bool showingPost = false;
        CycleCallback callback = CycleCallback.Init;
        while (true)
        {
            CycleCallback next;
            bool complete = callback == CycleCallback.TryEnd && speed == 128;
            if (callback == CycleCallback.Init)
            {
                next = CycleCallback.TryEnd;
            }
            else if (callback == CycleCallback.TryEnd)
            {
                if (complete) next = CycleCallback.DestroyedPost;
                else
                {
                    speed += 2;
                    showingPost = !showingPost;
                    next = CycleCallback.UpdateSize;
                }
            }
            else
            {
                pre = Math.Clamp(pre + (showingPost ? -speed : speed), 16, 256);
                post = Math.Clamp(post + (showingPost ? speed : -speed), 16, 256);
                bool atExtremes = showingPost ? pre == 16 && post == 256 : pre == 256 && post == 16;
                next = atExtremes ? CycleCallback.TryEnd : CycleCallback.UpdateSize;
            }
            frames.Add(new(callback, next, pre, post, speed, showingPost,
                65536 / pre, 65536 / post, !complete, !complete, true));
            if (complete) break;
            callback = next;
        }
        if (frames.Count != AffineLastCall + 1)
            throw new InvalidDataException("Source evolution affine cycle did not match its finite contract.");
        return frames.ToArray();
    }

    private static (int Row, int LoadedAt)[] BuildBackgroundRows()
    {
        (int Start, int End, int Cycles, int Delay)[] controls =
            [(0, 12, 1, 6), (13, 36, 5, 2), (13, 24, 1, 2), (37, 49, 1, 6)];
        var frames = new (int Row, int LoadedAt)[734];
        int stage = 0, row = 0, cycles = 0, timer = 0, loadedRow = -1, loadedAt = -1;
        for (int tick = 0; tick < frames.Length; tick++)
        {
            if (tick >= 20 && timer++ > controls[stage].Delay)
            {
                if (row == controls[stage].End)
                {
                    if (++cycles == controls[stage].Cycles)
                    {
                        stage++;
                        cycles = 0;
                    }
                    if (stage < controls.Length) row = controls[stage].Start;
                }
                else
                {
                    loadedRow = row++;
                    loadedAt = tick;
                    timer = 0;
                }
            }
            frames[tick] = (loadedRow, loadedAt);
        }
        return frames;
    }
}
