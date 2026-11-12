using Emerald.Application;
using Godot;
using System.Security.Cryptography;
using System.Text.Json;

public partial class CampaignServicesOverlay001
{
    private sealed record CryGraphics002(int Schema, int[] BackgroundTile, int[][] Palette, int[] AffineSineQ14);
    private CryGraphics002? _cryGraphics002;
    private CryGraphics002 CryGraphics => _cryGraphics002 ??= JsonSerializer.Deserialize<CryGraphics002>(
        Godot.FileAccess.GetFileAsString(DexRoot002 + "cry-visual-source.json")) is
        { Schema: 1, BackgroundTile.Length: 64, Palette.Length: 16, AffineSineQ14.Length: 256 } asset
            ? asset : throw new InvalidDataException("Original cry visualization graphics are invalid.");
    private ImageTexture? _cryWaveTexture002;
    private readonly Dictionary<int, Texture2D> _cryNeedleTextures002 = [];
    internal SourcePokedexCryVisual002? PokedexCryVisual002 { get; private set; }
#if DEBUG
    internal object? PokedexCryRenderedFrame002 { get; private set; }
#endif

    internal void BeginPokedexCryVisual002() =>
        PokedexCryVisual002 = new(Array.ConvertAll(CryGraphics.BackgroundTile, value => checked((byte)value)));

    internal void EndPokedexCryVisual002()
    {
        PokedexCryVisual002 = null;
        _cryWaveTexture002?.Dispose();
        _cryWaveTexture002 = null;
    }

    private void DrawPokedexCryVisual002()
    {
        if (PokedexCryVisual002 is not { } visual) return;
        byte[] indices = visual.Pixels.ToArray();
        byte[] pixels = new byte[indices.Length * 4];
        for (int i = 0; i < indices.Length; i++)
        {
            var rgb = CryGraphics.Palette[indices[i]];
            Color color = PaletteColor005(Color.Color8((byte)rgb[0], (byte)rgb[1], (byte)rgb[2]));
            pixels[4 * i] = (byte)Mathf.RoundToInt(color.R * 255);
            pixels[4 * i + 1] = (byte)Mathf.RoundToInt(color.G * 255);
            pixels[4 * i + 2] = (byte)Mathf.RoundToInt(color.B * 255);
            pixels[4 * i + 3] = 255;
        }
        using var wave = Image.CreateFromData(240, 56, false, Image.Format.Rgba8, pixels);
        if (_cryWaveTexture002 is null) _cryWaveTexture002 = ImageTexture.CreateFromImage(wave);
        else _cryWaveTexture002.Update(wave);
        base.DrawTexture(_cryWaveTexture002, new(0, 96));
        DexArt("cry-meter", 144, 24);
        DrawObjTexture005(CryNeedleTexture002(visual.Rotation), new(visual.NeedleX - 32, visual.NeedleY - 32));
#if DEBUG
        PokedexCryRenderedFrame002 = new
        {
            visual.Ticks, visual.Head, visual.CryState, visual.Rotation, visual.NeedleX, visual.NeedleY,
            IndexSHA256 = Convert.ToHexString(SHA256.HashData(indices)),
            BackgroundFade = View?.Pokedex?.InfoTransition002?.BackgroundFade ?? 0,
            SpriteFade = View?.Pokedex?.InfoTransition002?.OtherSpriteFade ?? 0
        };
#endif
    }

    private Texture2D CryNeedleTexture002(int rotation)
    {
        if (_cryNeedleTextures002.TryGetValue(rotation, out var cached)) return cached;
        using var source = DexTexture("cry-meter-needle").GetImage();
        using var target = Image.CreateEmpty(64, 64, false, Image.Format.Rgba8);
        target.Fill(Colors.Transparent);
        int sin = CryGraphics.AffineSineQ14[rotation & 255] >> 6;
        int cos = CryGraphics.AffineSineQ14[(rotation + 64) & 255] >> 6;
        for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                int sx = ((cos * (x - 32) - sin * (y - 32)) >> 8) + 32;
                int sy = ((sin * (x - 32) + cos * (y - 32)) >> 8) + 32;
                if (sx is >= 0 and < 64 && sy is >= 0 and < 64) target.SetPixel(x, y, source.GetPixel(sx, sy));
            }
        return _cryNeedleTextures002[rotation] = ImageTexture.CreateFromImage(target);
    }
}
