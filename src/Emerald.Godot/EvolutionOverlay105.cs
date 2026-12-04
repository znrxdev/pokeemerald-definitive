using Emerald.Application;
using Emerald.Core;
using Godot;
using System.Text.Json;

/// <summary>Original evolution scene pixels driven by Application's source clock.</summary>
public partial class EvolutionOverlay105 : Control, INativePaletteCanvas005
{
    private const string Root = "res://EvolutionOriginal105/";
    private EvolutionScene105? _scene;
    private readonly Dictionary<string, Image> _images = [];
    private readonly Dictionary<string, Texture2D> _frames = [];
    private SourceMenuArt001 _art = null!;
    private Texture2D _plain = null!, _message = null!, _sparkle = null!, _arrow = null!;
    private CampaignServicesOverlay001 _summary = null!;
    private ImageTexture? _background;
    private byte[] _inner = [], _outer = [];
    private int[][][] _palettes = [];
    private int[][] _introPalette = [];
    private string? _backgroundKey;
    public IReadOnlyList<object> Geometry => _geometry;
    private readonly List<object> _geometry = [];
    private readonly NativePaletteCache008 _palette = new();
    private int _globalBlack;

    public Texture2D PaletteTexture005(Texture2D texture, bool sprite = false) =>
        _palette.Texture(texture, _globalBlack);
    public Color PaletteColor005(Color color, bool sprite = false) =>
        NativePaletteCache008.Color(color, _globalBlack);
    private new void DrawTexture(Texture2D texture, Vector2 position, Color? modulate = null) =>
        base.DrawTexture(PaletteTexture005(texture), position, modulate);
    private new void DrawTextureRectRegion(Texture2D texture, Rect2 destination, Rect2 source,
        Color? modulate = null, bool transpose = false, bool clipUv = true) =>
        base.DrawTextureRectRegion(PaletteTexture005(texture), destination, source, modulate, transpose, clipUv);

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.Nearest;
        Size = new(240, 160);
        _art = new();
        _plain = GD.Load<Texture2D>(Root + "plain-background.png");
        _message = GD.Load<Texture2D>("res://BattleOriginal008/message-frame.png");
        _sparkle = GD.Load<Texture2D>(Root + "sparkle.png");
        _arrow = GD.Load<Texture2D>("res://BattleOriginal008/continue-arrow008.png");
        using var inner = GD.Load<Texture2D>(Root + "bg-inner-indices.png").GetImage();
        using var outer = GD.Load<Texture2D>(Root + "bg-outer-indices.png").GetImage();
        inner.Convert(Image.Format.Rgba8);
        outer.Convert(Image.Format.Rgba8);
        _inner = inner.GetData();
        _outer = outer.GetData();
        using var palette = JsonDocument.Parse(Godot.FileAccess.GetFileAsString(Root + "palette.json"));
        _palettes = palette.RootElement.GetProperty("StageColors").Deserialize<int[][][]>()!;
        _introPalette = palette.RootElement.GetProperty("IntroColors").Deserialize<int[][]>()!;
        _summary = new();
        AddChild(_summary);
        Present(null);
    }

    public void Present(EvolutionScene105? scene)
    {
        if (!ReferenceEquals(_scene, scene))
        {
            foreach (var frame in _frames.Values) frame.Dispose();
            _frames.Clear();
            _backgroundKey = null;
        }
        _scene = scene;
        Visible = scene is not null;
        _summary?.Present(scene?.MoveSummary, null);
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_scene is not { } scene) return;
        _geometry.Clear();
        _globalBlack = scene.Phase is EvolutionPhase105.FadeIn or EvolutionPhase105.FadeOut
            ? SourceEvolutionPresentation105.FadeCoefficientAt(scene.PhaseTick, 0,
                scene.Phase == EvolutionPhase105.FadeIn ? 16 : 0,
                scene.Phase == EvolutionPhase105.FadeIn ? 0 : 16) : 0;
        DrawTexture(_plain, Vector2.Zero);
        var graphics = scene.Graphics;
        if (graphics is { } frame)
        {
            if (frame.Background.Visible)
            {
                DrawRect(new(0, 0, 240, 112), Colors.Black);
                DrawMovingBackground(frame.Background);
            }
            else
            {
                if (frame.PlainWhiteCoefficient > 0)
                    DrawTexture(_palette.Texture(_plain, frame.PlainWhiteCoefficient, 31), Vector2.Zero);
                if (frame.PlainBlackCoefficient > 0)
                    DrawTexture(_palette.Texture(_plain, frame.PlainBlackCoefficient), Vector2.Zero);
            }
            if (scene.Phase is EvolutionPhase105.Transformation)
            {
                DrawCreature(scene.AfterArt, scene.Proposal.After, frame.Post);
                DrawCreature(scene.BeforeArt, scene.Proposal.Before, frame.Pre);
                foreach (var particle in frame.Particles.OrderByDescending(value => value.Subpriority)
                             .ThenByDescending(value => value.Ordinal))
                {
                    var texture = Sprite(_sparkle, 8, 8, particle.MatrixCoefficient, 0, 0,
                        particle.MatrixCoefficient, frame.ParticleWhiteCoefficient);
                    DrawTexture(texture, new(particle.X - 4, particle.Y - 4));
                    _geometry.Add(new { Kind = "sparkle", Family = particle.Kind, particle.Ordinal,
                        particle.X, particle.Y, particle.MatrixCoefficient });
                }
            }
            else DrawCurrentFront(scene);
        }
        else
        {
            if (scene.Phase == EvolutionPhase105.BackdropFade)
            {
                int black = SourceEvolutionPresentation105.FadeCoefficientAt(scene.PhaseTick, 4, 0, 16);
                DrawTexture(_palette.Texture(_plain, black), Vector2.Zero);
            }
            DrawCurrentFront(scene);
        }

        DrawTexture(_message, new(0, 112));
        string text = Wrap(scene.Text);
        _art.Text(this, text, 12, 117, "normal", new("f8f8f8"), new("406068"), new(8, 116, 224, 40));
        if (scene.WaitingForConfirmation)
        {
            string line = text.Split('\n').Last();
            int x = Math.Min(224, 12 + _art.Measure(line));
            int y = text.Contains('\n') ? 133 : 117;
            DrawTextureRectRegion(_arrow, new(x, y, 8, 16),
                new(0, BattleMessagePrompt008.ArrowOffset(scene.PhaseTick), 8, 16));
        }
        if (scene.Phase == EvolutionPhase105.YesNo)
        {
            _art.Window(this, new(184, 80, 48, 32), 0);
            _art.Text(this, "YES\nNO", 194, 80, "normal", new("606060"), new("d8d8d8"));
            _art.Selector(this, 184, scene.Yes ? 80 : 96, new("606060"), new("d8d8d8"));
        }
    }

    private void DrawMovingBackground(SourceEvolutionPresentation105.BackgroundFrame frame)
    {
        string key = $"{frame.PaletteRow}/{frame.InnerX}/{frame.InnerY}/{frame.OuterX}/{frame.OuterY}/{frame.WhiteCoefficient}";
        if (_backgroundKey != key)
        {
            var palette = frame.PaletteRow < 0 ? _introPalette : _palettes[frame.PaletteRow];
            var pixels = new byte[240 * 112 * 4];
            for (int y = 0; y < 112; y++)
            for (int x = 0; x < 240; x++)
            {
                int a = _inner[(((y + frame.InnerY) & 255) * 256 + ((x + frame.InnerX) & 255)) * 4];
                int b = _outer[(((y + frame.OuterY) & 255) * 256 + ((x + frame.OuterX) & 255)) * 4];
                if (a == 0 && b == 0) continue;
                int offset = (y * 240 + x) * 4;
                for (int channel = 0; channel < 3; channel++)
                {
                    int first = palette[a][channel];
                    int second = palette[b][channel];
                    first += (31 - first) * frame.WhiteCoefficient >> 4;
                    second += (31 - second) * frame.WhiteCoefficient >> 4;
                    int c = a == 0 ? second : b == 0 ? first : (first * 8 + second * 8) >> 4;
                    pixels[offset + channel] = Expand(c);
                }
                pixels[offset + 3] = 255;
            }
            using var image = Image.CreateFromData(240, 112, false, Image.Format.Rgba8, pixels);
            if (_background is null) _background = ImageTexture.CreateFromImage(image);
            else _background.Update(image);
            _backgroundKey = key;
        }
        DrawTexture(_background!, Vector2.Zero);
        _geometry.Add(new { Kind = "background", frame.PaletteRow, frame.InnerX, frame.InnerY,
            frame.OuterX, frame.OuterY, frame.WhiteCoefficient });
    }

    private void DrawCreature(EvolutionSpeciesArt105? art, PartyPokemon member,
        SourceEvolutionPresentation105.CreatureFrame frame)
    {
        if (!frame.Visible || FrontTexture(art, member, false) is not { } texture) return;
        DrawTexture(Sprite(texture, 64, 64, frame.PA, 0, 0, frame.PD, frame.WhiteCoefficient), new(88, 32));
        _geometry.Add(new { Kind = "creature", Species = (ushort)member.Pokemon.Species,
            frame.X, frame.Y, frame.PA, frame.PD, frame.WhiteCoefficient });
    }

    private void DrawCurrentFront(EvolutionScene105 scene)
    {
        bool after = scene.AfterVisible;
        var member = after ? scene.Proposal.After : scene.Proposal.Before;
        var art = after ? scene.AfterArt : scene.BeforeArt;
        int age = scene.Phase is EvolutionPhase105.BeforeAnimation or EvolutionPhase105.AfterAnimation
            ? scene.PhaseTick : -1;
        int trackAge = age - 1, graphic = 0;
        foreach (var step in art?.FrontAnimFrames ?? [])
        {
            if (trackAge < 0) break;
            if (trackAge < step.Duration) { graphic = step.Frame; break; }
            trackAge -= step.Duration;
        }
        if (FrontTexture(art, member, graphic == 1) is not { } texture) return;
        if (art is null)
        {
            DrawTexture(texture, new(88, 32));
            _geometry.Add(new { Kind = "front-portrait", Species = (ushort)member.Pokemon.Species, texture.ResourcePath });
            return;
        }
        var motion = new SourceEntryMotion002(member.Pokemon.Species, false, member.Personality, age >= 0);
        if (motion.AffineAt(age) is { } affine)
            DrawTexture(Sprite(texture, 64, 128, affine.PA, affine.PB, affine.PC, affine.PD, 0),
                new(56 + affine.X, affine.Y));
        else
        {
            var offset = motion.At(age);
            DrawTexture(texture, new(88 + offset.X, 32 + offset.Y));
        }
        _geometry.Add(new { Kind = "front-animation", Species = (ushort)member.Pokemon.Species, age, graphic });
    }

    private static Texture2D? FrontTexture(EvolutionSpeciesArt105? art, PartyPokemon member, bool second)
    {
        bool shiny = PokemonAppearanceRules002.IsShiny(member) == true;
        var species = member.Pokemon.Species;
        var gender = BattleCardData001.Gender(member.Personality, SpeciesCatalog.Get(species).GenderRatio);
        string? resource = null;
        if (art is not null)
        {
            resource = second ? shiny ? art.ShinyFrontSecondResource : art.FrontSecondResource
                : shiny ? art.ShinyFrontResource : art.FrontResource;
            if (gender == BattleDisplayGender001.Female && art.FemaleFrontResource is not null)
                resource = second ? shiny ? art.ShinyFemaleFrontSecondResource : art.FemaleFrontSecondResource
                    : shiny ? art.ShinyFemaleFrontResource : art.FemaleFrontResource;
        }
        return SpeciesPortraitTexture.TryLoad(resource) ?? SpeciesPortraitTexture.Find(species, gender, shiny);
    }

    private Texture2D Sprite(Texture2D original, int sourceSize, int canvasSize,
        int pa, int pb, int pc, int pd, int white)
    {
        string key = $"{original.GetInstanceId()}/{canvasSize}/{pa}/{pb}/{pc}/{pd}/{white}";
        if (_frames.TryGetValue(key, out var frame)) return frame;
        string resource = original.ResourcePath;
        if (!_images.TryGetValue(resource, out var image))
        {
            image = original.GetImage();
            image.Convert(Image.Format.Rgba8);
            _images.Add(resource, image);
        }
        using var sample = NativeObjAffineSampler002.Raster(image, sourceSize, sourceSize, canvasSize, canvasSize, pa, pb, pc, pd);
        if (white != 0)
            for (int y = 0; y < canvasSize; y++)
            for (int x = 0; x < canvasSize; x++)
            {
                var c = sample.GetPixel(x, y);
                if (c.A == 0) continue;
                float Channel(float value)
                {
                    int rgb5 = (int)Math.Round(value * 255) >> 3;
                    return Expand(rgb5 + ((31 - rgb5) * white >> 4)) / 255f;
                }
                sample.SetPixel(x, y, new(Channel(c.R), Channel(c.G), Channel(c.B), c.A));
            }
        _frames.Add(key, frame = ImageTexture.CreateFromImage(sample));
        return frame;
    }

    private string Wrap(string text)
    {
        var lines = new List<string>();
        foreach (var paragraph in text.Split('\n'))
        {
            string line = "";
            foreach (string word in paragraph.Split(' '))
            {
                string trial = line.Length == 0 ? word : line + " " + word;
                if (line.Length > 0 && _art.Measure(trial) > 216) { lines.Add(line); line = word; }
                else line = trial;
            }
            lines.Add(line);
        }
        return string.Join('\n', lines.Take(2));
    }
    private static byte Expand(int value) => checked((byte)((value << 3) | (value >> 2)));

    public override void _ExitTree()
    {
        foreach (var texture in _frames.Values) texture.Dispose();
        foreach (var image in _images.Values) image.Dispose();
        _background?.Dispose();
        _palette.Clear();
    }
}
