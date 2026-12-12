using Godot;

public partial class OpeningSequence
{
    // Unidades de la secuencia de referencia. El viaje en bicicleta usa el reloj acumulado del bosque.
    private const int ForestDuration = 1028;
    private const int RideDuration = 1042;
    private const int BallEnd = 45, GroudonEnd = BallEnd + 154, KyogreEnd = GroudonEnd + 262;
    private const int CloudsEnd = KyogreEnd + 181, LightningEnd = CloudsEnd + 121, RayquazaEnd = LightningEnd + 214;

    private bool StepClassic(int tick)
    {
        if (tick < ForestDuration)
        {
            PlayMusic("mus_intro");
            Publish(OpeningScene.Forest, tick);
        }
        else if (tick < ForestDuration + RideDuration)
            Publish(OpeningScene.Ride, tick - ForestDuration);
        else
        {
            PlayMusic("mus_intro_battle");
            int cut = tick - ForestDuration - RideDuration;
            if (cut < BallEnd)
                Publish(OpeningScene.Ball, cut);
            else if (cut < GroudonEnd)
            {
                if (cut == BallEnd + 63)
                    PlayEffect("cry_groudon");
                Publish(OpeningScene.Groudon, cut - BallEnd);
            }
            else if (cut < KyogreEnd)
            {
                if (cut == GroudonEnd + 116)
                    PlayEffect("cry_kyogre");
                Publish(OpeningScene.Kyogre, cut - GroudonEnd);
            }
            else if (cut < CloudsEnd)
                Publish(OpeningScene.Clouds, cut - KyogreEnd);
            else if (cut < LightningEnd)
                Publish(OpeningScene.Lightning, cut - CloudsEnd);
            else if (cut < RayquazaEnd)
            {
                if (cut == LightningEnd + 53)
                    PlayEffect("se_intro_blast");
                Publish(OpeningScene.Rayquaza, cut - LightningEnd);
            }
            else
                return true;
        }

        return false;
    }

    private void DrawClassic(int tick)
    {
        switch (Scene)
        {
            case OpeningScene.Forest:
                Forest(tick);
                break;
            case OpeningScene.Ride:
                Ride(tick + ForestDuration);
                break;
            case OpeningScene.Ball:
                SpinningBall(tick);
                break;
            case OpeningScene.Groudon:
                Legend(true, tick);
                break;
            case OpeningScene.Kyogre:
                Legend(false, tick);
                break;
            case OpeningScene.Clouds:
                Tile("legend-clouds_sun", 0, 0);
                int offset = Math.Clamp(80 - (tick - 16) / 2, 0, 80);
                Tile("legend-clouds_left", offset, 0, 512);
                Tile("legend-clouds_right", -offset, 0, 512);
                Fade(Colors.White, 1 - (tick - 16) / 16f);
                Fade(new Color("4a5252"), (tick - 96) / 64f);
                break;
            case OpeningScene.Lightning:
                Lightning(tick);
                break;
            case OpeningScene.Rayquaza:
                Rayquaza(tick);
                break;
            default:
                Title(tick);
                break;
        }
        if (Scene is OpeningScene.Groudon or OpeningScene.Kyogre or OpeningScene.Clouds or OpeningScene.Lightning or OpeningScene.Rayquaza)
        {
            int height = Scene == OpeningScene.Groudon ? Math.Min(32, tick * 4) : 32;
            DrawRect(new(0, 0, 240, height), Colors.Black);
            DrawRect(new(0, 160 - height, 240, height), Colors.Black);
        }
    }

    private void Forest(int tick)
    {
        int pan = Math.Clamp(tick - 561, 0, 342);
        Tile("forest-3", 0, 0);
        if (tick >= 852)
        {
            int distant = tick - 852;
            int orbit = 16 + (distant + 4) / 5;
            DrawForestFlygon(20 + Sin(orbit, 34), 40 - Sin(orbit + 64, 60), 512 + distant * 2);
        }
        Tile("forest-2", 0, 80 - (pan * 3 + 7) / 8, periodY: 512, activeHeight: 256);
        Tile("forest-1", 0, 24 - (pan + 1) / 2, periodY: 512, activeHeight: 256);
        if (tick >= 560)
            for (int i = 0; i < 8; i++)
                if ((tick + i * 13) % 80 < 32)
                    Sprite("forest-sparkle", ((tick + i * 13) % 80) / 2 % 5, 16, 16, 16 + i * 29, 48 + ((i * 37) % 89));
        Tile("forest-0", 0, 40 - (pan * 3 + 3) / 4, periodY: 512, activeHeight: 256);
        DrawForestDrops(tick);
        if (tick < 320)
            DrawGameFreak(tick);
        if (tick is >= 833 and < 852)
        {
            int age = tick - 833;
            int angle = age * 3;
            DrawForestFlygon(120 - Sin(angle, 140), 160 - Sin(angle, 120), 128 + age * 7);
        }
        Fade(Colors.Black, 1 - tick / 16f);
        Fade(Colors.White, (tick - 1008) / 16f);
    }

    private static readonly int[] GameFreakTiles = [80, 84, 88, 92, 96, 100, 92, 84, 104];
    private static readonly int[] GameFreakX = [-72, -56, -40, -24, 8, 24, 40, 56, 72];
    private static readonly int[] GameFreakDelay = [0, 23, 23, 49, 62, 36, 36, 10, 10];
    private static readonly int[] GameFreakSpeed = [256, 192, 128, 64, 0, 64, 128, 192, 256];

    private void DrawGameFreak(int tick)
    {
        int exit = Math.Clamp(tick - 272, 0, 48);
        float opacity = 1 - Math.Clamp((tick - 256) / 16f, 0, 1);
        if (tick >= 128 && opacity > 0)
            DrawOpeningTiles("forest-logo", 128, 32, 64, 120, 74, Vector2.One,
                opacity: Math.Min(opacity, (tick - 128) / 16f));
        for (int i = 0; i < GameFreakTiles.Length; i++)
        {
            int age = tick - GameFreakDelay[i];
            if (age < 0)
                continue;
            int size = age < 16 ? 128 + age * 16 : age < 24 ? 384 - (age - 16) * 16 : 256 + exit * 8;
            int x = 120 + GameFreakX[i] + Math.Sign(GameFreakX[i]) * GameFreakSpeed[i] * exit / 256;
            DrawOpeningTiles("forest-logo", GameFreakTiles[i], 16, 16, x, 76, Vector2.One * (size / 256f),
                opacity: 1 - exit / 48f);
        }
    }

    private void SpinningBall(int tick)
    {
        Fade(Colors.White, 1); // Affine BG transparent index and out-of-bounds reveal palette entry zero.
        int age = Math.Min(tick, 43);
        int divisor = age * (age - 1);
        if (divisor > 0)
        {
            float zoom = 256f / (0x10000 / divisor);
            DrawSetTransform(new Vector2(120, 80), -age * Mathf.Tau / 64, Vector2.One * zoom);
            DrawTexture(Texture("legend-ball"), new(-128, -128));
            DrawSetTransform(Vector2.Zero, 0, Vector2.One);
        }
        Fade(Colors.White, Math.Max(1 - tick / 16f, (tick - 28) / 16f));
    }

    private void Legend(bool groudon, int tick)
    {
        string name = groudon ? "groudon" : "kyogre";
        DrawLegendWave(name, tick, groudon);
        var (x, y) = groudon ? GroudonAnchor(tick) : KyogreAnchor(tick);
        int zoomAge = Math.Max(0, tick - (groudon ? 89 : 181));
        int reciprocal = Math.Max(0, 256 - zoomAge * 8);
        if (groudon && tick is >= 79 and < 89)
            reciprocal = 256 + Sin((tick - 79) * 6, 64);
        if (!groudon && tick is >= 181 and < 213)
        {
            int angle = (tick - 181) * 4;
            x = angle < 64 ? 88 + Sin(angle, 60) : 128 + Sin(angle, 20);
        }
        // El ancla histórica está en (128, 128) dentro de cada cuadrante del atlas.
        var texture = Texture("legend-" + name);
        if (reciprocal != 0)
        {
            float scale = 256f / reciprocal;
            int outline = groudon ? GroudonOutline(tick) : KyogreOutline(tick);
            var mask = outline == 0 ? null : Texture("legend-" + name + "-outline-r14");
            var origin = new Vector2(x, y) - new Vector2(128, 128) * scale;
            origin = new(Mathf.PosMod(origin.X, 512 * scale), Mathf.PosMod(origin.Y, 512 * scale));
            for (int sx = -1; sx <= 1; sx++)
                for (int sy = -1; sy <= 1; sy++)
                {
                    var destination = new Rect2(origin + new Vector2(sx * 512, sy * 512) * scale, new Vector2(512, 512) * scale);
                    DrawTextureRectRegion(texture, destination, new(0, 0, 512, 512));
                    if (mask is not null)
                        DrawTextureRect(mask, destination, false, LegendColor(outline));
                }
        }
        if (!groudon && tick >= 32)
            for (int i = 0; i < KyogreBubbleOrigins.Length; i++)
            {
                var point = KyogreBubbleOrigins[i];
                int age = (tick - 32 + i * 7) % 48;
                Sprite("legend-bubbles", age / 4, 16, 16, (int)point.X, (int)point.Y - age / 2);
            }
        int fadeStart = groudon ? 89 : 197;
        Fade(Colors.White, Math.Max(1 - tick / 16f, Math.Max(0, (tick - fadeStart + 3) / 4) / 16f));
    }

    private Color LegendColor(int index) => new(_legendPalette[index]);

    private static int GroudonOutline(int tick) => tick switch
    {
        >= 29 and < 41 => 241 + Math.Min((tick - 29) / 2, 4),
        >= 41 and < 53 => 246 - (tick - 41) / 2,
        _ => 0
    };

    private static int KyogreOutline(int tick) => tick switch
    {
        >= 121 and < 145 => 245 - Math.Min((tick - 121) / 4, 4),
        >= 145 and < 165 => 241 + (tick - 145) / 4,
        _ => 0
    };

    private void DrawLegendWave(string name, int tick, bool horizontal)
    {
        var texture = Texture("legend-" + name + "-bg");
        int phase = (Math.Max(0, tick - (horizontal ? 12 : 0)) / 2) & 63;
        for (int y = 0; y < 160; y++)
        {
            int wave = IntroSine[(y + phase) * 4 & 255] * 4 / 256;
            if (horizontal)
            {
                DrawTextureRectRegion(texture, new(-wave, y, 256, 1), new(0, y, 256, 1));
                if (wave < 0)
                    DrawTextureRectRegion(texture, new(-wave - 256, y, 256, 1), new(0, y, 256, 1));
            }
            else
                DrawTextureRectRegion(texture, new(0, y, 256, 1), new(0, (y + wave) & 255, 256, 1));
        }
    }

    private static readonly Vector2I[] KyogreBubbleOrigins = [new(66, 64), new(96, 96), new(128, 64), new(144, 48), new(160, 72), new(176, 96)];

    private static (int X, int Y) GroudonAnchor(int tick)
    {
        int shake = tick % 4 < 2 ? 0 : 3;
        return tick switch
        {
            < 12 => (-96, -175),
            < 28 => (-96 + (tick - 12) * 16, -175),
            < 60 => (160, -175 + shake),
            < 63 => (-96, 169 + shake),
            < 79 => (80, 41 + shake),
            < 89 => (80 + (tick - 79) * 4, 40 + (tick - 79) * 4 + shake),
            _ => (120, 80)
        };
    }

    private static (int X, int Y) KyogreAnchor(int tick)
    {
        if (tick < 16)
            return (336, 80);
        if (tick < 32)
        {
            float angle = (tick - 16) * Mathf.Pi / 32;
            return (344 - (int)(256 * Mathf.Sin(angle)), 84 - (int)(64 * Mathf.Cos(angle)));
        }
        return tick switch
        {
            >= 57 and < 65 or >= 93 and < 101 => (344, -174),
            >= 73 and < 81 or >= 109 and < 117 => (88, -168),
            _ => (88, 84)
        };
    }

    private void Lightning(int tick)
    {
        int local = tick < 72 ? tick : tick - 72;
        int x = tick < 72 ? 200 : 40;
        DrawRayquazaSky(local < 26
            ? LegendColor(local < 6 ? 225 + local : 230 - Math.Min((local - 6) / 4, 5)) : LegendColor(225));
        if (local < 4)
        {
            for (int i = 0; i < 3; i++)
                Sprite("legend-lightning", i + 3 * (local / 2), 32, 32, x, 48 + i * 32);
        }
    }

    private void Rayquaza(int tick)
    {
        DrawRayquazaSky(LegendColor(225).Lerp(new Color("adcef7"), Math.Clamp(tick / 16f, 0, 1)));
        DrawRayquazaMask("right", LegendColor(209 + Math.Min(tick / 2, 5)));
        if (tick >= 21)
            DrawRayquazaMask("left", LegendColor(209 + Math.Min((tick - 21) / 2, 5)));
        if (tick >= 43)
            DrawRayquazaMask("mouth", LegendColor(193 + Math.Min((tick - 43) / 2, 5)));
        if (tick is >= 56 and < 155 && (tick & 1) != 0)
        {
            int scale = 256 - IntroSine[Math.Min((tick - 56) / 2, 64)] / 2;
            DrawOpeningTiles("legend-orb", 16, 64, 64, 120, 88, Vector2.One * (256f / scale));
        }
        Fade(Colors.White, (tick - 141) / 16f);
    }

    private void DrawRayquazaSky(Color sky)
    {
        Tile("legend-rayquaza", 0, 0);
        DrawRayquazaMask("sky", sky);
        Tile("legend-ray-clouds", 0, 0, 512);
    }

    private void DrawRayquazaMask(string part, Color color) =>
        DrawTexture(Texture("legend-ray-mask-" + part + "-r14"), Vector2.Zero, color);

    private void Title(int tick)
    {
        bool ready = Scene is OpeningScene.TitleReady or OpeningScene.TitleExit;
        if (ready)
        {
            Layer("title-rayquaza");
            Tile("title-clouds", 0, Math.Max(0, _clock - TitleLogoDuration - TitleBannerDuration) / 4, opacity: .55f);
        }
        else
            DrawRect(new(Vector2.Zero, Screen), Colors.White);
        Layer("title-logo", 29, Scene == OpeningScene.TitleLogo ? 32 : ready ? 0 : Math.Max(0, 32 - tick / 2));
        if (Scene != OpeningScene.TitleLogo)
            Layer("title-emerald-version", 66, ready ? 50 : Math.Min(50, tick - 14), ready ? 1 : Math.Min(1, tick / 32f));
        if (ready)
        {
            var banner = Texture("title-press-start");
            if (((tick + 1) & 16) != 0 || Scene == OpeningScene.TitleExit)
                DrawTextureRectRegion(banner, new(48, 104, 160, 8), new(0, 0, 160, 8));
            DrawTextureRectRegion(banner, new(48, 144, 160, 16), new(0, 8, 160, 16));
        }
        else if (Scene == OpeningScene.TitleLogo && tick is >= 34)
        {
            int sweep = tick - 34;
            int shine = sweep < 22 ? sweep : sweep is >= 80 and < 104 ? sweep - 80 : sweep is >= 192 and < 214 ? sweep - 192 : -1;
            if (shine >= 0)
                Layer("title-logo-shine", 21 + shine * 7, 29, .75f);
        }
        if (Scene == OpeningScene.TitleLogo)
            Fade(Colors.White, 1 - tick / 34f);
        if (Scene == OpeningScene.TitleExit)
            Fade(Colors.White, tick / 16f);
    }
}
