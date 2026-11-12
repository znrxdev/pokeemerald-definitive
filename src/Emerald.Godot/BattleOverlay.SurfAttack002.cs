using Emerald.Application;
using Emerald.Battle;
using Godot;

public partial class BattleOverlay066
{
    private readonly Dictionary<(int Actor, int Rotation), Texture2D> _surfAttackTextures002 = [];

    private bool DrawSurfAttack002(BattleVisualEvent003 clip, int tick)
    {
        if (clip is not { Kind: BattleVisualKind003.Move, Move: MoveId.Surf }) return false;
        var frame = SourceSurfAttack002.Frame(clip.Actor, tick);
        if (!frame.Visible || frame.Eva == 0) return true;
        var key = (clip.Actor, frame.Rotation);
        if (!_surfAttackTextures002.TryGetValue(key, out var texture))
        {
            string side = clip.Actor == 0 ? "player" : "opponent";
            texture = GD.Load<Texture2D>($"res://SurfOriginal002/surf-{side}-{frame.Rotation}.png")
                ?? throw new InvalidDataException("Missing original Surf animation plane.");
            _surfAttackTextures002.Add(key, texture);
        }
        var modulation = new Color(1, 1, 1, frame.Eva / 16f);
        int sourceX = frame.X & 511;
        int first = Math.Min(240, 512 - sourceX);
        for (int y = frame.Top; y < frame.Bottom; y++)
        {
            int sourceY = (y + frame.Y) & 255;
            base.DrawTextureRectRegion(texture, new(0, y, first, 1), new(sourceX, sourceY, first, 1), modulation);
            if (first < 240)
                base.DrawTextureRectRegion(texture, new(first, y, 240 - first, 1), new(0, sourceY, 240 - first, 1), modulation);
        }
        return true;
    }
}
