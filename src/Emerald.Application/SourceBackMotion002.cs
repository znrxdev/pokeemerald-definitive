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
        or "BACK_ANIM_CONCAVE_ARC_LARGE" or "BACK_ANIM_CONCAVE_ARC_SMALL" or "BACK_ANIM_H_SLIDE";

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
        else if (family == "BACK_ANIM_H_SLIDE")
        {
            _samples = 20 << Variant;
            Duration = _samples + 3;
        }
        else
        {
            _step = Variant == 0 ? 8 : Variant == 1 ? 6 : 4;
            _cycles = Variant == 0 ? 2 : 1;
            _samples = (255 / _step) + 1;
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
        if (_family == "BACK_ANIM_H_SLIDE")
            return age > _samples ? (0, 0) : (CaptureVisual006.Sin(age * 384 / _samples, 6), 0);
        int cycle = age / (_samples + 1);
        int sample = age % (_samples + 1);
        if (sample == _samples && cycle == _cycles - 1) return (0, 0);
        // The inter-cycle callback wraps data7 and keeps the preceding pose.
        int phase = Math.Min(sample, _samples - 1) * _step;
        int amplitudeX = _family == "BACK_ANIM_CONCAVE_ARC_LARGE" ? 12 : 4;
        int amplitudeY = _family == "BACK_ANIM_CONCAVE_ARC_LARGE" ? 12 : 6;
        // Negation follows the signed right shift, matching -Sin(phase, Ax).
        return (-CaptureVisual006.Sin(phase, amplitudeX),
            amplitudeY - Math.Abs(CaptureVisual006.Sin(phase + 192, amplitudeY)));
    }
}
