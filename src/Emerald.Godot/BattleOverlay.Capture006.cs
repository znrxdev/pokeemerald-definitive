using System.Text.Json;
using Emerald.Application;
using Emerald.Core;
using Godot;

public partial class BattleOverlay066
{
    private const string CaptureRoot006 = "res://CaptureOriginal006/";
    private readonly Dictionary<string, Texture2D> _captureTextures006 = [];
    private Dictionary<string, DexEntry006>? _captureDex006;
    private NativeWindow001? _captureWindow006;
    public int CaptureWindowFrame006 { get; set; }
    private sealed record DexEntry006(int Number, string Name, string Category,
        string Description, string Height, string Weight);

    private CaptureVisualFrame006? CaptureFrame006 => Visual003?.Event?.Capture006 is {} clip
        ? clip.Frames[Visual003.Tick] : null;

    private Texture2D CaptureTexture006(string name)
    {
        if (!_captureTextures006.TryGetValue(name, out var texture))
            _captureTextures006[name] = texture = GD.Load<Texture2D>(CaptureRoot006 + name + ".png")
                ?? throw new InvalidDataException($"Missing original capture asset {name}.");
        return texture;
    }

    private void DrawCaptureChoice006(int selection)
    {
        (_captureWindow006 ??= new()).Draw(this, new(192, 64, 48, 48), CaptureWindowFrame006);
        Text("YES", 208, 73, 24);
        Text("NO", 208, 89, 24);
        Cursor(201, 72 + selection * 16);
    }

    private void DrawCaptureDex006(SpeciesId species)
    {
        _captureDex006 ??= JsonSerializer.Deserialize<Dictionary<string, DexEntry006>>(
            Godot.FileAccess.GetFileAsString(CaptureRoot006 + "dex.json"))!;
        string name = SourceBattleSpecies002.ArtKey(species);
        var entry = _captureDex006[name];
        DrawTexture(CaptureTexture006((Engine.GetPhysicsFrames() & 16) == 0 ? "dex-alt" : "dex"), Vector2.Zero);
        bool shiny = _snapshot?.OpponentShiny002 == true;
        var portrait = shiny ? SpeciesPortraitTexture.Find(species, _snapshot?.OpponentGender, true)
            : SpeciesPortraitTexture.TryLoad($"res://PokedexOriginal002/species/{entry.Number}.png");
        DrawCaughtSprite008(portrait,48,56);
        DrawTexture(CaptureTexture006("footprint-" + name), new(200, 64));
        const string title = "POKéDEX registration completed.";
        Text(title, (240 - _font.Measure(title)) / 2, 0, 240);
        Text($"No{entry.Number:000}", 96, 25, 36);
        Text(entry.Name, 132, 25, 104);
        Text(entry.Category + " Pokémon", 100, 41, 136);
        Text("HT", 96, 57, 33);
        Text(entry.Height, 129, 57, 70);
        Text("WT", 96, 73, 33);
        Text(entry.Weight, 129, 73, 70);
        _font.Draw(this, entry.Description, (240 - _font.Measure(entry.Description)) / 2, 95);
    }

    private void DrawCaughtSprite008(Texture2D? sprite,int x,int y)
    {
        if(DexFrame008 is {} frame){x=frame.X;y=frame.Y;}
        if (sprite is null) return;
        base.DrawTexture(PaletteTexture005(sprite,true),new Vector2(x,y)-sprite.GetSize()/2);
    }

    private void DrawCaptureBall006()
    {
        if (CaptureFrame006 is not {} frame || Visual003?.Event?.Capture006 is not {} clip) return;
        var center = new Vector2(frame.BallX, frame.BallY);
        _geometry.Add(new { kind = "captureBall101", frame.Phase, frame.BallX, frame.BallY,
            frame.BallFrame, frame.Rotation, frame.BallAlpha });
        var name = clip.Capture.Ball switch
        {
            ItemId.PokeBall => "poke",
            ItemId.GreatBall => "great",
            ItemId.UltraBall => "ultra",
            ItemId.MasterBall => "master",
            ItemId.PremierBall => "premier",
            _ => throw new InvalidDataException("Unknown capture ball.")
        };
        float shade = (16 - frame.Darken) / 16f;
        if (frame.BallAlpha > 0)
            DrawCaptureBallSprite006(name, center, frame.BallFrame, frame.Rotation,
                new Color(shade, shade, shade, frame.BallAlpha / 256f));
        if (frame.StarAge is >= 0 and < 24 && (frame.StarAge & 1) == 0)
        {
            foreach (var star in new[] { (X: 10, Y: 2, Arc: -3), (X: 15, Y: 0, Arc: -4), (X: -10, Y: 2, Arc: -4) })
            {
                int t = frame.StarAge + 1;
                DrawCaptureParticle006(center + new Vector2(star.X * t / 24,
                    star.Y * t / 24 + CaptureVisual006.Sin(t * (32768 / 24) >> 8, star.Arc)), 3);
            }
        }
        if (frame.ParticleAge >= 0) DrawCaptureOpenParticles006(center - new Vector2(0, 5), clip.Capture.Ball, frame.ParticleAge);
    }

    private void DrawCaptureBallSprite006(string name, Vector2 center, int frame, int rotation, Color tint)
    {
        DrawSetTransform(center, rotation * Mathf.Tau / 256f);
        DrawTextureRectRegion(CaptureTexture006(name), new(-8,-8,16,16), new(frame*16,0,16,16), tint);
        DrawSetTransform(Vector2.Zero);
    }

    private void DrawCaptureParticle006(Vector2 center, int frame, bool flip = false)
    {
        var texture = CaptureTexture006("particles");
        int columns = texture.GetWidth() / 8;
        DrawTextureRectRegion(texture, new(center.X - 4, center.Y - 4, flip ? -8 : 8, 8),
            new(frame % columns * 8, frame / columns * 8, 8, 8));
    }

    private static readonly int[] CaptureParticleCycle006 = [0, 1, 2, 0, 2, 1];

    private void DrawCaptureOpenParticles006(Vector2 center, ItemId ball, int age)
    {
        if (ball == ItemId.PremierBall)
        {
            int tick = age - 1;
            if (tick is < 0 or >= 51) return;
            for (int i = 0; i < 8; i++)
            {
                int angle = i * 32 + tick * 10;
                int yRadius = CaptureVisual006.Sin(angle & 63, tick);
                DrawCaptureParticle006(center + new Vector2(CaptureVisual006.Sin(angle, tick),
                    CaptureVisual006.Sin(angle + 64, yRadius)), 6 + (tick / 4 & 1));
            }
            return;
        }
        if (ball == ItemId.PokeBall)
        {
            for (int i = 0; i < 16; i++)
            {
                int tick = age - i - 1;
                if (tick is < 0 or >= 25) continue;
                int angle = i % 8 * 32, radius = tick * 2;
                DrawCaptureParticle006(center + new Vector2(CaptureVisual006.Sin(angle, radius),
                    CaptureVisual006.Sin(angle + 64, radius)), CaptureParticleCycle006[tick % 6], tick % 6 == 3);
            }
            return;
        }
        for (int wave = 0; wave < (ball is ItemId.GreatBall or ItemId.MasterBall ? 2 : 1); wave++)
        {
            int tick = age - 1 - (ball == ItemId.GreatBall ? wave * 9 : 0);
            if (tick is < 0 or >= 51) continue;
            int step = ball == ItemId.UltraBall ? 5 : 8;
            int horizontal = ball == ItemId.MasterBall && wave == 1 || ball == ItemId.UltraBall ? 1 : 2;
            int vertical = ball == ItemId.MasterBall && wave == 0 || ball == ItemId.UltraBall ? 1 : 2;
            for (int i = 0; i < (ball == ItemId.UltraBall ? 10 : 8); i++)
            {
                int angle = i * (ball == ItemId.UltraBall ? 25 : 32) + tick * step;
                DrawCaptureParticle006(center + new Vector2(CaptureVisual006.Sin(angle, tick * horizontal),
                    CaptureVisual006.Sin(angle + 64, tick * vertical)),
                    ball == ItemId.MasterBall ? 3 : ball == ItemId.UltraBall ? 7 : CaptureParticleCycle006[tick % 6]);
            }
        }
    }
}
