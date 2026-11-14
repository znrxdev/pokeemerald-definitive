namespace Emerald.Application;

public readonly record struct SourceAffinePose002(int X, int Y, int PA, int PD, bool DoubleSize)
{
    public int PB {get;init;}
    public int PC {get;init;}
    public static SourceAffinePose002 Identity => new(0,0,256,256,false);
}

/// <summary>Source affine callbacks for the verified front and back families.
/// One transient evaluator supplies both motion and native OBJ coefficients.</summary>
public sealed class SourceAffineMotion002
{
    private readonly bool _front;
    private readonly string _family;
    private readonly int _variant;
    private readonly int _samples, _amplitude, _cycles, _squishPeriod;
    private readonly SourceAffinePose002[]? _frames;
    public int Duration { get; }

    public static bool SupportsFront(string family) => family is
        "ANIM_V_STRETCH" or "ANIM_V_SQUISH_AND_BOUNCE" or "ANIM_V_SQUISH_AND_BOUNCE_SLOW" or
        "ANIM_SWING_CONCAVE" or "ANIM_H_SLIDE_WOBBLE" or "ANIM_H_PIVOT" or "ANIM_V_SLIDE_WOBBLE" or
        "ANIM_CIRCULAR_STRETCH_TWICE" or "ANIM_BOUNCE_ROTATE_TO_SIDES_SLOW";

    public SourceAffineMotion002(string family, uint personality)
    {
        if (!SupportsFront(family) && family is not ("BACK_ANIM_V_STRETCH" or "BACK_ANIM_JOLT_RIGHT"
            or "BACK_ANIM_H_SPRING_REPEATED" or "BACK_ANIM_SHRINK_GROW_VIBRATE" or "BACK_ANIM_DIP_RIGHT_SIDE"))
            throw new NotSupportedException("Unimplemented source affine callback " + family);
        _front = family == "ANIM_V_STRETCH";
        _family = family;
        int variant = SupportsFront(family) ? 2 : SourceBackMotion002.NatureVariant(personality);
        _variant = variant;
        if (family is "BACK_ANIM_JOLT_RIGHT" or "BACK_ANIM_DIP_RIGHT_SIDE")
        {
            _frames = family == "BACK_ANIM_JOLT_RIGHT" ? Jolt(variant) : Dip(variant);
            Duration = _frames.Length + 1;
        }
        else if (family == "BACK_ANIM_H_SPRING_REPEATED") Duration = 67;
        else if (family == "BACK_ANIM_SHRINK_GROW_VIBRATE") Duration = variant == 1 ? 43 : 83;
        else if (family == "ANIM_CIRCULAR_STRETCH_TWICE") Duration = 43;
        else if (family is "ANIM_SWING_CONCAVE" or "ANIM_H_SLIDE_WOBBLE" or "ANIM_H_PIVOT" or "ANIM_V_SLIDE_WOBBLE")
            Duration = 103;
        else if (family == "ANIM_BOUNCE_ROTATE_TO_SIDES_SLOW") Duration = 169;
        else if (family is "ANIM_V_SQUISH_AND_BOUNCE" or "ANIM_V_SQUISH_AND_BOUNCE_SLOW")
        {
            _squishPeriod = family == "ANIM_V_SQUISH_AND_BOUNCE" ? 16 : 32;
            Duration = 3 * _squishPeriod + 3;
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
        if (_frames is not null) return _frames[age];
        if (_squishPeriod != 0) return SquishBounce(age);
        if (_family == "ANIM_CIRCULAR_STRETCH_TWICE")
        {
            if (age == 0) return SourceAffinePose002.Identity with { DoubleSize = true };
            if (age > 40) return SourceAffinePose002.Identity;
            int angle = age * 512 / 40;
            return new(0, 0, 256 + CaptureVisual006.Sin(angle, 32),
                256 + CaptureVisual006.Sin(angle + 64, 32), true);
        }
        if (_family is "ANIM_SWING_CONCAVE" or "ANIM_H_SLIDE_WOBBLE" or "ANIM_H_PIVOT" or "ANIM_V_SLIDE_WOBBLE")
            return SlideAndRotate(age);
        if (_family == "ANIM_BOUNCE_ROTATE_TO_SIDES_SLOW") return BounceAndRotate(age);
        if (_family == "BACK_ANIM_H_SPRING_REPEATED")
        {
            if (age > 64) return SourceAffinePose002.Identity;
            int step = _variant == 2 ? 4 : 8;
            int x = CaptureVisual006.Sin(age * step, _variant == 1 ? 8 : 16);
            // BeginAffineAnim publishes identity over the wrapper's first PA.
            int springPa = age == 0 ? 256 : 256 + CaptureVisual006.Sin(((age + 1) * step % 64) * 2,128);
            return new(x,0,springPa,256,true);
        }
        if (_family == "BACK_ANIM_SHRINK_GROW_VIBRATE")
        {
            int maximum = _variant == 1 ? 40 : 80;
            if (age > maximum) return SourceAffinePose002.Identity;
            int period = _variant == 2 ? 80 : 40;
            int sine = CaptureVisual006.Sin((age % period) * 256 / period,age % 2 == 0 ? 32 : 8);
            return new(0,sine / 8,256 + sine,256 + sine,true);
        }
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

    private SourceAffinePose002 SquishBounce(int age)
    {
        int period = _squishPeriod;
        if (age > 3 * period) return SourceAffinePose002.Identity;
        int step = 128 / period;
        int compression = CaptureVisual006.Sin(age * step & 255, 32);
        int jumpPhase = Math.Clamp(age - period, 0, period - 1) * step;
        int correction = compression > 0 ? -compression / 8 : 0;
        int y = -CaptureVisual006.Sin(jumpPhase, 10) - correction;
        return new(0, y, 256 - compression, 256 + compression, true);
    }

    private SourceAffinePose002 SlideAndRotate(int age)
    {
        if (age > 100) return SourceAffinePose002.Identity;
        int phase = age * 256 / 100;
        int rotationPhase = _family is "ANIM_H_SLIDE_WOBBLE" or "ANIM_V_SLIDE_WOBBLE"
            ? age * 512 / 100 : phase;
        var (x, y) = _family switch
        {
            "ANIM_SWING_CONCAVE" => (-CaptureVisual006.Sin(phase, 10), 0),
            "ANIM_H_SLIDE_WOBBLE" => (CaptureVisual006.Sin(phase, 8), 0),
            _ => (0, CaptureVisual006.Sin(phase, 10))
        };
        return SourceObjRotation002.At(x, y, CaptureVisual006.Sin(rotationPhase, 3276));
    }

    private static SourceAffinePose002 BounceAndRotate(int age)
    {
        if (age >= 167) return SourceAffinePose002.Identity;
        int length, start, end, step;
        if (age < 17)
        {
            (start, end, length, step) = (0, 8, 16, age);
        }
        else
        {
            int segment = (age - 17) / 25;
            start = segment % 2 == 0 ? 8 : -8;
            end = segment == 5 ? 0 : -start;
            length = 24;
            step = (age - 17) % 25;
        }
        int x = start + (end - start) * step / length;
        int y = -CaptureVisual006.Sin(step * 128 / length, 10);
        return SourceObjRotation002.At(x, y, -512 * x);
    }

    private static SourceAffinePose002[] Dip(int variant)
    {
        int samples = variant == 0 ? 30 : variant == 1 ? 60 : 90;
        int cycles = variant == 0 ? 2 : 1;
        var frames = new List<SourceAffinePose002>();
        for (int cycle = 0; cycle < cycles; cycle++)
        {
            for (int n = cycle == 0 ? 0 : 1; n <= samples; n++)
            {
                int j = CaptureVisual006.Sin(n * 128 / samples,8);
                frames.Add(SourceObjRotation002.At(CaptureVisual006.Sin(j + 64,32) - 32,
                    CaptureVisual006.Sin(j,32), -j * 256));
            }
            frames.Add(SourceAffinePose002.Identity with {DoubleSize=cycle < cycles - 1});
        }
        return frames.ToArray();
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
