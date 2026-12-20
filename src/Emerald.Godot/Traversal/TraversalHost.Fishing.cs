using Emerald.Application;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private Line2D? _fishingLine;
    private Label? _fishingPrompt;

    private void PresentFishing()
    {
        if (_session.Fishing is not { } fishing)
        {
            _fishingLine?.Hide();
            _fishingPrompt?.Hide();
            return;
        }

        if (_fishingLine is null)
        {
            _fishingLine = new Line2D { Width = 1, DefaultColor = new Color("f4ead0"), ZIndex = 6 };
            _actorLayer.AddChild(_fishingLine);
        }

        if (_fishingPrompt is null)
        {
            var layer = new CanvasLayer { Layer = 94 };
            _viewport.AddChild(layer);
            _fishingPrompt = Text("", 11);
            _fishingPrompt.HorizontalAlignment = HorizontalAlignment.Center;
            _fishingPrompt.Position = new Vector2(4, 130);
            _fishingPrompt.Size = new Vector2(232, 26);
            _fishingPrompt.AddThemeColorOverride("font_outline_color", new Color("182223"));
            _fishingPrompt.AddThemeConstantOverride("outline_size", 4);
            layer.AddChild(_fishingPrompt);
        }

        Vector2 direction = fishing.Facing switch
        {
            Facing.Up => Vector2.Up,
            Facing.Down => Vector2.Down,
            Facing.Left => Vector2.Left,
            _ => Vector2.Right
        };
        Vector2 hand = _avatar.Position + new Vector2(0, -10);
        float reach = fishing.Phase == FishingPhase.Casting ? Mathf.Clamp(fishing.ElapsedTicks / 18f, 0, 1) : 1;
        Vector2 tip = hand + direction * (9 * reach) + Vector2.Up * (4 * reach);
        Vector2 floatPosition = _avatar.Position + direction * (16 * reach);
        if (fishing.Phase == FishingPhase.Bite)
            floatPosition.Y += fishing.ElapsedTicks % 8 < 4 ? 1 : 3;
        _fishingLine.Points = [hand.Round(), tip.Round(), floatPosition.Round()];
        _fishingLine.Visible = fishing.Phase is FishingPhase.Casting or FishingPhase.Waiting or FishingPhase.Bite;
        _fishingPrompt.Text = fishing.Phase switch
        {
            FishingPhase.Bite => Tr("A bite! Reel in!"),
            FishingPhase.NoBite => Tr("Nothing bit."),
            FishingPhase.Escaped => Tr("It got away!"),
            _ => ""
        };
        _fishingPrompt.Visible = _fishingPrompt.Text.Length > 0;
    }
}
