using Emerald.Application;
using Emerald.Core;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private SourceActorCatalog? _surfActors002;
    private Sprite2D? _surfBlob002;
    private Sprite2D? _surfBannerLeft002, _surfBannerRight002, _surfMon002;
    private string? _surfCryOwner002;
    private int _surfBlobGender002 = -1;
    private long _surfBobStart002 = -1;
    private Dictionary<int, DexCry002>? _surfCries002;
    private readonly Dictionary<string, Texture2D> _surfMonTextures002 = [];

    private bool PresentSurf002(TraversalSnapshot world, Facing facing, bool walking)
    {
        var effect = _session.SurfEffect002;
        bool mounting = world.Phase == "SurfMount";
        bool dismounting = world.Phase == "SurfDismount";
        bool onWater = _session.IsSurfing002 || mounting || dismounting;
        PresentSurfBanner002(effect);
        if (effect is null && !onWater)
        {
            _surfBlob002?.Hide();
            _surfBobStart002 = -1;
            return false;
        }

        _surfActors002 ??= new(Godot.FileAccess.GetFileAsString("res://ActorsSurf002/catalog.json"));
        string avatar = _session.PlayerGender == 0 ? "BRENDAN" : "MAY";
        string graphics = $"OBJ_EVENT_GFX_{avatar}_{(onWater ? "SURFING" : "FIELD_MOVE")}";
        var definition = _surfActors002.Find(graphics) ?? throw new InvalidDataException("Original Surf actor missing.");
        if (_campaignActorDefinitions[_avatar].GraphicsId != graphics) BindCampaignActor(_avatar, definition);
        string direction = facing switch
        {
            Facing.Down => "SOUTH",
            Facing.Up => "NORTH",
            Facing.Left => "WEST",
            Facing.Right => "EAST",
            _ => throw new ArgumentOutOfRangeException(nameof(facing))
        };
        string animation;
        int elapsed;
        if (!onWater)
        {
            animation = "ANIM_FIELD_MOVE";
            elapsed = effect!.Phase == "FieldPose" ? effect.Elapsed : 23;
        }
        else if (mounting || dismounting)
        {
            animation = "ANIM_GET_ON_OFF_POKEMON_" + direction;
            elapsed = world.DurationTicks - world.RemainingTicks;
        }
        else
        {
            animation = (walking ? "ANIM_STD_GO_FAST_" : "ANIM_STD_FACE_") + direction;
            elapsed = _campaignActorClocks[_avatar].Sample(world.Tick, facing, walking);
        }
        var frame = SourceActorCatalog.PoseAnimation(definition, animation, elapsed);
        _avatar.RegionRect = new(frame.Frame * definition.Width, 0, definition.Width, definition.Height);
        _avatar.FlipH = frame.FlipH;
        if (onWater) PresentSurfBlob002(world, facing, mounting, dismounting);
        else _surfBlob002?.Hide();
        return true;
    }

    private void PresentSurfBlob002(TraversalSnapshot world, Facing facing, bool mounting, bool dismounting)
    {
        if (_surfBlob002 is null)
        {
            _surfBlob002 = new Sprite2D { RegionEnabled = true, TextureFilter = TextureFilterEnum.Nearest };
            _actorLayer.AddChild(_surfBlob002);
        }
        if (_surfBlobGender002 != _session.PlayerGender)
        {
            _surfBlobGender002 = _session.PlayerGender;
            _surfBlob002.Texture = GD.Load<Texture2D>(
                $"res://EffectsSurf002/surf-blob-{(_surfBlobGender002 == 0 ? "brendan" : "may")}.png")
                ?? throw new InvalidDataException("Original Surf mount missing.");
        }
        int frame = facing == Facing.Down ? 0 : facing == Facing.Up ? 1 : 2;
        _surfBlob002.RegionRect = new(frame * 32, 0, 32, 32);
        _surfBlob002.FlipH = facing == Facing.Right;
        var from = world.From;
        var to = world.To;
        var anchor = mounting ? Pixel(new(to.Map, to.X, to.Y)) :
            dismounting ? Pixel(new(from.Map, from.X, from.Y)) : _avatar.Position;
        int bob = 0;
        if (!mounting)
        {
            if (_surfBobStart002 < 0) _surfBobStart002 = world.Tick;
            int cycle = (int)((world.Tick - _surfBobStart002) % 32);
            var cell = dismounting ? world.From : world.To;
            int interval =
                _session.EffectiveCell(cell.X + 1, cell.Y)?.Elevation == 3 ||
                _session.EffectiveCell(cell.X - 1, cell.Y)?.Elevation == 3 ||
                _session.EffectiveCell(cell.X, cell.Y + 1)?.Elevation == 3 ||
                _session.EffectiveCell(cell.X, cell.Y - 1)?.Elevation == 3 ? 8 : 4;
            bob = cycle < 16 ? -(cycle / interval) : -16 / interval + (cycle - 16) / interval;
        }
        if (!mounting && !dismounting) _avatar.Position += new Vector2(0, bob);
        _surfBlob002.Position = anchor;
        _surfBlob002.Offset = new(0, -8 + bob);
        _surfBlob002.ZIndex = _avatar.ZIndex - 1;
        _surfBlob002.Visible = _avatar.Visible;
    }

    private void PresentSurfBanner002(SurfFieldEffectSnapshot002? effect)
    {
        if (effect is null || effect.BannerX >= 240 || effect.Phase == "BannerRestore")
        {
            _surfBannerLeft002?.Hide();
            _surfBannerRight002?.Hide();
            _surfMon002?.Hide();
            if (effect is null) _surfCryOwner002 = null;
            return;
        }
        if (_surfBannerLeft002 is null)
        {
            var layer = new CanvasLayer { Layer = 94 };
            _viewport.AddChild(layer);
            var streaks = GD.Load<Texture2D>("res://EffectsSurf002/field-move-streaks.png")
                ?? throw new InvalidDataException("Original outdoor field-move background missing.");
            _surfBannerLeft002 = new Sprite2D { Texture = streaks, RegionEnabled = true, Centered = false, TextureFilter = TextureFilterEnum.Nearest };
            _surfBannerRight002 = new Sprite2D { Texture = streaks, RegionEnabled = true, Centered = false, TextureFilter = TextureFilterEnum.Nearest };
            _surfMon002 = new Sprite2D { TextureFilter = TextureFilterEnum.Nearest };
            layer.AddChild(_surfBannerLeft002);
            layer.AddChild(_surfBannerRight002);
            layer.AddChild(_surfMon002);
        }
        int width = 240 - effect.BannerX;
        int height = effect.BannerBottom - effect.BannerTop;
        int sourceX = (effect.BannerX + effect.StreakOffset) & 255;
        int sourceY = effect.BannerTop - 40;
        int left = Math.Min(width, 256 - sourceX);
        _surfBannerLeft002.RegionRect = new(sourceX, sourceY, left, height);
        _surfBannerLeft002.Position = new(effect.BannerX, effect.BannerTop);
        _surfBannerLeft002.Show();
        _surfBannerRight002!.RegionRect = new(0, sourceY, width - left, height);
        _surfBannerRight002.Position = new(effect.BannerX + left, effect.BannerTop);
        _surfBannerRight002.Visible = width > left;
        _surfMon002!.Visible = effect.MonVisible;
        if (!effect.MonVisible) return;
        if (!PokedexCatalog002.Original.TrySpecies(effect.Species, out var species))
            throw new InvalidDataException("Surf Pokémon has no source presentation identity.");
        int national = species.NationalNumber;
        string resource=effect.Shiny002==true
            ? SourceBattleAppearance002.ShinyResource(effect.Species,false,effect.Gender002)
            : effect.Gender002==BattleDisplayGender001.Female&&SourceBattleSpecies002.Find(effect.Species)?.FemaleFrontResource is {} female
                ? female : $"res://PokedexOriginal002/species/{national}.png";
        if (!_surfMonTextures002.TryGetValue(resource, out var texture))
        {
            texture = GD.Load<Texture2D>(resource)
                ?? throw new InvalidDataException("Original Surf Pokémon sprite missing.");
            _surfMonTextures002.Add(resource, texture);
        }
        _surfMon002.Texture = texture;
        _surfMon002.Position = new(effect.MonX, 80);
        if (effect.Phase == "MonHold" && _surfCryOwner002 != effect.Owner)
        {
            _surfCryOwner002 = effect.Owner;
            _surfCries002 ??= ReadPokedexCryManifest002();
            _cries001?.PlaySurf002(effect.Owner, effect.Species, national, _surfCries002[national].Rate,
                _productOptions ?? new());
        }
    }
}
