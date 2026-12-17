using Emerald.Application;
using Godot;

public partial class CampaignServicesOverlay
{
#if DEBUG
    internal PokedexAreaGlowView? PokedexAreaRenderedFrame { get; private set; }
#endif
    private ImageTexture? _dexAreaGlowTexture;
    private byte[]? _dexAreaMapPixels, _dexAreaGlowPixels;
    private int _dexAreaGlowWidth;

    private void DrawPokedexAreaGlow(Dictionary<(int X, int Y), int> flags, PokedexAreaGlowView glow)
    {
        if (flags.Count == 0) return;
        if (_dexAreaMapPixels is null)
        {
            using var map = DexTexture("area-map-hoenn").GetImage();
            using var tiles = DexTexture("area-glow").GetImage();
            map.Convert(Image.Format.Rgba8);
            tiles.Convert(Image.Format.Rgba8);
            _dexAreaMapPixels = map.GetData();
            _dexAreaGlowPixels = tiles.GetData();
            _dexAreaGlowWidth = tiles.GetWidth();
        }
        int fade = PaletteCoefficient(false);
        byte[] output = new byte[240 * 160 * 4];
        foreach (var (point, mask) in flags)
        {
            int tile = LoadedDexAssets.GlowTiles[mask];
            for (int y = 0; y < 8; y++)
                for (int x = 0; x < 8; x++)
                {
                    int dx = point.X + x, dy = point.Y + y;
                    if (dx is < 0 or >= 240 || dy is < 0 or >= 160) continue;
                    int source = ((tile / 4 * 8 + y) * _dexAreaGlowWidth + tile % 4 * 8 + x) * 4;
                    if (_dexAreaGlowPixels![source + 3] == 0) continue;
                    int target = (dy * 240 + dx) * 4;
                    for (int c = 0; c < 3; c++)
                    {
                        int front = SourcePaletteFade.BlendChannel(_dexAreaGlowPixels[source + c], fade) >> 3;
                        int back = SourcePaletteFade.BlendChannel(_dexAreaMapPixels[target + c], fade) >> 3;
                        int rgb5 = Math.Min(31, (front * glow.GlowAlpha + back * glow.MapAlpha) >> 4);
                        output[target + c] = (byte)((rgb5 << 3) | (rgb5 >> 2));
                    }
                    output[target + 3] = 255;
                }
        }
        using var picture = Image.CreateFromData(240, 160, false, Image.Format.Rgba8, output);
        if (_dexAreaGlowTexture is null) _dexAreaGlowTexture = ImageTexture.CreateFromImage(picture);
        else _dexAreaGlowTexture.Update(picture);
        base.DrawTexture(_dexAreaGlowTexture, Vector2.Zero);
    }
}
