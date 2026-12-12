using Godot;

public partial class OpeningSequence
{
    private const string Subtitle = "DEFINITIVE EDITION";
    private const string FanCredit = "AN UNOFFICIAL FAN PROJECT";
    private readonly SourceMenuArt001 _lettering = new();

    private Texture2D ExtractEmerald()
    {
        // En el rótulo fuente EMERALD y VERSION comparten un mismo arco.
        // Conservamos el contorno superior y retiramos solo la segunda línea.
        using var sheet = Texture("title-emerald-version").GetImage();
        using var word = sheet.GetRegion(new(0, 0, 110, 25));
        for (int x = 0; x < word.GetWidth(); x++)
        {
            int edge = 19 + (x - 54) * (x - 54) / 438;
            for (int y = edge; y < word.GetHeight(); y++)
                word.SetPixel(x, y, Colors.Transparent);
        }
        return ImageTexture.CreateFromImage(word);
    }

    private void DrawFanCredit(int top)
    {
        int left = (240 - _lettering.Measure(FanCredit, "small_narrow")) / 2;
        _lettering.Text(this, FanCredit, left, top, "small_narrow", new Color("acf8dd"), new Color("072638"));
    }

    private void DrawTitle(int tick)
    {
        DrawTexture(_emeraldSky, Vector2.Zero);
        Tile("title-clouds", tick / 9, -tick / 7, opacity: .24f);
        // La primera nota responde al resplandor del orbe. Los ojos se quedan
        // centrados, entre el subtítulo y el botón, mientras respira el cielo.
        int y = 69 + Sin(tick / 2, 2) - Pan(tick, 0, 213, 91);
        DrawTexture(_titleDragon, new(-8, y));
        if (tick >= 381 && (tick - 381) % 403 < 20)
        {
            int sparkle = (tick - 381) % 403 / 4;
            Sprite("forest-sparkle", sparkle, 16, 16, 110, y + 128);
        }
        // El atlas termina en una línea recta. El banco bajo de bruma recoge
        // la cola y deja una zona de lectura tranquila al pie de la pantalla.
        for (int row = 0; row < 12; row++)
        {
            var edge = new Rect2(0, 123 + row * 3, 240, 3);
            DrawTextureRectRegion(_emeraldSky, edge, edge, new Color(1, 1, 1, Math.Min(1, row / 4f)));
        }
        DrawSkyEdge(tick);
        Fade(Mist, 1 - Progress(tick, 0, 58));

        int logoY = 58 - Pan(tick, 25, TitleLogoDuration, 57);
        float logoLight = Progress(tick, 30, 94);
        Layer("title-logo", 34, logoY, logoLight);
        if (tick >= TitleLogoDuration)
        {
            int emeraldY = 56 - Pan(tick, TitleLogoDuration, 182, 13);
            DrawTexture(_emeraldWord, new(65, emeraldY), new Color(1, 1, 1, Progress(tick, TitleLogoDuration, 166)));
        }
        if (tick >= 231)
            DrawEdition(tick);
        if (tick is >= 330 and < 381)
            DrawLogoGlint(tick - 330);

        if (tick >= ReadyTick)
        {
            float opacity = .83f + .17f * Mathf.Cos((tick - ReadyTick) * Mathf.Tau / 96);
            DrawTextureRectRegion(Texture("title-press-start"), new(40, 130, 160, 8), new(0, 0, 160, 8),
                new Color(1, 1, 1, opacity));
            DrawFanCredit(143);
        }
        if (TitleLeaving)
            Fade(Colors.Black, SceneTick / 16f);
    }

    private void DrawLogoGlint(int tick)
    {
        // Solo la tinta del logotipo recibe el destello, nunca el cielo transparente.
        int x = tick * 4 - 16;
        var emblem = Texture("title-logo");
        for (int row = 0; row < 58; row++)
        {
            int start = Math.Clamp(x - row / 3, 0, 169);
            int width = Math.Min(8, 169 - start);
            if (width > 0)
                DrawTextureRectRegion(emblem, new(34 + start, row + 1, width, 1), new(start, row, width, 1),
                    new Color(2.4f, 2.4f, 2.4f));
        }
    }

    private void DrawEdition(int tick)
    {
        int width = _lettering.Measure(Subtitle, "small") + Subtitle.Length - 1;
        int x = (240 - width) / 2;
        int half = Pan(tick, 231, 278, width / 2 + 8);
        if (half == 0)
            return;
        var clip = new Rect2(120 - half, 62, half * 2, 21);
        var gold = new Color("fff399");
        var border = new Color("05253a");
        // Una cinta de esmalte con filete doble sostiene el contraste al pasar las nubes.
        DrawRect(new(120 - half, 65, half * 2, 15), border);
        DrawRect(new(119 - half, 67, half * 2 + 2, 11), border);
        DrawRect(new(120 - half, 66, half * 2, 1), new Color("41c89c"));
        DrawRect(new(120 - half, 78, half * 2, 1), new Color("149d83"));
        for (int i = 0; i < Subtitle.Length; i++)
        {
            string glyph = Subtitle[i].ToString();
            _lettering.Text(this, glyph, x, 65, "small", gold, border, clip);
            x += _lettering.Measure(glyph, "small") + 1;
        }
        if (tick >= 278)
        {
            DrawStone(120 - width / 2 - 10, 72);
            DrawStone(120 + width / 2 + 9, 72);
        }
    }

    private void DrawStone(int x, int y)
    {
        // Dos pequeños engastes simétricos, con un filo de luz de un píxel.
        DrawRect(new(x - 4, y, 9, 1), new Color("f4b44a"));
        DrawRect(new(x - 2, y - 2, 5, 5), new Color("05253a"));
        DrawRect(new(x - 1, y - 3, 3, 7), new Color("ffdf7b"));
        DrawRect(new(x - 2, y - 1, 5, 3), new Color("fff7a4"));
        DrawRect(new(x - 1, y - 1, 3, 3), new Color("00bd89"));
        DrawRect(new(x - 1, y - 1, 2, 1), Colors.White);
    }

    private Texture2D PrepareCloudFringe()
    {
        using var clouds = Texture("title-clouds").GetImage();
        using var band = Image.CreateEmpty(240, 256, false, Image.Format.Rgba8);
        band.Fill(Colors.Transparent);
        // La opacidad cae en escalones antes del recorte, para no dejar un corte
        // recto ni tapar la cara al desplazar la textura por los dos extremos.
        for (int y = 0; y < 256; y++)
        {
            for (int x = 0; x < 81; x++)
            {
                float opacity = Math.Min(1, (81 - x) / 43f);
                var left = clouds.GetPixel(38 + x, y);
                var right = clouds.GetPixel(227 - x, y);
                band.SetPixel(x, y, new Color(left, opacity * left.A));
                band.SetPixel(239 - x, y, new Color(right, opacity * right.A));
            }
        }
        return ImageTexture.CreateFromImage(band);
    }

    private void DrawSkyEdge(int tick)
    {
        int scroll = tick / 4 % 256;
        for (int y = scroll - 256; y < 160; y += 256)
        {
            var tint = new Color(.67f, 1, .94f, .7f);
            DrawTexture(_cloudFringe, new(0, y), tint);
        }
    }
}
