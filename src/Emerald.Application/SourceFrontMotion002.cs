namespace Emerald.Application;

/// <summary>Integer translation callbacks for a stable front sprite after a KO.</summary>
public sealed class SourceFrontMotion002
{
    private static readonly (int X, int Y)[] ZigzagDeltas =
        [(-1,-1), (2,0), (-2,2), (2,0), (-2,-2), (2,0), (-2,2), (2,0), (-1,-1)];
    private static readonly (int X, int Y)[] ZigzagFrames = BuildZigzag();
    private readonly string _family;
    public int Duration { get; }

    public static bool Supports(string family) => family is
        "ANIM_H_SLIDE" or "ANIM_V_SLIDE" or "ANIM_V_SHAKE" or "ANIM_V_JUMPS_SMALL" or "ANIM_V_JUMPS_BIG" or
        "ANIM_V_JUMPS_H_JUMPS" or "ANIM_ZIGZAG_FAST";

    public SourceFrontMotion002(string family)
    {
        _family = family;
        Duration = family switch
        {
            "ANIM_H_SLIDE" or "ANIM_V_SLIDE" => 43,
            "ANIM_V_SHAKE" => 41,
            "ANIM_V_JUMPS_SMALL" or "ANIM_V_JUMPS_BIG" => 35,
            "ANIM_V_JUMPS_H_JUMPS" => 67,
            "ANIM_ZIGZAG_FAST" => ZigzagFrames.Length + 2,
            _ => throw new NotSupportedException("Unimplemented front translation " + family)
        };
    }

    public (int X, int Y) At(int age, (int X, int Y) previousOffset)
    {
        if (age < 0) throw new ArgumentOutOfRangeException(nameof(age));
        if (age >= Duration - 2)
            return _family == "ANIM_ZIGZAG_FAST" ? previousOffset : (0, 0);
        return _family switch
        {
            "ANIM_H_SLIDE" => SourceBackMotion002.HorizontalSlideAt(age, 40),
            "ANIM_V_SLIDE" => (0, -CaptureVisual006.Sin(age * 384 / 40 % 256, 6)),
            "ANIM_V_SHAKE" => (0, CaptureVisual006.Sin(age * 60 % 256, 3)),
            "ANIM_V_JUMPS_SMALL" => (0, VerticalJump(age * 12, 3)),
            "ANIM_V_JUMPS_BIG" => (0, VerticalJump(age * 12, 4)),
            "ANIM_V_JUMPS_H_JUMPS" => VerticalAndHorizontalJumps(age * 12),
            "ANIM_ZIGZAG_FAST" => (previousOffset.X + ZigzagFrames[age].X, previousOffset.Y + ZigzagFrames[age].Y),
            _ => throw new InvalidOperationException("Unreviewed front callback")
        };
    }

    private static int VerticalJump(int phase, int amplitude) => phase < 256
        ? -CaptureVisual006.Sin(phase % 128, amplitude * 2)
        : -CaptureVisual006.Sin(phase - 256, amplitude * 3);

    private static (int X, int Y) VerticalAndHorizontalJumps(int phase)
    {
        // The C switch leaves x2 untouched during the third and last phases.
        // Earlier assignments keep it at zero, and phase 756 sets it to one.
        int step = phase % 128;
        int x = (phase / 128) switch
        {
            3 => -(step * 8) / 128,
            4 => step / 8 - 8,
            5 => -(step * 8) / 128 + 8,
            6 => 1,
            _ => 0
        };
        int y = phase / 128 == 2 ? 0 : -CaptureVisual006.Sin(step, 8);
        return (x, y);
    }

    private static (int X, int Y)[] BuildZigzag()
    {
        var frames = new (int X, int Y)[ZigzagDeltas.Length * 6];
        int x = 0, y = 0, index = 0;
        foreach (var delta in ZigzagDeltas)
            for (int i = 0; i < 6; i++)
            {
                x += delta.X;
                y += delta.Y;
                frames[index++] = (x, y);
            }
        return frames;
    }
}
