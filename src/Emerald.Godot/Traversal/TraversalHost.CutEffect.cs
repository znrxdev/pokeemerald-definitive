using Emerald.Application;
using Emerald.Content;
using Godot;

public partial class TraversalHost
{
    private FieldMoveEffect? _lastCut;
    private Node2D? _cutBurst;
    private int _cutFrame;

    private void UpdateCutEffect()
    {
        var world = _session.Snapshot;
        var effect = _session.Events?.LastFieldEffect;
        long frame = world.Tick - (effect?.Tick ?? 0);
        if (effect is not { Move: FieldMove.Cut } || effect.Target.Map != world.Map || frame is < 0 or >= 20)
        {
            if (_cutBurst is { Visible: true }) _cutBurst.Hide();
            return;
        }
        if (_cutBurst is null)
        {
            _cutBurst = new Node2D { Name = "CutBurst", ZIndex = 1 };
            _actorLayer.AddChild(_cutBurst);
            _cutBurst.Draw += DrawCutBurst;
        }
        if (_lastCut != effect)
        {
            _lastCut = effect;
            _sourceSounds?.PlayUiCue("SE_M_SCRATCH");
            _cutBurst.Position = Pixel(effect.Target.Map, effect.Target.X, effect.Target.Y) + new Vector2(0, -9);
            _cutBurst.Show();
        }
        _cutFrame = (int)frame;
        _cutBurst.QueueRedraw();
    }

    private void DrawCutBurst()
    {
        int t = _cutFrame;
        if (t < 8)
        {
            int start = Math.Max(0, (t - 3) * 5);
            int end = Math.Min(20, (t + 1) * 5);
            for (int x = start; x < end; x++)
            {
                int y = 8 - x + (x - 10) * (x - 10) / 28;
                _cutBurst!.DrawRect(new Rect2(x - 10, y, 1, 3), new Color("6fbbac"));
                _cutBurst.DrawRect(new Rect2(x - 10, y, 1, 2), new Color("ffffd6"));
            }
        }
        if (t < 3) return;
        float age = t - 3;
        for (int i = 0; i < 8; i++)
        {
            float speed = (i % 2 == 0 ? -1 : 1) * (0.45f + i * 0.085f);
            float rise = 1.25f + (i * 3 % 5) * 0.3f;
            var p = new Vector2(speed * age, age * (0.16f * age - rise)).Round();
            if (p.Y > 9) continue;
            bool flat = (t / 3 + i) % 2 == 0;
            _cutBurst!.DrawRect(new Rect2(p, flat ? new Vector2(3, 2) : new Vector2(2, 3)), new Color("326027"));
            _cutBurst.DrawRect(new Rect2(p, flat ? new Vector2(2, 1) : new Vector2(1, 2)), new Color("b4da4e"));
        }
    }
}
