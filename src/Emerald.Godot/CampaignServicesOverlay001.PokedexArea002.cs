using Emerald.Application;
using Godot;

public partial class CampaignServicesOverlay001
{
#if DEBUG
    internal PokedexAreaGlowView002? PokedexAreaRenderedFrame002 { get; private set; }
#endif
    private ImageTexture? _dexAreaGlowTexture002;
    private byte[]? _dexAreaMapPixels002, _dexAreaGlowPixels002;
    private int _dexAreaGlowWidth002;

    private void DrawPokedexAreaGlow002(Dictionary<(int X, int Y), int> flags, PokedexAreaGlowView002 glow)
    {
        if (flags.Count == 0) return;
        if (_dexAreaMapPixels002 is null)
        {
            using var map = DexTexture("area-map-hoenn").GetImage();
            using var tiles = DexTexture("area-glow").GetImage();
            map.Convert(Image.Format.Rgba8);
            tiles.Convert(Image.Format.Rgba8);
            _dexAreaMapPixels002 = map.GetData();
            _dexAreaGlowPixels002 = tiles.GetData();
            _dexAreaGlowWidth002 = tiles.GetWidth();
        }
        int fade = PaletteCoefficient002(false);
        byte[] output = new byte[240 * 160 * 4];
        foreach (var (point, mask) in flags)
        {
            int tile = DexAssets.GlowTiles[mask];
            for (int y = 0; y < 8; y++)
                for (int x = 0; x < 8; x++)
                {
                    int dx = point.X + x, dy = point.Y + y;
                    if (dx is < 0 or >= 240 || dy is < 0 or >= 160) continue;
                    int source = ((tile / 4 * 8 + y) * _dexAreaGlowWidth002 + tile % 4 * 8 + x) * 4;
                    if (_dexAreaGlowPixels002![source + 3] == 0) continue;
                    int target = (dy * 240 + dx) * 4;
                    for (int c = 0; c < 3; c++)
                    {
                        int front = SourcePaletteFade005.BlendChannel(_dexAreaGlowPixels002[source + c], fade) >> 3;
                        int back = SourcePaletteFade005.BlendChannel(_dexAreaMapPixels002[target + c], fade) >> 3;
                        int rgb5 = Math.Min(31, (front * glow.GlowAlpha + back * glow.MapAlpha) >> 4);
                        output[target + c] = (byte)((rgb5 << 3) | (rgb5 >> 2));
                    }
                    output[target + 3] = 255;
                }
        }
        using var picture = Image.CreateFromData(240, 160, false, Image.Format.Rgba8, output);
        if (_dexAreaGlowTexture002 is null) _dexAreaGlowTexture002 = ImageTexture.CreateFromImage(picture);
        else _dexAreaGlowTexture002.Update(picture);
        base.DrawTexture(_dexAreaGlowTexture002, Vector2.Zero);
    }
}
