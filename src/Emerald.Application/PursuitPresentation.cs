namespace Emerald.Application;

/// <summary>Dark fade, impact and target shake adapted to the Godot scene.</summary>
public static class PursuitPresentation
{
    public const int Duration = 56;
    public const int ImpactTick = 18;
    public const string ImpactSound = "SE_M_COMET_PUNCH";

    public readonly record struct Frame(float Darkness, float ImpactScale, int TargetX);

    public static Frame At(int tick, bool interceptsSwitch)
    {
        float fade = Math.Min(tick / 15f, (Duration - 1 - tick) / 15f);
        int impactAge = tick - ImpactTick;
        float scale = impactAge is >= 0 and < 10
            ? (interceptsSwitch ? 1f : 0.75f) * (1 - impactAge / 16f) : 0;
        int shake = impactAge is >= 0 and < 12
            ? (impactAge / 2 % 2 == 0 ? -2 : 2) : 0;
        return new(0.56f * Math.Clamp(fade, 0, 1), scale, shake);
    }
}
