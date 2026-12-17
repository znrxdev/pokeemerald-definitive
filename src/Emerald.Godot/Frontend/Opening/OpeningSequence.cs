using System.Text.Json;
using Godot;

public enum OpeningScene
{
    Copyright, Expansion, Forest, Ride, Journey, Undertow, Ball, Groudon, Kyogre, Collision, Clouds, Lightning, Rayquaza,
    TitleLogo, TitleBanner, TitleReady, TitleExit
}

/// <summary>El reloj del frontend avanza a 60 Hz. Dibujar dos veces el mismo tick nunca dispara otro sonido.</summary>
public partial class OpeningSequence : Control
{
    // Estas rutas pertenecen al manifiesto de importación y también las usa la presentación de Birch.
    private const string Art = "res://OpeningOriginal012/";
    private const int CopyrightEnd = 157;
    private const int CreditsDuration = 242;
    private const int ClassicLogoDuration = 290;
    private const int TitleLogoDuration = 130;
    private const int ReadyTick = 434;
    private static readonly Vector2 Screen = new(240, 160);
    private readonly Dictionary<string, Texture2D> _textures = [];
    private Dictionary<int, string> _legendPalette = null!;
    private bool _title;
    private bool _riderMay;
    private int _clock;
    private int _exit;
    private sealed record LegendProjection(Dictionary<int, string> Palette);

    public bool Classic
    {
        get; init;
    }
    public OpeningScene Scene { get; private set; } = OpeningScene.Copyright;
    public int SceneTick
    {
        get; private set;
    }
    public bool TitleReady => _title && _clock >= ReadyTick && _exit == 0;
    public bool TitleLeaving => _exit != 0;
    public bool TitleRepeating
    {
        get; private set;
    }

    public override void _Ready()
    {
        Size = Screen;
        ClipContents = true;
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.Nearest;
        LoadAudio();
        if (!Classic)
            PrepareDefinitiveArt();
        _legendPalette = JsonSerializer.Deserialize<LegendProjection>(
            Godot.FileAccess.GetFileAsString(Art + "legend-projection-r14.json"))!.Palette;
        // Elección visual aislada del generador y la identidad de la partida.
        _riderMay = (Time.GetTicksUsec() & 1) != 0;
    }

    public void FitWindow()
    {
        // canvas_items ya aplica una escala. La compensamos para que cada píxel ocupe
        // un cuadrado entero en la pantalla física, también en ventanas panorámicas.
        Vector2 pixels = GetWindow().Size;
        if (pixels.X <= 0 || pixels.Y <= 0)
            return;
        Vector2 stretch = GetViewport().GetStretchTransform().Scale;
        float fit = Math.Min(pixels.X / Screen.X, pixels.Y / Screen.Y);
        float zoom = fit >= 1 ? Mathf.Floor(fit) : fit;
        Scale = Vector2.One * zoom / stretch;
        Position = ((pixels - Screen * zoom) / 2).Floor() / stretch;
    }

    public void EnterTitle(bool revealSkipped)
    {
        ReleaseJourney();
        _title = true;
        TitleRepeating = false;
        _exit = 0;
        _clock = revealSkipped ? ReadyTick + 16 : 0;
        // Al saltar se corta también el grito activo antes de la primera nota del título.
        StopEffects();
        PlayMusic("mus_title");
        Show();
        Publish(revealSkipped ? OpeningScene.TitleReady : OpeningScene.TitleLogo, revealSkipped ? 16 : 0);
    }

    public void Restart()
    {
        _title = false;
        TitleRepeating = false;
        _clock = 0;
        _exit = 0;
        PlayMusic(null);
        StopEffects();
        Show();
        Publish(OpeningScene.Copyright, 0);
    }

    public void SkipTitleReveal()
    {
        if (_title && !TitleReady && !TitleLeaving)
        {
            _clock = ReadyTick + 16;
            Publish(OpeningScene.TitleReady, 16);
        }
    }

    public void LeaveTitle(bool replay = false)
    {
        TitleRepeating = replay;
        _exit = 1;
    }

    /// <returns>Indica a BootHost que puede cambiar de fase sin avanzar la sesión dos veces.</returns>
    public bool Step()
    {
        _clock++;
        if (_title)
            return StepTitle();

        if (_clock < CopyrightEnd)
        {
            Publish(OpeningScene.Copyright, _clock);
            return false;
        }

        int creditTick = _clock - CopyrightEnd;
        if (creditTick < CreditsDuration)
        {
            // Leer las capas aquí evita bloquear el viaje una vez arrancada la música.
            if (!Classic && creditTick == 0)
                PrepareJourney();
            if (creditTick is 48 or 64 or 80 or 96 or 112)
                PlayEffect("se_bike_hop", Classic ? 1 : .52f);
            if (creditTick == 128)
                PlayEffect("se_m_double_slap", Classic ? 1 : .58f);
            Publish(OpeningScene.Expansion, creditTick);
            return false;
        }

        int musicTick = creditTick - CreditsDuration;
        return Classic ? StepClassic(musicTick) : StepDefinitive(musicTick);
    }

    private bool StepTitle()
    {
        if (TitleLeaving)
        {
            FadeMusic(1 - _exit / 16f);
            Publish(OpeningScene.TitleExit, _exit);
            _exit++;
            return _exit > 16;
        }

        int bannerTick = Classic ? ClassicLogoDuration : TitleLogoDuration;
        if (_clock < bannerTick)
            Publish(OpeningScene.TitleLogo, _clock);
        else if (_clock < ReadyTick)
            Publish(OpeningScene.TitleBanner, _clock - bannerTick);
        else
        {
            Publish(OpeningScene.TitleReady, _clock - ReadyTick);
            // La pista del título tiene un final escrito. Al terminar, vuelve la película entera.
            if (!MusicPlaying)
                LeaveTitle(replay: true);
        }
        return false;
    }

    public bool CanSkipOpening => !Classic || Scene switch
    {
        OpeningScene.Copyright => false,
        OpeningScene.Expansion => SceneTick is >= 17 and < 225,
        OpeningScene.Forest => SceneTick >= 16 && SceneTick < 1008,
        OpeningScene.Ride => SceneTick >= 16 && SceneTick < 1947 - ForestDuration,
        _ => true
    };

    public bool SkipOpening()
    {
        if (!CanSkipOpening)
            return false;
        if (!Classic || Scene != OpeningScene.Expansion)
            return true;
        StopEffects();
        _clock = CopyrightEnd + CreditsDuration - 1;
        return false;
    }

    private void Publish(OpeningScene scene, int tick)
    {
        if (Scene == OpeningScene.Journey && scene != Scene)
            ReleaseJourney();
        if (scene == OpeningScene.Journey && scene != Scene)
            StartJourney();
        Scene = scene;
        SceneTick = tick;
        QueueRedraw();
    }

    private Texture2D Texture(string name)
    {
        if (!_textures.TryGetValue(name, out var texture))
            _textures.Add(name, texture = GD.Load<Texture2D>(Art + name + ".png")
                ?? throw new InvalidDataException("Missing original intro texture: " + name));
        return texture;
    }

    private void Layer(string name, int x = 0, int y = 0, float opacity = 1)
        => DrawTexture(Texture(name), new(x, y), new Color(1, 1, 1, opacity));

    private void Tile(string name, int x, int y, int periodX = 256, int periodY = 256, float opacity = 1,
        int sourceX = 0, int? activeHeight = null)
    {
        x = ((x % periodX) + periodX) % periodX;
        y = ((y % periodY) + periodY) % periodY;
        var texture = Texture(name);
        int height = activeHeight ?? periodY;
        for (int left = -x; left < 240; left += periodX)
            for (int top = -y; top < 160; top += periodY)
                DrawTextureRectRegion(texture, new(left, top, periodX, height), new(sourceX, 0, periodX, height),
                    new Color(1, 1, 1, opacity));
    }

    private void Sprite(string name, int frame, int width, int height, int x, int y, bool flip = false)
    {
        var texture = Texture(name);
        DrawSetTransform(new(x, y), 0, new(flip ? -1 : 1, 1));
        DrawTextureRectRegion(texture, new(-width / 2, -height / 2, width, height), new(0, frame * height, width, height));
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }

    private void Fade(Color color, float opacity)
    {
        if (opacity > 0)
            DrawRect(new(Vector2.Zero, Screen), new(color, Mathf.Clamp(opacity, 0, 1)));
    }

    public override void _Draw()
    {
        DrawRect(new(Vector2.Zero, Screen), Colors.Black);
        if (Scene == OpeningScene.Copyright)
        {
            Layer("copyright");
            if (!Classic)
                DrawFanCredit(122);
            Fade(Classic ? Colors.White : Colors.Black, 1 - SceneTick / 16f);
            Fade(Colors.Black, (SceneTick - 140) / 16f);
        }
        else if (Scene == OpeningScene.Expansion)
            Expansion(SceneTick);
        else if (Classic)
            DrawClassic(SceneTick);
        else
            DrawDefinitive(SceneTick);
    }

    private static readonly int[] EggWalk = [2, 1, 0, 1, 2, 3, 4, 3];
    private static readonly int[] EggDizzy = [5, 6, 7, 6];
    private void Expansion(int tick)
    {
        Layer("powered-by", opacity: Mathf.Clamp(tick / 16f, 0, 1));
        Layer("credits", opacity: Mathf.Clamp((tick - 16) / 16f, 0, 1));
        int egg = tick < 128 ? EggWalk[tick / 4 % 8] : EggDizzy[(tick - 128) / 12 % 4];
        Sprite("dizzy", egg, 32, 32, Math.Max(172, 300 - tick), 138);
        int flying = Math.Clamp(tick - 99, 0, 29);
        int hit = Math.Max(0, tick - 128);
        int frame = tick < 128 ? 0 : hit < 69 ? 1 : 2;
        int yOffset = 0;
        for (int step = 0; step < flying; step++)
            yOffset += (99 + step) % 32 >= 16 ? -1 : 1;
        if (hit > 0)
            yOffset = (int)(2 * Math.Sin((180 + Math.Min(hit - 1, 48) * 4) * Math.PI / 180));
        Sprite(hit is > 0 and <= 49 && (hit - 1) % 16 < 8 ? "porygon-shiny" : "porygon", frame, 64, 64,
            -32 + flying * 6 - Math.Min(hit, 49) * 2, 115 + yOffset);
        Fade(Colors.Black, (tick - 225) / 16f);
    }

    private void DrawForestDrops(int tick)
    {
        if (tick is >= 76 and < 398)
        {
            int slide = Math.Clamp(tick - 77, 0, 120);
            int x = 236 - slide, y = -14 + (slide + 1) / 2;
            if (tick < 198)
            {
                y += IntroSine[(slide * 2 - 2) & 255] / 32;
                DrawDrop(x, y, 512, -IntroSine[(slide * 2 + 62) & 255] / 16 - 16);
            }
            else if (tick < 270)
            {
                int swing = tick < 207 ? 128 - (tick - 198) * 8 : IntroSine[((tick - 207) * 8) & 255] / 16 + 64;
                x = 120 + IntroSine[(swing + 64) & 255] / 64;
                y = 45 + IntroSine[swing & 255] / 64 + Math.Max(0, tick - 252) * 4;
                DrawDrop(x, y, 576, 0);
            }
            else
                DrawRipples(tick - 270, 120, 120);
        }
        if (tick >= 368)
            DrawShortDrop(tick - 368, 48, 0, 112);
        if (tick >= 384)
            DrawShortDrop(tick - 384, 200, 60, 128);
    }

    private void DrawShortDrop(int age, int x, int y, int bottom)
    {
        int fall = (bottom - y + 3) / 4;
        if (age < fall)
            DrawDrop(x, y + 4 * age, 1024, 0);
        else
            DrawRipples(age - fall, x, y + 4 * fall);
    }

    private void DrawDrop(int x, int y, int reciprocalScale, int rotation)
    {
        float scale = 256f / reciprocalScale;
        DrawOpeningTiles("forest-drops", 0, 32, 32, x, y, new(scale, scale));
        DrawOpeningTiles("forest-drops", 16, 32, 16, x, y, new(scale, scale), rotation * Mathf.Tau / 256);
        DrawOpeningTiles("forest-drops", 24, 32, 16, x, y, new(scale, scale * .5f), rotation * Mathf.Tau / 256);
    }

    private void DrawRipples(int age, int x, int y)
    {
        for (int wave = 2; wave >= 0; wave--)
        {
            int time = age - wave * 8;
            if (time < 0)
                continue;
            int scale = 1024;
            for (int i = 0; i < time && scale >= 192; i++)
                scale = scale * 95 / 100;
            if (scale >= 192)
                DrawOpeningTiles("forest-drops", 48, 64, 32, x, y, Vector2.One * (256f / scale), opacity: .8f);
        }
    }

    private void DrawForestFlygon(int x, int y, int reciprocalScale)
    {
        DrawSetTransform(new(x, y), 0, Vector2.One * (256f / reciprocalScale));
        DrawTexture(Texture("forest-flygon"), new(-32, -16));
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }

    // El sprite OAM 1D continúa en el siguiente bloque de 8×8 aunque cambie de fila en el PNG.
    private void DrawOpeningTiles(string name, int first, int width, int height, int x, int y,
        Vector2 scale, float rotation = 0, float opacity = 1)
    {
        var sheet = Texture(name);
        int across = sheet.GetWidth() / 8;
        DrawSetTransform(new(x, y), rotation, scale);
        for (int dy = 0; dy < height; dy += 8)
            for (int dx = 0; dx < width; dx += 8)
            {
                int tile = first + dy / 8 * (width / 8) + dx / 8;
                DrawTextureRectRegion(sheet, new(dx - width / 2, dy - height / 2, 8, 8), new(tile % across * 8, tile / across * 8, 8, 8),
                    new Color(1, 1, 1, opacity));
            }
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }
}
