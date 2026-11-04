using System.Text.Json;
using Godot;

/// <summary>Native indexed artwork driven by the existing 60 Hz frontend clock.</summary>
public partial class OriginalOpening012 : Control
{
    private const string Art = "res://OpeningOriginal012/";
    private const string Audio = "res://OpeningAudio012/";
    private const int CopyrightEnd = 157;
    private const int CreditsDuration = 242;
    private const int ForestDuration = 1028;
    private const int RideDuration = 1042;
    private const int TitleLogoDuration = 34 + 256;
    private const int TitleBannerDuration = 144;
    private const int BallEnd = 45, GroudonEnd = BallEnd + 154, KyogreEnd = GroudonEnd + 262;
    private const int CloudsEnd = KyogreEnd + 181, LightningEnd = CloudsEnd + 121, RayquazaEnd = LightningEnd + 214;
    private static readonly Vector2 Screen = new(240, 160);
    private readonly Dictionary<string, Texture2D> _textures = [];
    private readonly Dictionary<string, AudioStreamWav> _tracks = [];
    private Dictionary<int, string> _legendPalette = null!;
    private AudioStreamPlayer _music = null!;
    private AudioStreamPlayer _effect = null!;
    private bool _title, _riderMay;
    private int _clock;
    private string? _currentMusic;
    private int _exit;
    private sealed record AudioTrack(string Id, int Frames, int LoopBegin, int LoopEnd);
    private sealed record AudioManifest(int Schema, AudioTrack[] Tracks);
    private sealed record LegendProjection(Dictionary<int, string> Palette);

    public string Scene { get; private set; } = "copyright";
    public int SceneTick { get; private set; }
    public bool TitleReady => _title && _clock >= TitleLogoDuration + TitleBannerDuration && _exit == 0;
    public bool TitleLeaving => _exit != 0;
    public bool TitleRepeating { get; private set; }
    public string? CurrentMusic => _currentMusic;
    public bool MusicPlaying => _music.Playing;

    public override void _Ready()
    {
        Size = Screen;
        ClipContents = true;
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.Nearest;
        _music = new() { Name = "OriginalOpeningMusic" };
        _effect = new() { Name = "OriginalOpeningEffects", MaxPolyphony = 3 };
        AddChild(_music);
        AddChild(_effect);
        _legendPalette = JsonSerializer.Deserialize<LegendProjection>(
            Godot.FileAccess.GetFileAsString(Art+"legend-projection-r14.json"))!.Palette;
        // Pure presentation choice. Campaign RNG and player identity start later.
        _riderMay = (Time.GetTicksUsec() & 1) != 0;
        var manifest = JsonSerializer.Deserialize<AudioManifest>(Godot.FileAccess.GetFileAsString(Audio + "manifest.json"));
        if (manifest?.Schema != 1) throw new InvalidDataException("Original opening audio manifest missing.");
        foreach (var track in manifest.Tracks)
        {
            var stream = (AudioStreamWav)GD.Load<AudioStreamWav>(Audio + track.Id + ".wav").Duplicate();
            if (!stream.Stereo || stream.MixRate != 44100 ||
                stream.Format != AudioStreamWav.FormatEnum.Format16Bits || stream.Data.Length != 4 * track.Frames)
                throw new InvalidDataException("Original opening PCM mismatch: " + track.Id);
            if (track.LoopEnd > 0)
            {
                stream.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
                stream.LoopBegin = track.LoopBegin;
                stream.LoopEnd = track.LoopEnd;
            }
            _tracks.Add(track.Id, stream);
        }
        _tracks.Add("se_ball_open", GD.Load<AudioStreamWav>("res://CaptureOriginal006/se_ball_open.wav"));
    }

    public void PlayMusic(string? id)
    {
        if (id == _currentMusic) return;
        _music.Stop();
        _currentMusic = id;
        _music.VolumeLinear = 1;
        if (id is null) return;
        _music.Stream = _tracks[id];
        _music.Play();
    }

    public void PlayEffect(string id)
    {
        _effect.Stream = _tracks[id];
        _effect.Play();
    }

    public void FadeMusic(float gain) => _music.VolumeLinear = Mathf.Clamp(gain, 0, 1);
    public void StopEffects() => _effect.Stop();
    public void Resize(Vector2 area) => Scale = area / Screen;

    public void EnterTitle(bool revealSkipped)
    {
        _title = true;
        TitleRepeating = false;
        _exit = 0;
        _clock = revealSkipped ? TitleLogoDuration + TitleBannerDuration + 16 : 0;
        StopEffects();
        PlayMusic("mus_title");
        Show();
        Publish(revealSkipped ? "title-ready" : "title-logo", revealSkipped ? 16 : 0);
    }

    public void Restart()
    {
        _title = false;
        TitleRepeating = false;
        _clock = _exit = 0;
        PlayMusic(null);
        StopEffects();
        Show();
        Publish("copyright", 0);
    }

    public void SkipTitleReveal()
    {
        if (_title && !TitleReady && !TitleLeaving)
        {
            _clock = TitleLogoDuration + TitleBannerDuration + 16;
            Publish("title-ready", 16);
        }
    }

    public void LeaveTitle() => _exit = 1;

    /// <returns>True when the current opening or title exit is complete.</returns>
    public bool Step()
    {
        _clock++;
        if (_title)
        {
            if (_exit != 0)
            {
                FadeMusic(1 - _exit / 16f);
                Publish("title-exit", _exit);
                return ++_exit > 16;
            }
            if (_clock < TitleLogoDuration) Publish("title-logo", _clock);
            else if (_clock < TitleLogoDuration + TitleBannerDuration) Publish("title-banner", _clock - TitleLogoDuration);
            else
            {
                Publish("title-ready", _clock - TitleLogoDuration - TitleBannerDuration);
                if (!_music.Playing)
                {
                    TitleRepeating = true;
                    LeaveTitle();
                }
            }
            return false;
        }
        if (_clock < CopyrightEnd) Publish("copyright", _clock);
        else if (_clock < CopyrightEnd + CreditsDuration)
        {
            int tick = _clock - CopyrightEnd;
            if (tick is 48 or 64 or 80 or 96 or 112) PlayEffect("se_bike_hop");
            if (tick == 128) PlayEffect("se_m_double_slap");
            Publish("expansion", tick);
        }
        else
        {
            int tick = _clock - CopyrightEnd - CreditsDuration;
            if (tick < ForestDuration)
            {
                PlayMusic("mus_intro");
                Publish("forest", tick);
            }
            else if (tick < ForestDuration + RideDuration) Publish("ride", tick-ForestDuration);
            else
            {
                PlayMusic("mus_intro_battle");
                int cut = tick - ForestDuration - RideDuration;
                if (cut < BallEnd) Publish("ball", cut);
                else if (cut < GroudonEnd)
                {
                    if (cut == BallEnd+63) PlayEffect("cry_groudon");
                    Publish("groudon", cut - BallEnd);
                }
                else if (cut < KyogreEnd)
                {
                    if (cut == GroudonEnd+116) PlayEffect("cry_kyogre");
                    Publish("kyogre", cut - GroudonEnd);
                }
                else if (cut < CloudsEnd) Publish("clouds", cut - KyogreEnd);
                else if (cut < LightningEnd) Publish("lightning", cut - CloudsEnd);
                else if (cut < RayquazaEnd)
                {
                    if (cut == LightningEnd+53) PlayEffect("se_intro_blast");
                    Publish("rayquaza", cut - LightningEnd);
                }
                else return true;
            }
        }
        return false;
    }

    public bool CanSkipOpening => Scene switch
    {
        "copyright" => false,
        "expansion" => SceneTick is >= 17 and < 225,
        "forest" => SceneTick >= 16 && SceneTick < 1008,
        "ride" => SceneTick >= 16 && SceneTick < 1947-ForestDuration,
        _ => true
    };

    public bool SkipOpening()
    {
        if (!CanSkipOpening) return false;
        if (Scene != "expansion") return true;
        StopEffects();
        _clock = CopyrightEnd + CreditsDuration - 1;
        return false;
    }

    private void Publish(string scene, int tick)
    {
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
        DrawTextureRectRegion(texture, new(-width/2, -height/2, width, height), new(0, frame*height, width, height));
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }

    private void Fade(Color color, float opacity)
    {
        if (opacity > 0) DrawRect(new(Vector2.Zero, Screen), new(color, Mathf.Clamp(opacity, 0, 1)));
    }

    public override void _Draw()
    {
        int tick = SceneTick;
        DrawRect(new(Vector2.Zero, Screen), Colors.Black);
        switch (Scene)
        {
            case "copyright":
                Layer("copyright");
                Fade(Colors.White, 1 - tick / 16f);
                Fade(Colors.Black, (tick - 140) / 16f);
                break;
            case "expansion": Expansion(tick); break;
            case "forest": Forest(tick); break;
            case "ride": Ride(tick+ForestDuration); break;
            case "ball": SpinningBall(tick); break;
            case "groudon": Legend("groudon", tick); break;
            case "kyogre": Legend("kyogre", tick); break;
            case "clouds":
                Tile("legend-clouds_sun", 0, 0);
                int offset = Math.Clamp(80 - (tick - 16) / 2, 0, 80);
                Tile("legend-clouds_left", offset, 0, 512);
                Tile("legend-clouds_right", -offset, 0, 512);
                Fade(Colors.White, 1 - (tick - 16) / 16f);
                Fade(new Color("4a5252"), (tick - 96) / 64f);
                break;
            case "lightning": Lightning(tick); break;
            case "rayquaza": Rayquaza(tick); break;
            default: Title(tick); break;
        }
        if (Scene is "groudon" or "kyogre" or "clouds" or "lightning" or "rayquaza")
        {
            int height = Scene=="groudon" ? Math.Min(32,tick*4) : 32;
            DrawRect(new(0,0,240,height),Colors.Black);
            DrawRect(new(0,160-height,240,height),Colors.Black);
        }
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
            -32 + flying * 6 - Math.Min(hit, 49)*2, 115 + yOffset);
        Fade(Colors.Black, (tick - 225) / 16f);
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
        Tile("forest-2", 0, 80-(pan*3+7)/8, periodY:512, activeHeight:256);
        Tile("forest-1", 0, 24-(pan+1)/2, periodY:512, activeHeight:256);
        if (tick >= 560)
            for (int i = 0; i < 8; i++)
                if ((tick + i*13) % 80 < 32)
                    Sprite("forest-sparkle", ((tick+i*13)%80)/2%5, 16, 16, 16+i*29, 48+((i*37)%89));
        Tile("forest-0", 0, 40-(pan*3+3)/4, periodY:512, activeHeight:256);
        DrawForestDrops(tick);
        if (tick < 320) DrawGameFreak(tick);
        if (tick is >= 833 and < 852)
        {
            int age = tick - 833;
            int angle = age * 3;
            DrawForestFlygon(120 - Sin(angle,140),160 - Sin(angle,120),128 + age*7);
        }
        Fade(Colors.Black, 1-tick/16f);
        Fade(Colors.White, (tick-1008)/16f);
    }

    private void DrawForestDrops(int tick)
    {
        if (tick is >= 76 and < 398)
        {
            int slide = Math.Clamp(tick - 77,0,120);
            int x = 236-slide, y = -14+(slide+1)/2;
            if (tick < 198)
            {
                y += IntroSine[(slide*2-2)&255]/32;
                DrawDrop(x,y,512,-IntroSine[(slide*2+62)&255]/16-16);
            }
            else if (tick < 270)
            {
                int swing = tick < 207 ? 128-(tick-198)*8 : IntroSine[((tick-207)*8)&255]/16+64;
                x = 120+IntroSine[(swing+64)&255]/64;
                y = 45+IntroSine[swing&255]/64+Math.Max(0,tick-252)*4;
                DrawDrop(x,y,576,0);
            }
            else DrawRipples(tick-270,120,120);
        }
        if (tick >= 368) DrawShortDrop(tick-368,48,0,112);
        if (tick >= 384) DrawShortDrop(tick-384,200,60,128);
    }

    private void DrawShortDrop(int age, int x, int y, int bottom)
    {
        int fall = (bottom-y+3)/4;
        if (age < fall) DrawDrop(x,y+4*age,1024,0);
        else DrawRipples(age-fall,x,y+4*fall);
    }

    private void DrawDrop(int x, int y, int reciprocalScale, int rotation)
    {
        float scale = 256f/reciprocalScale;
        DrawOpeningTiles("forest-drops",0,32,32,x,y,new(scale,scale));
        DrawOpeningTiles("forest-drops",16,32,16,x,y,new(scale,scale),rotation*Mathf.Tau/256);
        DrawOpeningTiles("forest-drops",24,32,16,x,y,new(scale,scale*.5f),rotation*Mathf.Tau/256);
    }

    private void DrawRipples(int age, int x, int y)
    {
        for (int wave=2;wave>=0;wave--)
        {
            int time = age-wave*8;
            if (time<0) continue;
            int scale = 1024;
            for (int i=0;i<time && scale>=192;i++) scale=scale*95/100;
            if (scale>=192)
                DrawOpeningTiles("forest-drops",48,64,32,x,y,Vector2.One*(256f/scale),opacity:.8f);
        }
    }

    private void DrawForestFlygon(int x, int y, int reciprocalScale)
    {
        DrawSetTransform(new(x,y),0,Vector2.One*(256f/reciprocalScale));
        DrawTexture(Texture("forest-flygon"),new(-32,-16));
        DrawSetTransform(Vector2.Zero,0,Vector2.One);
    }

    private static readonly int[] GameFreakTiles = [80,84,88,92,96,100,92,84,104];
    private static readonly int[] GameFreakX = [-72,-56,-40,-24,8,24,40,56,72];
    private static readonly int[] GameFreakDelay = [0,23,23,49,62,36,36,10,10];
    private static readonly int[] GameFreakSpeed = [256,192,128,64,0,64,128,192,256];

    private void DrawGameFreak(int tick)
    {
        int exit = Math.Clamp(tick-272,0,48);
        float opacity = 1-Math.Clamp((tick-256)/16f,0,1);
        if (tick>=128 && opacity>0)
            DrawOpeningTiles("forest-logo",128,32,64,120,74,Vector2.One,
                opacity:Math.Min(opacity,(tick-128)/16f));
        for (int i=0;i<GameFreakTiles.Length;i++)
        {
            int age=tick-GameFreakDelay[i];
            if (age<0) continue;
            int size = age<16 ? 128+age*16 : age<24 ? 384-(age-16)*16 : 256+exit*8;
            int x=120+GameFreakX[i]+Math.Sign(GameFreakX[i])*GameFreakSpeed[i]*exit/256;
            DrawOpeningTiles("forest-logo",GameFreakTiles[i],16,16,x,76,Vector2.One*(size/256f),
                opacity:1-exit/48f);
        }
    }

    // OAM 1D sprites read consecutive tiles, regardless of the source PNG row width.
    private void DrawOpeningTiles(string name, int first, int width, int height, int x, int y,
        Vector2 scale, float rotation=0, float opacity=1)
    {
        var sheet=Texture(name);
        int across = sheet.GetWidth()/8;
        DrawSetTransform(new(x,y),rotation,scale);
        for (int dy=0;dy<height;dy+=8)
        for (int dx=0;dx<width;dx+=8)
        {
            int tile=first+dy/8*(width/8)+dx/8;
            DrawTextureRectRegion(sheet,new(dx-width/2,dy-height/2,8,8),new(tile%across*8,tile/across*8,8,8),
                new Color(1,1,1,opacity));
        }
        DrawSetTransform(Vector2.Zero,0,Vector2.One);
    }

    private void SpinningBall(int tick)
    {
        Fade(Colors.White,1); // Affine BG transparent index and out-of-bounds reveal palette entry zero.
        int age = Math.Min(tick,43);
        int divisor = age*(age-1);
        if (divisor > 0)
        {
            float zoom = 256f/(0x10000/divisor);
            DrawSetTransform(new Vector2(120,80),-age*Mathf.Tau/64,Vector2.One*zoom);
            DrawTexture(Texture("legend-ball"),new(-128,-128));
            DrawSetTransform(Vector2.Zero,0,Vector2.One);
        }
        Fade(Colors.White,Math.Max(1-tick/16f,(tick-28)/16f));
    }

    private void Legend(string name, int tick)
    {
        bool groudon=name=="groudon";
        DrawLegendWave(name,tick,groudon);
        var (x,y) = groudon ? GroudonAnchor(tick) : KyogreAnchor(tick);
        int zoomAge = Math.Max(0,tick-(groudon?89:181));
        int reciprocal = Math.Max(0,256-zoomAge*8);
        if (groudon && tick is >= 79 and < 89) reciprocal = 256 + Sin((tick-79)*6,64);
        if (!groudon && tick is >= 181 and < 213)
        {
            int angle = (tick-181)*4;
            x = angle < 64 ? 88 + Sin(angle,60) : 128 + Sin(angle,20);
        }
        // PanFadeAndZoomScreen attaches the texture's (128,128) to the screen anchor.
        var texture=Texture("legend-"+name);
        if (reciprocal!=0)
        {
            float scale=256f/reciprocal;
            int outline = groudon ? GroudonOutline(tick) : KyogreOutline(tick);
            var mask = outline == 0 ? null : Texture("legend-"+name+"-outline-r14");
            var origin=new Vector2(x,y)-new Vector2(128,128)*scale;
            origin=new(Mathf.PosMod(origin.X,512*scale),Mathf.PosMod(origin.Y,512*scale));
            for(int sx=-1;sx<=1;sx++)
            for(int sy=-1;sy<=1;sy++)
            {
                var destination = new Rect2(origin+new Vector2(sx*512,sy*512)*scale,new Vector2(512,512)*scale);
                DrawTextureRectRegion(texture,destination,new(0,0,512,512));
                if (mask is not null) DrawTextureRect(mask,destination,false,LegendColor(outline));
            }
        }
        if (!groudon && tick>=32)
            for(int i=0;i<KyogreBubbleOrigins.Length;i++)
            {
                var point=KyogreBubbleOrigins[i];
                int age=(tick-32+i*7)%48;
                Sprite("legend-bubbles",age/4,16,16,(int)point.X,(int)point.Y-age/2);
            }
        int fadeStart = groudon ? 89 : 197;
        Fade(Colors.White, Math.Max(1-tick/16f,Math.Max(0,(tick-fadeStart+3)/4)/16f));
    }

    private Color LegendColor(int index) => new(_legendPalette[index]);

    private static int GroudonOutline(int tick) => tick switch
    {
        >= 29 and < 41 => 241 + Math.Min((tick-29)/2,4),
        >= 41 and < 53 => 246-(tick-41)/2,
        _ => 0
    };

    private static int KyogreOutline(int tick) => tick switch
    {
        >= 121 and < 145 => 245-Math.Min((tick-121)/4,4),
        >= 145 and < 165 => 241+(tick-145)/4,
        _ => 0
    };

    private void DrawLegendWave(string name,int tick,bool horizontal)
    {
        var texture=Texture("legend-"+name+"-bg");
        int phase=(Math.Max(0,tick-(horizontal?12:0))/2)&63;
        for (int y=0;y<160;y++)
        {
            int wave = IntroSine[(y+phase)*4&255]*4/256;
            if (horizontal)
            {
                DrawTextureRectRegion(texture,new(-wave,y,256,1),new(0,y,256,1));
                if(wave<0) DrawTextureRectRegion(texture,new(-wave-256,y,256,1),new(0,y,256,1));
            }
            else DrawTextureRectRegion(texture,new(0,y,256,1),new(0,(y+wave)&255,256,1));
        }
    }

    private static readonly Vector2I[] KyogreBubbleOrigins = [new(66,64),new(96,96),new(128,64),new(144,48),new(160,72),new(176,96)];

    private static (int X,int Y) GroudonAnchor(int tick)
    {
        int shake=tick%4<2?0:3;
        return tick switch
        {
            < 12 => (-96,-175),
            < 28 => (-96+(tick-12)*16,-175),
            < 60 => (160,-175+shake),
            < 63 => (-96,169+shake),
            < 79 => (80,41+shake),
            < 89 => (80+(tick-79)*4,40+(tick-79)*4+shake),
            _ => (120,80)
        };
    }

    private static (int X,int Y) KyogreAnchor(int tick)
    {
        if (tick<16) return (336,80);
        if (tick<32)
        {
            float angle=(tick-16)*Mathf.Pi/32;
            return (344-(int)(256*Mathf.Sin(angle)),84-(int)(64*Mathf.Cos(angle)));
        }
        return tick switch
        {
            >= 57 and < 65 or >= 93 and < 101 => (344,-174),
            >= 73 and < 81 or >= 109 and < 117 => (88,-168),
            _ => (88,84)
        };
    }

    private void Lightning(int tick)
    {
        int local = tick < 72 ? tick : tick - 72;
        int x = tick < 72 ? 200 : 40;
        DrawRayquazaSky(local < 26
            ? LegendColor(local < 6 ? 225+local : 230-Math.Min((local-6)/4,5)) : LegendColor(225));
        if (local < 4)
        {
            for (int i = 0; i < 3; i++)
                Sprite("legend-lightning", i+3*(local/2),32,32,x,48+i*32);
        }
    }

    private void Rayquaza(int tick)
    {
        DrawRayquazaSky(LegendColor(225).Lerp(new Color("adcef7"),Math.Clamp(tick/16f,0,1)));
        DrawRayquazaMask("right",LegendColor(209+Math.Min(tick/2,5)));
        if (tick >= 21) DrawRayquazaMask("left",LegendColor(209+Math.Min((tick-21)/2,5)));
        if (tick >= 43) DrawRayquazaMask("mouth",LegendColor(193+Math.Min((tick-43)/2,5)));
        if (tick is >= 56 and < 155 && (tick&1)!=0)
        {
            int scale = 256 - IntroSine[Math.Min((tick-56)/2,64)]/2;
            DrawOpeningTiles("legend-orb",16,64,64,120,88,Vector2.One*(256f/scale));
        }
        Fade(Colors.White,(tick-141)/16f);
    }

    private void DrawRayquazaSky(Color sky)
    {
        Tile("legend-rayquaza",0,0);
        DrawRayquazaMask("sky",sky);
        Tile("legend-ray-clouds",0,0,512);
    }

    private void DrawRayquazaMask(string part, Color color) =>
        DrawTexture(Texture("legend-ray-mask-"+part+"-r14"),Vector2.Zero,color);

    private void Title(int tick)
    {
        bool ready = Scene is "title-ready" or "title-exit";
        if (ready)
        {
            Layer("title-rayquaza");
            Tile("title-clouds", 0, Math.Max(0,_clock-TitleLogoDuration-TitleBannerDuration)/4, opacity:.55f);
        }
        else DrawRect(new(Vector2.Zero,Screen), Colors.White);
        Layer("title-logo", 29, Scene=="title-logo" ? 32 : ready ? 0 : Math.Max(0,32-tick/2));
        if (Scene != "title-logo")
            Layer("title-emerald-version", 66, ready ? 50 : Math.Min(50,tick-14), ready ? 1 : Math.Min(1,tick/32f));
        if (ready)
        {
            var banner = Texture("title-press-start");
            if (((tick+1)&16)!=0 || Scene=="title-exit")
                DrawTextureRectRegion(banner, new(48,104,160,8), new(0,0,160,8));
            DrawTextureRectRegion(banner, new(48,144,160,16), new(0,8,160,16));
        }
        else if (Scene=="title-logo" && tick is >= 34)
        {
            int sweep = tick-34;
            int shine = sweep < 22 ? sweep : sweep is >= 80 and < 104 ? sweep-80 : sweep is >= 192 and < 214 ? sweep-192 : -1;
            if (shine >= 0) Layer("title-logo-shine", 21+shine*7, 29, .75f);
        }
        if (Scene=="title-logo") Fade(Colors.White, 1-tick/34f);
        if (Scene=="title-exit") Fade(Colors.White, tick/16f);
    }
}
