using Emerald.Application;
using Godot;

public partial class BattleOverlay
{
    private Texture2D[]? _ripplePlanes;

    internal void SetRipplePlanes(IReadOnlyList<Image> images)
    {
        const int width = SourceWaterWave.Width;
        const int height = SourceWaterWave.Height;
        if (images.Count != 7 || images.Where((image, i) => image.GetSize() != new Vector2I(width,
                height + (i % 2 == 0 ? 0 : 2 * SourceWaterRipple.VerticalMargin))).Any())
            throw new InvalidDataException("Ripple requires four OBJ planes and three overscanned BG planes.");

        var textures = new Texture2D[images.Count];
        try
        {
            for (int i = 0; i < images.Count; i++) textures[i] = ImageTexture.CreateFromImage(images[i]);
        }
        catch
        {
            foreach (var texture in textures) texture?.Dispose();
            throw;
        }
        ClearRipplePlanes();
        _ripplePlanes = textures;
    }

    internal void ClearRipplePlanes()
    {
        _waterWavePalette.Clear();
        if (_ripplePlanes is null) return;
        foreach (var texture in _ripplePlanes) texture.Dispose();
        _ripplePlanes = null;
    }

    private void DrawWaterRipple(int tick)
    {
        const int width = SourceWaterWave.Width;
        const int height = SourceWaterWave.Height;
        const int margin = SourceWaterRipple.VerticalMargin;
        var bounds = new Rect2(0, 0, width, height);
        int scanlineTick = tick - SourceWaterWave.IntroTicks;
        if (_ripplePlanes is null)
        {
            // The host holds the gray intro until its World2D render has completed.
            DrawWaterWave(tick);
            return;
        }

        bool intro = scanlineTick < 0;
        int gray = intro ? SourceWaterWave.GrayBlend(tick) : 0;
        var (backgroundBlend, spriteBlend) = intro ? (gray, gray) : SourceWaterRipple.Palette(scanlineTick);
        byte target = intro ? SourceWaterWave.IntroGray5 : (byte)0;
        byte backdrop = SourcePaletteFade.BlendChannel(0, backgroundBlend, target);
        base.DrawRect(bounds, Color.Color8(backdrop, backdrop, backdrop));
        if (!intro && backgroundBlend == 16 && spriteBlend == 16) return;

        for (int i = 0; i < _ripplePlanes.Length; i++)
        {
            bool background = i % 2 != 0;
            int blend = background ? backgroundBlend : spriteBlend;
            var texture = _waterWavePalette.Texture(_ripplePlanes[i], blend, target);
            if (!background)
                base.DrawTexture(texture, Vector2.Zero);
            else if (intro)
                base.DrawTextureRectRegion(texture, bounds, new Rect2(0, margin, width, height));
            else
                for (int y = 0; y < height; y++)
                {
                    int sourceY = margin + y + SourceWaterRipple.VerticalOffset(scanlineTick, y);
                    base.DrawTextureRectRegion(texture, new Rect2(0, y, width, 1), new Rect2(0, sourceY, width, 1));
                }
        }
    }
}
