using Emerald.Application;
using Godot;

public partial class TraversalHost
{
    private static readonly Color FloorHoleEdge = new("635047");
    private static readonly Color FloorHoleDark = new("171218");
    private static readonly Color FloorDust = new("c9ad87");
    private Node2D? _floorDropEffect;
    private FloorDropStage _floorDropStage;
    private float _floorDropProgress;

    private void PresentFloorDrop(float fraction)
    {
        if (_session.FloorDropPresentation is not { } fall)
        {
            _floorDropEffect?.Hide();
            return;
        }

        if (_floorDropEffect is null)
        {
            _floorDropEffect = new Node2D { Name = "FloorDropEffect", ZIndex = -1 };
            _actorLayer.AddChild(_floorDropEffect);
            _floorDropEffect.Draw += DrawFloorDrop;
        }

        _floorDropStage = fall.Stage;
        _floorDropProgress = Math.Clamp((fall.ElapsedTicks + fraction) / fall.DurationTicks, 0, 1);
        _floorDropEffect.Position = _avatar.Position;
        _floorDropEffect.Show();
        _floorDropEffect.QueueRedraw();

        float darkness;
        if (fall.Stage == FloorDropStage.Collapse)
        {
            float sinking = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.25f, 0.74f, _floorDropProgress));
            Rect2 frame = _avatar.RegionRect;
            int submerged = Mathf.RoundToInt(sinking * (frame.Size.Y - 1));
            // El recorte mantiene los pies bajo el borde sin desplazar la cámara ni la casilla.
            _avatar.RegionRect = new Rect2(frame.Position, frame.Size - new Vector2(0, submerged));
            _avatar.Position += new Vector2(0, submerged / 2f).Round();
            darkness = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.62f, 0.96f, _floorDropProgress));
        }
        else
        {
            float falling = Math.Min(_floorDropProgress / 0.62f, 1);
            _avatar.Position -= new Vector2(0, Mathf.Round(56 * (1 - falling * falling)));
            darkness = 1 - Mathf.SmoothStep(0, 1, Math.Min(_floorDropProgress / 0.33f, 1));
        }
        _warpShade.Color = new Color(0, 0, 0, darkness);
    }

    private void DrawFloorDrop()
    {
        var effect = _floorDropEffect!;
        if (_floorDropStage == FloorDropStage.Collapse)
        {
            int radius = Math.Clamp(Mathf.RoundToInt(3 + _floorDropProgress * 12), 3, 8);
            effect.DrawRect(new Rect2(-radius, -5, radius * 2, 5), FloorHoleEdge);
            effect.DrawRect(new Rect2(1 - radius, -7, radius * 2 - 2, 9), FloorHoleEdge);
            effect.DrawRect(new Rect2(1 - radius, -5, radius * 2 - 2, 5), FloorHoleDark);
            effect.DrawRect(new Rect2(2 - radius, -6, radius * 2 - 4, 7), FloorHoleDark);
            DrawFloorDust(effect, Math.Min(_floorDropProgress * 1.9f, 1));
            return;
        }

        effect.DrawRect(new Rect2(-4, -2, 8, 3), new Color(0.1f, 0.07f, 0.08f, 0.65f));
        if (_floorDropProgress >= 0.62f)
            DrawFloorDust(effect, (_floorDropProgress - 0.62f) / 0.38f);
    }

    private static void DrawFloorDust(Node2D effect, float age)
    {
        if (age >= 1) return;
        Color tint = FloorDust with { A = 1 - age };
        for (int side = -1; side <= 1; side += 2)
        {
            for (int grain = 0; grain < 3; grain++)
            {
                var point = new Vector2(side * (4 + age * (5 + grain * 4)),
                    -1 - grain - (2 + grain) * Mathf.Sin(age * Mathf.Pi)).Round();
                effect.DrawRect(new Rect2(point, new Vector2(2, 2)), tint);
            }
        }
    }
}
