namespace Emerald.Application;

/// <summary>The existing source TRIANGLE_DOWN back callback, shared by release
/// and post-KO presentation. Nature selects its speed and repetition count.</summary>
public sealed class SourceTriangleDown002
{
    public int Step { get; }
    private readonly int _cycles;
    private int SideSteps => 12 / Step;
    private int TriangleLength => 3 * SideSteps;
    public int Duration => _cycles == 0 ? 0 : _cycles * (TriangleLength + 1) + 1;

    public SourceTriangleDown002(uint personality, bool enabled = true)
    {
        int variant = SourceBackMotion002.NatureVariant(personality);
        Step = variant == 2 ? 1 : 2;
        _cycles = !enabled ? 0 : variant == 0 ? 2 : 1;
    }

    public (int X, int Y) At(int age)
    {
        if (age < 0 || age >= _cycles * (TriangleLength + 1)) return (0, 0);
        int step = age % (TriangleLength + 1) + 1;
        int down = Math.Min(step, SideSteps);
        int across = Math.Clamp(step - SideSteps, 0, SideSteps);
        int up = Math.Clamp(step - 2 * SideSteps, 0, SideSteps);
        return ((down - 2 * across + up) * Step, (down - up) * Step);
    }
}
