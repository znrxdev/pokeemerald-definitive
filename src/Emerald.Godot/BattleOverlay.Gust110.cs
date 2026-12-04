using Emerald.Application;
using Godot;

public partial class BattleOverlay066
{
    // Nonzero 4bpp palette slots in the imported source tornado texture.
    private static readonly byte[] GustGray110 = [123, 139, 156, 172, 197, 213, 230, 255];
    private readonly Dictionary<int, ImageTexture> _gustPalette110 = [];

    private void DrawGust110(BattleVisualEvent003 clip, int tick)
    {
        var frame = SourceGustPresentation110.At(tick);
        bool player = clip.Actor == 1;
        var species = (player ? clip.Before.Player : clip.Before.Opponent)
            ?? throw new InvalidDataException("Gust target is absent.");
        if (SpriteFor(species, player) is not { } source) return;
        var placed = BattleLayout001.Place(source.Ink, player);
        var center = new Vector2I(placed.DrawX + source.Texture.GetWidth() / 2,
            placed.DrawY + source.Texture.GetHeight() / 2);
        if (frame.TornadoVisible)
        {
            var logical = center + new Vector2I(0, 4 - (SourceFaintPresentation002.FindPictureYOffset(species, player) ?? 0));
            var point = logical + new Vector2I(frame.TornadoX, frame.TornadoY);
            base.DrawTexture(GustTexture110(frame.PaletteRotation % 8), point - new Vector2I(16, 32));
        }
        if (frame.ImpactVisible)
            DrawNativeImpact104(source.Texture, placed, center, player, frame.TargetX,
                !(player ? clip.Before.PlayerAirborne002 : clip.Before.OpponentAirborne002));
        _geometry.Add(new { kind = "gust110", tick, clip.Actor, target = clip.Actor ^ 1, frame, center });
    }

    private Texture2D GustTexture110(int rotation)
    {
        if (_gustPalette110.TryGetValue(rotation, out var cached)) return cached;
        using var source = Effect003("gust").GetImage();
        if (source.GetWidth() != 32 || source.GetHeight() != 64)
            throw new InvalidDataException("The Gust texture must use its native canvas.");
        source.Convert(Image.Format.Rgba8);
        for (int y = 0; y < source.GetHeight(); y++)
        for (int x = 0; x < source.GetWidth(); x++)
        {
            Color pixel = source.GetPixel(x, y);
            if (pixel.A8 == 0 || pixel.R8 == 164 && pixel.G8 == 148 && pixel.B8 == 139)
            {
                source.SetPixel(x, y, Colors.Transparent);
                continue;
            }
            int slot = pixel.R8 == pixel.G8 && pixel.G8 == pixel.B8 ? Array.IndexOf(GustGray110, (byte)pixel.R8) : -1;
            if (slot < 0) throw new InvalidDataException("An unreviewed color appeared in the Gust texture.");
            float gray = GustGray110[(slot + 8 - rotation) % 8] / 255f;
            source.SetPixel(x, y, new Color(gray, gray, gray, 1));
        }
        _gustPalette110.Add(rotation, cached = ImageTexture.CreateFromImage(source));
        return cached;
    }

    private void ClearGust110()
    {
        foreach (var texture in _gustPalette110.Values) texture.Dispose();
        _gustPalette110.Clear();
    }
}
