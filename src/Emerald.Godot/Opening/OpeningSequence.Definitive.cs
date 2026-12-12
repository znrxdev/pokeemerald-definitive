using Godot;

public partial class OpeningSequence
{
    // A 60 Hz cada tick corresponde a 735 muestras de los WAV de 44 100 Hz.
    // Son entradas absolutas en cada pieza. Cambiar el primer plano no desplaza los demás acentos.
    private const int RideCue = 1033;
    private const int JourneyCue = 1409;
    private const int ReflectionCue = 1878;
    private const int ConflictCue = 2096;

    // mus_intro_battle arranca en cero. El último golpe es el 884 y la pista termina en el 904.
    private const int SeaCue = 182;
    private const int CollisionCue = 319;
    private const int StormCue = 476;
    private const int SkyCue = 594;
    private const int BlastCue = 732;
    private const int LastChord = 884;
    private const int TitleCue = 904;
    private const float ConflictVolume = .85f;

    private bool StepDefinitive(int tick)
    {
        if (tick == 0)
            PlayMusic("mus_intro");

        if (tick < RideCue)
            Publish(OpeningScene.Forest, tick);
        else if (tick < JourneyCue)
            Publish(OpeningScene.Ride, tick - RideCue);
        else if (tick < ReflectionCue)
            Publish(OpeningScene.Journey, tick - JourneyCue);
        else if (tick < ConflictCue)
            Publish(OpeningScene.Undertow, tick - ReflectionCue);
        else
            return StepConflict(tick - ConflictCue);
        return false;
    }

    private bool StepConflict(int tick)
    {
        // Los sonidos de tierra y mar tienen cuatro ticks de ataque. El grito 384
        // empieza de inmediato y su pico es mucho más alto que los de la introducción.
        switch (tick)
        {
            case 0:
                PlayMusic("mus_intro_battle");
                FadeMusic(ConflictVolume);
                break;
            case 103 - 4:
                PlayEffect("cry_groudon");
                break;
            case SeaCue + 75:
                PlayEffect("cry_kyogre");
                break;
            case SkyCue:
                PlayEffect("cry_rayquaza", .26f);
                break;
            case BlastCue - 3:
                PlayEffect("se_intro_blast");
                break;
        }
        if (tick >= TitleCue)
            return true;
        if (tick >= TitleCue - 12)
            FadeMusic(ConflictVolume * (TitleCue - tick) / 12);

        if (tick < SeaCue)
            Publish(OpeningScene.Groudon, tick);
        else if (tick < CollisionCue)
            Publish(OpeningScene.Kyogre, tick - SeaCue);
        else if (tick < StormCue)
            Publish(OpeningScene.Collision, tick - CollisionCue);
        else if (tick < SkyCue)
            Publish(OpeningScene.Clouds, tick - StormCue);
        else
            Publish(OpeningScene.Rayquaza, tick - SkyCue);
        return false;
    }

    private void DrawDefinitive(int tick)
    {
        switch (Scene)
        {
            case OpeningScene.Forest:
                DrawDawn(tick);
                break;
            case OpeningScene.Ride:
                DrawChase(tick);
                break;
            case OpeningScene.Journey:
                DrawJourney(tick);
                Fade(Mist, 1 - tick / 12f);
                Fade(DeepWater, Progress(tick, ReflectionCue - JourneyCue - 22, ReflectionCue - JourneyCue));
                break;
            case OpeningScene.Undertow:
                DrawUndertow(tick);
                break;
            case OpeningScene.Groudon:
                DrawLand(tick);
                break;
            case OpeningScene.Kyogre:
                DrawSea(tick);
                break;
            case OpeningScene.Collision:
                DrawCollision(tick);
                break;
            case OpeningScene.Clouds:
                DrawStorm(tick);
                break;
            case OpeningScene.Rayquaza:
                DrawAscent(tick);
                break;
            default:
                DrawTitle(_clock);
                break;
        }
    }

    private static float Progress(int tick, int start, int end) =>
        Mathf.Clamp((tick - start) / (float)(end - start), 0, 1);

    private static int Pan(int tick, int start, int end, int distance)
    {
        // La cámara arranca y se detiene sin salto. Redondear solo al final evita acumular error.
        float u = Progress(tick, start, end);
        return Mathf.RoundToInt(distance * u * u * (3 - 2 * u));
    }

    private static readonly Color Mist = new("c3f8dc");
    private static readonly Color DeepWater = new("042038");

    private void DrawDawn(int tick)
    {
        int lift = Pan(tick, 402, 940, 344);
        Tile("forest-3", 0, 0);
        if (tick >= 741 && tick < 853)
        {
            int flight = tick - 741;
            DrawForestFlygon(32 + flight * 2, 48 - Sin(flight, 15), 625 - flight * 3);
        }

        // La hoja del primer plano recorre el doble que el seto lejano.
        Tile("forest-2", 0, 80 - lift * 3 / 8, periodY: 512, activeHeight: 256);
        Tile("forest-1", 0, 24 - lift / 2, periodY: 512, activeHeight: 256);
        if (tick < 585)
            DrawPool(tick, lift);
        Tile("forest-0", 0, 40 - lift * 3 / 4 + Sin(tick, 1), periodY: 512, activeHeight: 256);
        Fade(DeepWater, .56f * (1 - Progress(tick, 140, 714)));
        DrawForestDrops(tick - 10);
        for (int i = 0; i < 10; i++)
        {
            int age = (tick + i * 39) % 155;
            if (age < 19 && tick > 280)
                Sprite("forest-sparkle", age / 4, 16, 16, 13 + 22 * i, 48 + i * 43 % 74 - age / 3);
        }
        if (tick is >= 853 and < 923)
        {
            int flight = tick - 853;
            DrawForestFlygon(316 - flight * 6, 108 - Sin(flight * 2, 60), 235 - Sin(flight * 2, 90));
        }
        Fade(Colors.Black, 1 - tick / 55f);
        Fade(Mist, Progress(tick, RideCue - 20, RideCue));
    }

    private void DrawPool(int tick, int lift)
    {
        // El reflejo invierte las hojas y pierde luz con la profundidad.
        var leaves = Texture("forest-1");
        for (int row = 0; row < 66; row++)
        {
            int y = 94 + row + lift / 2;
            if (y >= 160)
                break;
            int wave = Sin(tick * 2 + row * 6, 2);
            var tint = new Color(.53f, .94f, 1, .40f - row * .005f);
            DrawTextureRectRegion(leaves, new(wave, y, 240, 1), new(0, 98 - row, 240, 1), tint);
        }
    }

    private Texture2D PrepareRideClouds()
    {
        // En esta mitad del mapa de bits, el índice negro cubre el cielo.
        // La copia local lo vuelve transparente y deja ver las montañas de la otra capa.
        using var atlas = Texture("ride-clouds_bg").GetImage();
        using var clouds = atlas.GetRegion(new(256, 0, 256, 53));
        for (int y = 0; y < clouds.GetHeight(); y++)
        {
            for (int x = 0; x < clouds.GetWidth(); x++)
            {
                if (clouds.GetPixel(x, y) == Colors.Black)
                    clouds.SetPixel(x, y, Colors.Transparent);
            }
        }
        return ImageTexture.CreateFromImage(clouds);
    }

    private void DrawChase(int tick)
    {
        // Tres velocidades mantienen el horizonte legible mientras el suelo corre bajo las ruedas.
        Tile("ride-trees", -tick / 18, 0);
        for (int left = tick / 8 - 256; left < 240; left += 256)
            DrawTexture(_rideClouds, new(left, -5));
        DrawSmallTrees(tick * 2);
        Tile("ride-trees", -tick / 2, 0, sourceX: 256);
        Tile("ride-grass", -tick * 4, 0);
        int x = 205 - Pan(tick, -45, 111, 86) + Pan(tick, 121, 227, 31) - Pan(tick, 255, 369, 191);
        int y = 102 + Sin(tick * 8, 1);
        Sprite("ride-bicycle", tick / 8 % 4, 64, 32, x, y + 8);
        Sprite(_riderMay ? "ride-may" : "ride-brendan", tick / 4 % 4, 64, 64, x, y);
        int leap = Sin(Math.Clamp((tick - 103) * 3, 0, 128), 19);
        Sprite("ride-manectric", tick / 4 % 4, 64, 64, 273 - tick * 2, 124 - leap);
        Sprite("ride-torchic", TorchicStride[tick / 4 % 4], 32, 32, x + 54 + Sin(tick, 12), 117);
        Sprite("ride-volbeat", tick / 2 % 2, 32, 32, 273 - tick, 59 + Sin(tick * 3, 11));
        if (tick > 183)
        {
            int wing = 344 - (tick - 183) * 3;
            int altitude = 30 + Sin(tick * 2, 10);
            Sprite("ride-flygon", 1, 64, 64, wing + 64, altitude);
            Sprite("ride-flygon", 0, 64, 64, wing, altitude);
        }
        // La franja de primer plano solo ocupa el borde inferior. Repetirla
        // en vertical taparía el cielo con la base opaca del atlas.
        for (int left = tick * 7 % 256 - 256; left < 240; left += 256)
            DrawTextureRectRegion(Texture("ride-grass"), new(left, 142, 256, 18),
                new(0, 94, 256, 18), new Color(.7f, .85f, .74f));
        Fade(Mist, Math.Max(1 - tick / 14f, Progress(tick, JourneyCue - RideCue - 14, JourneyCue - RideCue)));
    }
}
