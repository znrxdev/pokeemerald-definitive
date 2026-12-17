using Emerald.Application;
using Emerald.Core;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private SourceActorCatalog? _surfActors;
    private Sprite2D? _surfBlob;
    private Sprite2D? _surfBannerLeft, _surfBannerRight, _surfMon;
    private string? _surfCryOwner;
    private int _surfBlobGender = -1;
    private long _surfBobStart = -1;
    private Dictionary<int, DexCry>? _surfCries;
    private readonly Dictionary<string, Texture2D> _surfMonTextures = [];

    private bool PresentSurf(TraversalSnapshot world, Facing facing, bool walking)
    {
        var effect = _session.SurfEffect;
        bool mounting = world.Phase == "SurfMount";
        bool dismounting = world.Phase == "SurfDismount";
        bool onWater = _session.IsSurfing || mounting || dismounting;
        PresentSurfBanner(effect);
        if (effect is null && !onWater)
        {
            _surfBlob?.Hide();
            _surfBobStart = -1;
            return false;
        }

        _surfActors ??= new(Godot.FileAccess.GetFileAsString("res://ActorsSurf002/catalog.json"));
        string avatar = _session.PlayerGender == 0 ? "BRENDAN" : "MAY";
        string graphics = $"OBJ_EVENT_GFX_{avatar}_{(onWater ? "SURFING" : "FIELD_MOVE")}";
        var definition = _surfActors.Find(graphics) ?? throw new InvalidDataException("Original Surf actor missing.");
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
        if (onWater) PresentSurfBlob(world, facing, mounting, dismounting);
        else _surfBlob?.Hide();
        return true;
    }

    private void PresentSurfBlob(TraversalSnapshot world, Facing facing, bool mounting, bool dismounting)
    {
        if (_surfBlob is null)
        {
            _surfBlob = new Sprite2D { RegionEnabled = true, TextureFilter = TextureFilterEnum.Nearest };
            _actorLayer.AddChild(_surfBlob);
        }
        if (_surfBlobGender != _session.PlayerGender)
        {
            _surfBlobGender = _session.PlayerGender;
            _surfBlob.Texture = GD.Load<Texture2D>(
                $"res://EffectsSurf002/surf-blob-{(_surfBlobGender == 0 ? "brendan" : "may")}.png")
                ?? throw new InvalidDataException("Original Surf mount missing.");
        }
        int frame = facing == Facing.Down ? 0 : facing == Facing.Up ? 1 : 2;
        _surfBlob.RegionRect = new(frame * 32, 0, 32, 32);
        _surfBlob.FlipH = facing == Facing.Right;
        var from = world.From;
        var to = world.To;
        var anchor = mounting ? Pixel(new(to.Map, to.X, to.Y)) :
            dismounting ? Pixel(new(from.Map, from.X, from.Y)) : _avatar.Position;
        int bob = 0;
        if (!mounting)
        {
            if (_surfBobStart < 0) _surfBobStart = world.Tick;
            int cycle = (int)((world.Tick - _surfBobStart) % 32);
            var cell = dismounting ? world.From : world.To;
            int interval =
                _session.EffectiveCell(cell.X + 1, cell.Y)?.Elevation == 3 ||
                _session.EffectiveCell(cell.X - 1, cell.Y)?.Elevation == 3 ||
                _session.EffectiveCell(cell.X, cell.Y + 1)?.Elevation == 3 ||
                _session.EffectiveCell(cell.X, cell.Y - 1)?.Elevation == 3 ? 8 : 4;
            bob = cycle < 16 ? -(cycle / interval) : -16 / interval + (cycle - 16) / interval;
        }
        if (!mounting && !dismounting) _avatar.Position += new Vector2(0, bob);
        _surfBlob.Position = anchor;
        _surfBlob.Offset = new(0, -8 + bob);
        _surfBlob.ZIndex = _avatar.ZIndex - 1;
        _surfBlob.Visible = _avatar.Visible;
    }

    private void PresentSurfBanner(SurfFieldEffectSnapshot? effect)
    {
        if (effect is null || effect.BannerX >= 240 || effect.Phase == "BannerRestore")
        {
            _surfBannerLeft?.Hide();
            _surfBannerRight?.Hide();
            _surfMon?.Hide();
            if (effect is null) _surfCryOwner = null;
            return;
        }
        if (_surfBannerLeft is null)
        {
            var layer = new CanvasLayer { Layer = 94 };
            _viewport.AddChild(layer);
            var streaks = GD.Load<Texture2D>("res://EffectsSurf002/field-move-streaks.png")
                ?? throw new InvalidDataException("Original outdoor field-move background missing.");
            _surfBannerLeft = new Sprite2D { Texture = streaks, RegionEnabled = true, Centered = false, TextureFilter = TextureFilterEnum.Nearest };
            _surfBannerRight = new Sprite2D { Texture = streaks, RegionEnabled = true, Centered = false, TextureFilter = TextureFilterEnum.Nearest };
            _surfMon = new Sprite2D { TextureFilter = TextureFilterEnum.Nearest };
            layer.AddChild(_surfBannerLeft);
            layer.AddChild(_surfBannerRight);
            layer.AddChild(_surfMon);
        }
        int width = 240 - effect.BannerX;
        int height = effect.BannerBottom - effect.BannerTop;
        int sourceX = (effect.BannerX + effect.StreakOffset) & 255;
        int sourceY = effect.BannerTop - 40;
        int left = Math.Min(width, 256 - sourceX);
        _surfBannerLeft.RegionRect = new(sourceX, sourceY, left, height);
        _surfBannerLeft.Position = new(effect.BannerX, effect.BannerTop);
        _surfBannerLeft.Show();
        _surfBannerRight!.RegionRect = new(0, sourceY, width - left, height);
        _surfBannerRight.Position = new(effect.BannerX + left, effect.BannerTop);
        _surfBannerRight.Visible = width > left;
        _surfMon!.Visible = effect.MonVisible;
        if (!effect.MonVisible) return;
        if (!PokedexCatalog.Original.TrySpecies(effect.Species, out var species))
            throw new InvalidDataException("Surf Pokémon has no source presentation identity.");
        int national = species.NationalNumber;
        string resource=effect.Shiny==true
            ? SourceBattleAppearance.ShinyResource(effect.Species,false,effect.Gender)
            : effect.Gender==BattleDisplayGender.Female&&SourceBattleSpecies.Find(effect.Species)?.FemaleFrontResource is {} female
                ? female : $"res://PokedexOriginal002/species/{national}.png";
        if (!_surfMonTextures.TryGetValue(resource, out var texture))
        {
            texture = GD.Load<Texture2D>(resource)
                ?? throw new InvalidDataException("Original Surf Pokémon sprite missing.");
            _surfMonTextures.Add(resource, texture);
        }
        _surfMon.Texture = texture;
        _surfMon.Position = new(effect.MonX, 80);
        if (effect.Phase == "MonHold" && _surfCryOwner != effect.Owner)
        {
            _surfCryOwner = effect.Owner;
            _surfCries ??= ReadPokedexCryManifest();
            _cries?.PlaySurf(effect.Owner, effect.Species, national, _surfCries[national].Rate,
                _productOptions ?? new());
        }
    }
}
