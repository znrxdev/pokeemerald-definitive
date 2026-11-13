namespace Emerald.Application;

public readonly record struct SourceAffinePose002(int X, int Y, int PA, int PD, bool DoubleSize)
{
    public static SourceAffinePose002 Identity => new(0,0,256,256,false);
}

/// <summary>Source diagonal-affine wave and identity-affine jolt callbacks.
/// One transient evaluator supplies both motion and native OBJ coefficients.</summary>
public sealed class SourceAffineMotion002
{
    private readonly bool _front;
    private readonly int _samples, _amplitude, _cycles;
    private readonly SourceAffinePose002[]? _jolt;
    public int Duration { get; }

    public SourceAffineMotion002(string family, uint personality)
    {
        if (family is not ("BACK_ANIM_V_STRETCH" or "ANIM_V_STRETCH" or "BACK_ANIM_JOLT_RIGHT"))
            throw new NotSupportedException("Unimplemented source affine callback " + family);
        _front = family == "ANIM_V_STRETCH";
        int variant = _front ? 2 : SourceBackMotion002.NatureVariant(personality);
        if (family == "BACK_ANIM_JOLT_RIGHT")
        {
            _jolt = Jolt(variant);
            Duration = _jolt.Length + 1;
        }
        else
        {
            _samples = variant == 0 ? 20 : variant == 1 ? 30 : 40;
            _amplitude = variant == 0 ? 70 : variant == 1 ? 60 : 40;
            _cycles = variant == 0 ? 2 : 1;
            Duration = _cycles * (_samples + 2) + 1;
        }
    }

    public SourceAffinePose002 At(int age)
    {
        if (age < 0 || age >= Duration - 1) return SourceAffinePose002.Identity;
        if (_jolt is not null) return _jolt[age];
        int cycle = age / (_samples + 2), n = age % (_samples + 2);
        if (n > _samples)
            return SourceAffinePose002.Identity with { DoubleSize = cycle < _cycles - 1 };
        int phase = n * 128 / _samples;
        int quarter = _samples / 4;
        int wobble = n >= quarter && n < 3 * quarter ? (n - quarter + 1) * 51 : 0;
        int pa = 256 + CaptureVisual006.Sin(phase, 16);
        int pd = 256 - CaptureVisual006.Sin(phase, _amplitude) - CaptureVisual006.Sin(wobble, _amplitude / 5);
        return new(0, _front ? -(256 - pd) / 8 : 0, pa, pd, true);
    }

    private static SourceAffinePose002[] Jolt(int variant)
    {
        int retreat = variant == 0 ? 2 : 1;
        int limit = variant == 0 ? 12 : variant == 1 ? 8 : 6;
        int repetitions = variant == 0 ? 16 : variant == 1 ? 12 : 6;
        int amplitude = variant == 0 ? 4 : 2;
        int x = 0, acceleration = 2, state = 0;
        var frames = new List<SourceAffinePose002> { new(0,0,256,256,true) };
        while (frames.Count < 256)
        {
            bool terminal = false;
            switch (state)
            {
                case 0: x -= retreat; if (x <= -limit) { x = -limit; state = 1; } break;
                case 1: x += acceleration++; if (x >= 0) state = 2; break;
                case 2: x += acceleration++; if (x > limit) { x = limit; state = 3; } break;
                case 3:
                    if (repetitions-- > 0) { x += amplitude; amplitude = -amplitude; }
                    else state = 4;
                    break;
                case 4: x -= 2; if (x <= 0) { x = 0; terminal = true; } break;
            }
            frames.Add(new(x,0,256,256,!terminal));
            if (terminal) return frames.ToArray();
        }
        throw new InvalidDataException("Source jolt callback failed to terminate.");
    }
}
