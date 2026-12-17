using Emerald.Application;
using Godot;

public partial class BattleOverlay
{
    private void DrawBideRelease(BattleVisualEvent clip, int tick)
    {
        int target = clip.Actor ^ 1;
        var center = BattlerAnchor(target);
        int shake = BidePresentation.At(true, tick).TargetX;
        foreach (var impact in BidePresentation.Impacts)
        {
            if (tick < impact.Tick || tick >= impact.Tick + 12) continue;
            Vector2 point = center + new Vector2(shake + impact.X, impact.Y);
            Particle("impact", point, 32, 32);
        }
    }
}
