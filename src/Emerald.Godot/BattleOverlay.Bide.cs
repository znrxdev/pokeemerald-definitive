using Emerald.Application;
using Godot;

public partial class BattleOverlay066
{
    private void DrawBideRelease(BattleVisualEvent003 clip, int tick)
    {
        int target = clip.Actor ^ 1;
        var center = Anchor003(target);
        int shake = BidePresentation.At(true, tick).TargetX;
        foreach (var impact in BidePresentation.Impacts)
        {
            if (tick < impact.Tick || tick >= impact.Tick + 12) continue;
            Vector2 point = center + new Vector2(shake + impact.X, impact.Y);
            Particle003("impact", point, 32, 32);
        }
    }
}
