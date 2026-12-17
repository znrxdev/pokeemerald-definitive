using System.Text.Json;
using Emerald.Application;
using Emerald.Core;
using Godot;

public partial class BattleOverlay
{
    private const string CaptureRoot = "res://CaptureOriginal006/";
    private Dictionary<string, DexEntry>? _captureDex;
    private NativeWindow? _captureWindow;
    public int CaptureWindowFrame { get; set; }
    private sealed record DexEntry(int Number, string Name, string Category,
        string Description, string Height, string Weight);

    private CaptureVisualFrame? CaptureFrame => Visual?.Event?.CaptureAnimation is {} clip
        ? clip.Frames[Visual.Tick] : null;

    private Texture2D CaptureTexture(string name) => Artwork(CaptureRoot, name);

    private void DrawCaptureChoice(int selection)
    {
        (_captureWindow ??= new()).Draw(this, new(192, 64, 48, 48), CaptureWindowFrame);
        Text("YES", 208, 73, 24);
        Text("NO", 208, 89, 24);
        Cursor(201, 72 + selection * 16);
    }

    private void DrawCaptureDex(SpeciesId species)
    {
        _captureDex ??= JsonSerializer.Deserialize<Dictionary<string, DexEntry>>(
            Godot.FileAccess.GetFileAsString(CaptureRoot + "dex.json"))!;
        string name = SourceBattleSpecies.ArtKey(species);
        var entry = _captureDex[name];
        DrawTexture(CaptureTexture((Engine.GetPhysicsFrames() & 16) == 0 ? "dex-alt" : "dex"), Vector2.Zero);
        bool shiny = _snapshot?.OpponentShiny == true;
        var portrait = shiny ? SpeciesPortraitTexture.Find(species, _snapshot?.OpponentGender, true)
            : SpeciesPortraitTexture.TryLoad($"res://PokedexOriginal002/species/{entry.Number}.png");
        DrawCaughtSprite(portrait,48,56);
        DrawTexture(CaptureTexture("footprint-" + name), new(200, 64));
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

    private void DrawCaughtSprite(Texture2D? sprite,int x,int y)
    {
        if(DexFrame is {} frame){x=frame.X;y=frame.Y;}
        if (sprite is null) return;
        base.DrawTexture(PaletteTexture(sprite,true),new Vector2(x,y)-sprite.GetSize()/2);
    }

    private void DrawCaptureBall()
    {
        if (CaptureFrame is not {} frame || Visual?.Event?.CaptureAnimation is not {} clip) return;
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
            DrawCaptureBallSprite(name, center, frame.BallFrame, frame.Rotation,
                new Color(shade, shade, shade, frame.BallAlpha / 256f));
        if (frame.StarAge is >= 0 and < 24 && (frame.StarAge & 1) == 0)
        {
            foreach (var star in new[] { (X: 10, Y: 2, Arc: -3), (X: 15, Y: 0, Arc: -4), (X: -10, Y: 2, Arc: -4) })
            {
                int t = frame.StarAge + 1;
                DrawCaptureParticle(center + new Vector2(star.X * t / 24,
                    star.Y * t / 24 + CaptureVisual.Sin(t * (32768 / 24) >> 8, star.Arc)), 3);
            }
        }
        if (frame.ParticleAge >= 0) DrawCaptureOpenParticles(center - new Vector2(0, 5), clip.Capture.Ball, frame.ParticleAge);
    }

    private void DrawCaptureBallSprite(string name, Vector2 center, int frame, int rotation, Color tint)
    {
        DrawSetTransform(center, rotation * Mathf.Tau / 256f);
        DrawTextureRectRegion(CaptureTexture(name), new(-8,-8,16,16), new(frame*16,0,16,16), tint);
        DrawSetTransform(Vector2.Zero);
    }

    private void DrawCaptureParticle(Vector2 center, int frame, bool flip = false)
    {
        var texture = CaptureTexture("particles");
        int columns = texture.GetWidth() / 8;
        DrawTextureRectRegion(texture, new(center.X - 4, center.Y - 4, flip ? -8 : 8, 8),
            new(frame % columns * 8, frame / columns * 8, 8, 8));
    }

    private static readonly int[] CaptureParticleCycle = [0, 1, 2, 0, 2, 1];

    private void DrawCaptureOpenParticles(Vector2 center, ItemId ball, int age)
    {
        if (ball == ItemId.PremierBall)
        {
            int tick = age - 1;
            if (tick is < 0 or >= 51) return;
            for (int i = 0; i < 8; i++)
            {
                int angle = i * 32 + tick * 10;
                int yRadius = CaptureVisual.Sin(angle & 63, tick);
                DrawCaptureParticle(center + new Vector2(CaptureVisual.Sin(angle, tick),
                    CaptureVisual.Sin(angle + 64, yRadius)), 6 + (tick / 4 & 1));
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
                DrawCaptureParticle(center + new Vector2(CaptureVisual.Sin(angle, radius),
                    CaptureVisual.Sin(angle + 64, radius)), CaptureParticleCycle[tick % 6], tick % 6 == 3);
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
                DrawCaptureParticle(center + new Vector2(CaptureVisual.Sin(angle, tick * horizontal),
                    CaptureVisual.Sin(angle + 64, tick * vertical)),
                    ball == ItemId.MasterBall ? 3 : ball == ItemId.UltraBall ? 7 : CaptureParticleCycle[tick % 6]);
            }
        }
    }
}
