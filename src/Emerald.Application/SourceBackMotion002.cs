using Emerald.Core;

namespace Emerald.Application;

/// <summary>Verified back callbacks on the original stable 64x64 sprite.
/// Nature chooses the source variant. All arithmetic uses the shared C sine table.</summary>
public sealed class SourceBackMotion002
{
    private readonly string _family;
    private readonly SourceTriangleDown002? _triangle;
    private readonly int _step, _cycles, _samples;
    public int Duration { get; }
    public int Variant { get; }
    public static bool Supports(string family) => family is "BACK_ANIM_TRIANGLE_DOWN"
        or "BACK_ANIM_CONCAVE_ARC_LARGE" or "BACK_ANIM_CONCAVE_ARC_SMALL" or "BACK_ANIM_H_SLIDE"
        or "BACK_ANIM_CONVEX_DOUBLE_ARC" or "BACK_ANIM_H_VIBRATE" or "BACK_ANIM_H_SHAKE";

    public SourceBackMotion002(string family, uint personality)
    {
        if (!Supports(family)) throw new NotSupportedException("Unimplemented source back callback " + family);
        _family = family;
        Variant = NatureVariant(personality);
        if (family == "BACK_ANIM_TRIANGLE_DOWN")
        {
            _triangle = new(personality);
            Duration = _triangle.Duration;
        }
        else if (family == "BACK_ANIM_H_VIBRATE") Duration = 43;
        else if (family == "BACK_ANIM_H_SHAKE")
        {
            _step = Variant == 0 ? 70 : Variant == 1 ? 60 : 30;
            _samples = 2304 / _step + 1;
            Duration = _samples + 2;
        }
        else if (family == "BACK_ANIM_H_SLIDE")
        {
            _samples = 20 << Variant;
            Duration = _samples + 3;
        }
        else
        {
            _step = Variant == 0 ? 8 : Variant == 1 ? 6 : 4;
            bool convex = family == "BACK_ANIM_CONVEX_DOUBLE_ARC";
            _cycles = convex ? Variant == 0 ? 3 : 2 : Variant == 0 ? 2 : 1;
            _samples = ((convex ? 256 : 255) / _step) + 1;
            Duration = _cycles * (_samples + 1) + 1;
        }
    }

    public static int NatureVariant(uint personality)
    {
        var nature = (NatureId)(personality % 25);
        if (nature is NatureId.Hardy or NatureId.Brave or NatureId.Adamant or NatureId.Naughty
            or NatureId.Impish or NatureId.Hasty or NatureId.Jolly or NatureId.Naive) return 0;
        return nature is NatureId.Lonely or NatureId.Timid or NatureId.Modest or NatureId.Mild
            or NatureId.Quiet or NatureId.Bashful or NatureId.Gentle or NatureId.Careful ? 2 : 1;
    }

    public (int X, int Y) At(int age)
    {
        if (_triangle is not null) return _triangle.At(age);
        if (age < 0 || age >= Duration - 1) return (0, 0);
        if (_family == "BACK_ANIM_H_VIBRATE")
            return age > 40 ? (0,0) : (CaptureVisual006.Sin(age * 128 / 40,
                Variant == 0 ? 12 : Variant == 1 ? 9 : 6) * (age % 2 == 0 ? 1 : -1),0);
        if (_family == "BACK_ANIM_H_SLIDE")
            return HorizontalSlideAt(age, _samples);
        if (_family == "BACK_ANIM_H_SHAKE")
            return age < _samples ? (CaptureVisual006.Sin(age * _step % 256, Variant == 0 ? 6 : 3), 0) : (0, 0);
        int cycle = age / (_samples + 1);
        int sample = age % (_samples + 1);
        if (_family == "BACK_ANIM_CONVEX_DOUBLE_ARC")
        {
            if (sample == _samples) return (0, 0);
            int convexPhase = sample * _step;
            int x = -CaptureVisual006.Sin(convexPhase / 2, 16);
            int y = convexPhase > 159 ? -CaptureVisual006.Sin(convexPhase, 8)
                : convexPhase > 95 ? CaptureVisual006.Sin(96, 6) - CaptureVisual006.Sin((convexPhase - 96) * 2, 4)
                : CaptureVisual006.Sin(convexPhase, 6);
            return (cycle % 2 == 0 ? x : -x, y);
        }
        if (sample == _samples && cycle == _cycles - 1) return (0, 0);
        // The inter-cycle callback wraps data7 and keeps the preceding pose.
        int phase = Math.Min(sample, _samples - 1) * _step;
        int amplitudeX = _family == "BACK_ANIM_CONCAVE_ARC_LARGE" ? 12 : 4;
        int amplitudeY = _family == "BACK_ANIM_CONCAVE_ARC_LARGE" ? 12 : 6;
        // Negation follows the signed right shift, matching -Sin(phase, Ax).
        return (-CaptureVisual006.Sin(phase, amplitudeX),
            amplitudeY - Math.Abs(CaptureVisual006.Sin(phase + 192, amplitudeY)));
    }

    // Shared by the source front and back HorizontalSlide callbacks. The
    // graphics track determines readiness separately from this movement.
    public static (int X, int Y) HorizontalSlideAt(int age, int samples) =>
        age < 0 || age > samples ? (0, 0) : (CaptureVisual006.Sin(age * 384 / samples, 6), 0);
}
