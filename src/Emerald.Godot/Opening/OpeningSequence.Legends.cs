using Godot;

public partial class OpeningSequence
{
    private Texture2D _cloudFringe = null!;
    private Texture2D _rideClouds = null!;
    private Texture2D _landSky = null!;
    private Texture2D _seaSky = null!;
    private Texture2D _stormSky = null!;
    private Texture2D _skyDragon = null!;
    private Texture2D _titleDragon = null!;
    private Texture2D _emeraldSky = null!;
    private Texture2D _emeraldWord = null!;

    private void PrepareDefinitiveArt()
    {
        _rideClouds = PrepareRideClouds();
        _landSky = Sky("400f34", "ff9545", "851e27", 101);
        _seaSky = Sky("45eced", "0b5394", "071338", 73);
        _stormSky = Sky("151132", "7577aa", "2e2648", 91);
        _emeraldSky = Sky("021435", "20cfa1", "053549", 107);
        _skyDragon = ExtractDragon("legend-rayquaza", new Color("adcef7"), false);
        _titleDragon = ExtractDragon("title-rayquaza", new Color("004a63"), true);
        _emeraldWord = ExtractEmerald();
        _cloudFringe = PrepareCloudFringe();
    }

    private static Texture2D Sky(string top, string middle, string bottom, int horizon)
    {
        // Bandas de color y trama alterna en la cuadrícula original. Solo se preparan al inicio.
        using var sky = Image.CreateEmpty(240, 160, false, Image.Format.Rgba8);
        var zenith = new Color(top);
        var glow = new Color(middle);
        var baseColor = new Color(bottom);
        for (int y = 0; y < 160; y++)
        {
            for (int parity = 0; parity < 2; parity++)
            {
                float fraction = y < horizon ? y / (float)horizon : (y - horizon) / (160f - horizon);
                float band = Mathf.Floor(fraction * 12 + parity * .48f) / 12;
                var ink = y < horizon ? zenith.Lerp(glow, band) : glow.Lerp(baseColor, band);
                for (int x = (y + parity) % 2; x < 240; x += 2)
                    sky.SetPixel(x, y, ink);
            }
        }
        return ImageTexture.CreateFromImage(sky);
    }

    private Texture2D ExtractDragon(string source, Color key, bool silhouette)
    {
        // Los dos fondos planos traen a Rayquaza pintado. Aislamos su índice de paleta
        // en memoria para poder poner nubes por delante y por detrás del dibujo original.
        using var atlas = Texture(source).GetImage();
        using var image = atlas.GetRegion(new(0, 0, 240, 160));
        var darkInk = new Color("03233a");
        for (int y = 0; y < 160; y++)
        {
            for (int x = 0; x < 240; x++)
            {
                Color pixel = image.GetPixel(x, y);
                if (silhouette)
                {
                    if (pixel != Colors.White)
                        image.SetPixel(x, y, pixel == key ? darkInk : Colors.Transparent);
                }
                else if (pixel == key)
                    image.SetPixel(x, y, Colors.Transparent);
            }
        }
        return ImageTexture.CreateFromImage(image);
    }

    private void DrawUndertow(int tick)
    {
        DrawTexture(_seaSky, Vector2.Zero, new Color(.6f, .78f, .9f));
        // El agua devuelve la misma figura que aparecerá al final. Las ondas rompen su reflejo.
        for (int y = 0; y < 160; y++)
        {
            int offset = Sin(4 * y + tick, 3) + Sin(12 * y - tick * 2, 2);
            DrawTextureRectRegion(_titleDragon, new(offset - 8, y, 240, 1), new(0, 159 - y, 240, 1),
                new Color(1, 1, 1, Progress(tick, 17, 104) * .82f));
        }
        Tile("title-clouds", tick / 4, -tick / 7, opacity: .23f);
        DrawRipples(tick, 80, 83);
        DrawRipples(tick - 65, 152, 71);
        DrawRipples(tick - 138, 120, 42);
        Fade(DeepWater, 1 - Progress(tick, 0, 30));
        Fade(new Color("220f24"), Progress(tick, 155, ConflictCue - ReflectionCue));
    }

    private void DrawLand(int tick)
    {
        DrawTexture(_landSky, Vector2.Zero);
        Tile("title-clouds", -tick / 3, tick / 8, opacity: .21f);
        int rise = Pan(tick, 0, 91, 68);
        int tremor = tick is >= 103 and < 122 ? Sin((tick - 103) * 22, 2) : 0;
        // Las tres poses están en regiones distintas del atlas. El ojo sirve de pivote.
        bool roar = tick is >= 103 and < 143;
        var region = roar ? new Rect2(288, 0, 180, 96) : new Rect2(32, 350, 180, 85);
        int eyeX = 185 - Pan(tick, 4, 117, 120);
        int eyeY = 142 - rise + tremor;
        DrawLegendPose("groudon", region, new(eyeX - 14, eyeY - (roar ? 15 : 22)),
            new Color("ffb647").Lerp(new Color("ff3722"), Progress(tick, 104, 160)));

        // La hierba de la ladera a contraluz oculta el pie del plano.
        DrawTextureRectRegion(Texture("forest-2"), new(0, 115 + tremor, 240, 64), new(0, 15, 240, 64),
            new Color("4d121b"));
        for (int i = 0; i < 19; i++)
        {
            int age = (tick + 57 * i + i * i) % 164;
            int x = (77 * i + age / 3 + Sin(age * 3, 4)) % 240;
            DrawRect(new(x, 160 - age, 1 + i % 2, 2), new Color("ffe28a"));
        }
        Fade(new Color("220f24"), 1 - Progress(tick, 0, 21));
        Fade(DeepWater, Progress(tick, SeaCue - 14, SeaCue));
    }

    private void DrawLegendPose(string name, Rect2 region, Vector2 position, Color markings)
    {
        var destination = new Rect2(position, region.Size);
        DrawTextureRectRegion(Texture("legend-" + name), destination, region);
        DrawTextureRectRegion(Texture("legend-" + name + "-outline-r14"), destination, region, markings);
    }

    private void DrawSea(int tick)
    {
        DrawTexture(_seaSky, Vector2.Zero);
        Tile("title-clouds", tick / 4, -tick / 3, opacity: .25f);
        int x = 230 - Pan(tick, -12, 99, 192);
        int y = 54 - Sin(tick * 2, 18);
        var wing = (tick / 14 % 4) switch
        {
            0 => new Rect2(110, 78, 128, 96),
            2 => new Rect2(366, 334, 128, 96),
            _ => new Rect2(110, 334, 128, 96)
        };
        DrawLegendPose("kyogre", wing, new(x, y), new Color("a2ffff"));
        DrawBubbles(tick);
        Fade(DeepWater, 1 - Progress(tick, 0, 16));
        Fade(DeepWater, Progress(tick, CollisionCue - SeaCue - 10, CollisionCue - SeaCue));
    }

    private void DrawBubbles(int tick)
    {
        for (int i = 0; i < 12; i++)
        {
            int age = (tick + i * 29) % 96;
            int x = 11 + i * 19 + Sin(age * 2, 6);
            Sprite("legend-bubbles", age / 8, 16, 16, x, 166 - age * 2);
        }
    }

    private void DrawCollision(int tick)
    {
        // Los dos ojos avanzan en direcciones opuestas. El corte sigue la ola entre ambos planos.
        DrawTexture(_landSky, Vector2.Zero);
        int charge = Pan(tick, -8, 118, 48);
        DrawLegendPose("groudon", new(32, 350, 180, 85), new(74 - charge, 13), new Color("ffae49"));
        for (int x = 0; x < 240; x++)
        {
            int waterline = 100 - x / 6 + Sin(x + tick * 2, 4);
            var strip = new Rect2(x, waterline, 1, 160 - waterline);
            DrawTextureRectRegion(_seaSky, strip, strip);
            DrawRect(new(x, waterline, 1, 2), new Color("96f6ff"));
        }
        // Reflejo horizontal para que Kyogre mire hacia tierra.
        DrawSetTransform(new(240, 0), 0, new(-1, 1));
        DrawLegendPose("kyogre", new(110, 334, 128, 96), new(62 - charge, 71), new Color("80e7ff"));
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
        Fade(DeepWater, 1 - Progress(tick, 0, 10));
        Fade(new Color("282042"), Progress(tick, 119, StormCue - CollisionCue));
    }

    private void DrawStorm(int tick)
    {
        DrawTexture(_stormSky, Vector2.Zero);
        if (tick is >= 73 and < 85)
        {
            // Un relámpago detrás de las nubes, sin invertir la paleta de toda la pantalla.
            int frame = (tick - 73) / 3 % 2;
            for (int part = 0; part < 3; part++)
                Sprite("legend-lightning", frame * 3 + part, 32, 32, 120, 49 + part * 32);
        }
        int drift = 78 - Pan(tick, 5, SkyCue - StormCue, 95);
        DrawCloudBanks(drift, 0);
        Tile("title-clouds", tick, tick / 3, opacity: .23f);
        Fade(new Color("282042"), 1 - Progress(tick, 0, 18));
    }

    private void DrawCloudBanks(int drift, int lift)
    {
        // Cada orilla de este atlas ocupa 96 filas. Solapamos cuatro para
        // ocultar el empalme y extender las nubes hasta el borde de la pantalla.
        var shade = new Color(.55f, .58f, .89f);
        var light = new Color(.74f, .8f, 1);
        for (int y = -156; y < 160; y += 92)
        {
            int top = y + lift;
            DrawTextureRectRegion(Texture("legend-clouds_left"), new(drift, top, 94, 96), new(0, 32, 94, 96), light);
            DrawTextureRectRegion(Texture("legend-clouds_right"), new(125 - drift, top, 115, 96), new(125, 32, 115, 96), light);
            if (drift > 0)
            {
                DrawTextureRectRegion(Texture("legend-clouds_left"), new(drift - 83, top, 94, 96), new(0, 32, 94, 96), shade);
                DrawTextureRectRegion(Texture("legend-clouds_right"), new(211 - drift, top, 115, 96), new(125, 32, 115, 96), shade);
            }
        }
    }

    private void DrawAscent(int tick)
    {
        DrawTexture(_stormSky, Vector2.Zero);
        var reveal = Progress(tick, 25, 197);
        DrawTexture(_emeraldSky, Vector2.Zero, new Color(1, 1, 1, reveal));
        Tile("title-clouds", -tick / 3, -tick / 2, opacity: .34f);
        int y = 107 - Pan(tick, -27, 94, 107) + Sin(tick, 3);
        DrawTexture(_skyDragon, new(0, y));
        if (tick < 80)
        {
            Color light = new Color("193342").Lerp(new Color("fff77b"), Progress(tick, 4, 73));
            DrawTexture(Texture("legend-ray-mask-right-r14"), new(0, y), light);
            DrawTexture(Texture("legend-ray-mask-left-r14"), new(0, y), light);
        }
        DrawCloudBanks(-17 - Pan(tick, 0, 144, 53), tick % 92);
        int blast = tick - (BlastCue - SkyCue);
        if (blast >= 0)
        {
            int size = 6 + Pan(blast, 0, 114, 41) + Pan(blast, 114, 154, 80);
            DrawTextureRectRegion(Texture("legend-orb"), new(120 - size / 2, 88 + y - size / 2, size, size),
                new(0, 16, 64, 64), new Color(1, 1, 1, .9f));
        }
        Fade(Mist, Progress(tick, LastChord - SkyCue - 22, LastChord - SkyCue + 16));
    }
}
