using Godot;
using Emerald.Application;
using Emerald.Core;

/// <summary>The existing battle view, driven exclusively by Application snapshots.</summary>
public partial class BattleOverlay : Control
{
    private sealed record SpriteSource(Texture2D Texture, BattleRect Ink, string Resource);
    private CampaignBattleSnapshot? _snapshot;
    private SourceBitmapFont _font = null!;
    private Texture2D _background = null!, _hud = null!, _opponentHud = null!, _commands = null!, _hpBar=null!, _expBar=null!, _hpAlternate=null!;
    private SourceMenuArt _healthboxArt=null!;
    private readonly Dictionary<string,Texture2D> _statusTiles=[];
    private readonly Dictionary<CampaignBattleTerrain,Texture2D> _terrainTextures=[];
    private NativeWindow? _battleSelectionWindow;
    private long _messageClock;
    private Texture2D _continueArrow=null!;
    private string? _arrowOwner;
    private readonly Dictionary<(SpeciesId Species, bool Player, bool Female, bool Shiny), SpriteSource> _sprites = [];
    private readonly Dictionary<(SpeciesId Species, bool Player, bool Female, bool Shiny), SpriteSource> _localSprites = [];
    private readonly Dictionary<string, Texture2D> _reactionFrames = [];
    private readonly Dictionary<(string Directory, string Name), Texture2D> _artwork = [];

    private Texture2D Artwork(string directory, string name)
    {
        var key = (directory, name);
        if (_artwork.TryGetValue(key, out var texture)) return texture;

        string resource = $"{directory}{name}.png";
        texture = GD.Load<Texture2D>(resource)
            ?? throw new InvalidDataException($"Missing battle artwork: {resource}");
        _artwork.Add(key, texture);
        return texture;
    }

    public bool ShowSafeAreas { get; set; }
    internal GodotBattleFormCatalog? BattleFormCatalog { get; set; }
    public string MegaSelectKey { get; set; } = "Shift";
    public BattleVisualSample? Visual {get;set;}
    private Texture2D? _worldBefore;
    public Texture2D? WorldBefore
    {
        get => _worldBefore;
        set
        {
            if (ReferenceEquals(_worldBefore, value)) return;
            ClearRipplePlanes();
            _worldBefore = value;
        }
    }
    private readonly List<object> _geometry = [];
    public IReadOnlyList<object> Geometry => _geometry;
    private static Rect2 Rect(BattleRect r) => new(r.X, r.Y, r.Width, r.Height);
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore; TextureFilter = TextureFilterEnum.Nearest; ClipContents = false;
        Size = new(BattleLayout.Width, BattleLayout.Height); _font = new();
        foreach (var (terrain, file) in new[]
        {
            (CampaignBattleTerrain.Grass, "tall_grass"),
            (CampaignBattleTerrain.Pond, "pond_water"),
            (CampaignBattleTerrain.Water, "water")
        })
            _terrainTextures.Add(terrain, GD.Load<Texture2D>($"res://BattleOriginal008/{file}.png")
                ?? throw new InvalidDataException("Missing verified battle terrain " + file));
        _background = _terrainTextures[CampaignBattleTerrain.Grass];
        _hud = GD.Load<Texture2D>("res://BattleOriginal008/healthbox-player.png");
        _opponentHud = GD.Load<Texture2D>("res://BattleOriginal008/healthbox-opponent.png");
        _hpBar = GD.Load<Texture2D>("res://BattleOriginal008/hpbar.png");
        _expBar = GD.Load<Texture2D>("res://BattleOriginal008/expbar-healthbox008.png");
        _continueArrow=GD.Load<Texture2D>("res://BattleOriginal008/continue-arrow008.png");
        _hpAlternate = GD.Load<Texture2D>("res://BattleOriginal008/hpbar_anim.png");
        _healthboxArt=new();
        _commands = GD.Load<Texture2D>("res://BattleOriginal008/message-frame.png");
        foreach(string status in new[]{"PSN","PAR","SLP","FRZ","BRN"})
            _statusTiles[status]=GD.Load<Texture2D>("res://BattleOriginal008/status-"+status+".png");
        foreach (string file in System.Text.Json.JsonSerializer.Deserialize<string[]>(Godot.FileAccess.GetFileAsString("res://BattlePresentation001/sprites.json"))!)
        {
            bool player = file.EndsWith("-back.png", StringComparison.Ordinal);
            if (!player && !file.EndsWith("-front.png", StringComparison.Ordinal)) continue;
            string key = file[..file.LastIndexOf('-')];
            if (!Enum.TryParse<SpeciesId>(key, true, out var id)) throw new InvalidDataException("Unknown original sprite file " + file);
            AddSprite(id, player, false, "res://Battle066/" + file);
        }
        foreach(var asset in SourceBattleSpecies.Original.Values)
            foreach(bool player in new[]{false,true})
            {
                var id=(SpeciesId)asset.Species;
                if (!_sprites.ContainsKey((id, player, false, false)))
                    AddSprite(id, player, false, player ? asset.BackResource : asset.FrontResource);
                string? female = player ? asset.FemaleBackResource : asset.FemaleFrontResource;
                if (female is not null) AddSprite(id, player, true, female);
            }
        foreach(var asset in SourceBattleAppearance.Original)
        {
            var species = (SpeciesId)asset.Species;
            if (!_sprites.ContainsKey((species, asset.Player, asset.Female, false)))
                AddSprite(species, asset.Player, asset.Female, asset.NormalResource);
            AddSprite(species, asset.Player, asset.Female, asset.ShinyResource, shiny:true);
        }
        foreach (var (species, art) in SourceBattleSpecies.ProjectOpponentArt)
            if (!_sprites.ContainsKey((species, false, false, false)))
                AddSprite(species, false, false, $"res://PokedexOriginal002/species/{art.NationalNumber}.png");
        foreach (var (species, resource) in SharedBattleFrontFrames.Resources)
            if (!_sprites.ContainsKey((species, false, false, false)))
                AddSprite(species, false, false, resource);
        foreach (var (species, player, female, shiny, texture, resource) in GodotBattleSpriteCatalog.Load())
            _localSprites.Add((species, player, female, shiny), SpriteFromTexture(texture, resource));
    }
    private void AddSprite(SpeciesId species, bool player, bool female, string resource, bool shiny=false)
    {
        var texture = GD.Load<Texture2D>(resource)
            ?? throw new InvalidDataException("Missing verified original battle resource: " + resource);
        _sprites.Add((species, player, female, shiny), SpriteFromTexture(texture, resource));
    }

    private static SpriteSource SpriteFromTexture(Texture2D texture, string resource)
    {
        using var image = texture.GetImage();
        var ink = image.GetUsedRect();
        return new(texture, new(ink.Position.X, ink.Position.Y, ink.Size.X, ink.Size.Y), resource);
    }

    private readonly Dictionary<(SpeciesId Species, bool Player, bool Shiny), SpriteSource> _formSprites = [];

    private SpriteSource? SpriteFor(SpeciesId species, bool player)
    {
        var gender = player ? _snapshot?.PlayerGender : _snapshot?.OpponentGender;
        bool shiny=(player?_snapshot?.PlayerShiny:_snapshot?.OpponentShiny)==true;
        if (BaseSpriteFor(species, player, gender, shiny) is { } original) return original;
        var key = (species, player, shiny);
        if (!_formSprites.TryGetValue(key, out var form) &&
            BattleFormCatalog?.Sprite(species, player, shiny) is { } pose)
            _formSprites[key] = form = SpriteFromTexture(pose.Texture, pose.Resource);
        if (form is not null) return form;
        return _localSprites.GetValueOrDefault((species, player, false, shiny));
    }

    internal Texture2D? EvolutionFront(SpeciesId species, BattleDisplayGender gender, bool shiny) =>
        (BaseSpriteFor(species, false, gender, shiny) ?? _localSprites.GetValueOrDefault((species, false, false, shiny)))?.Texture;

    private SpriteSource? BaseSpriteFor(SpeciesId species, bool player, BattleDisplayGender? gender, bool shiny)
    {
        if (gender == BattleDisplayGender.Female &&
            (_sprites.TryGetValue((species, player, true, shiny), out var female) ||
             _localSprites.TryGetValue((species, player, true, shiny), out female)))
            return female;
        return _sprites.GetValueOrDefault((species, player, false, shiny));
    }

    public void Present(CampaignBattleSnapshot? snapshot)
    {
        if (_snapshot?.ExecutionId != snapshot?.ExecutionId)
        {
            ClearAffineReactions();
            ClearTrainerSummary();
            ClearTackle();
            ClearGust();
        }
        if (snapshot is not null)
            _background = _terrainTextures.TryGetValue(snapshot.Terrain, out var terrain) ? terrain
                : throw new NotSupportedException("Unreviewed battle terrain " + snapshot.Terrain);
        if (snapshot?.Phase!="Moves" || _snapshot?.ExecutionId!=snapshot.ExecutionId || MoveInfoKey is null)
            MoveInfoOpen=false;
        string? arrow=Visual?.Event is {RequiresConfirmation:true} wait?"event:"+wait.Id:
            snapshot?.Phase is "Message" or "Result"?snapshot.ExecutionId+":"+snapshot.Revision+":"+snapshot.Phase:null;
        if(arrow!=_arrowOwner){_arrowOwner=arrow;_messageClock=0;}
        ObserveStarter(snapshot);_snapshot=snapshot;Visible=snapshot is not null;
        if(DexFrame is null&&_starterEntry is null&&WallyRecallFrame is null&&WallySendOutFrame is null&&NativeSendOut is null&&NativeWild is null)_capturePalette.Clear();QueueRedraw();
    }
    private void Text(string text, int x, int y, int width,bool light=false)
    {
        string shown=BattleLayout.Fit(text,width,_font.Measure);_font.Draw(this,shown,x,y,light:light);
        _geometry.Add(new{kind="text",text,shown,x,y,budget=width,measured=_font.Measure(shown),withinScreen=x>=0&&x+_font.Measure(shown)<=BattleLayout.Width&&y>=0&&y+16<=BattleLayout.Height});
    }
    private void Cursor(int x, int y) => DrawColoredPolygon([new Vector2(x,y+4),new(x+4,y+8),new(x,y+12)],new Color("16454b"));
    private void CardText(string text,int x,int y,int width)
    {
        int Measure(string value)=>_healthboxArt.Measure(value,"small");
        string shown=BattleLayout.Fit(text,width,Measure);
        // Native healthbox palette indices 1 and 3, expanded from RGB5.
        _healthboxArt.Text(this,shown,x,y,"small",new Color("424242"),new Color("ded6b5"),sprite:true);
        _geometry.Add(new{kind="text",text,shown,x,y,budget=width,measured=Measure(shown),font="Expansion-FONT_SMALL",withinScreen=x>=0&&x+Measure(shown)<=BattleLayout.Width&&y>=0&&y+16<=BattleLayout.Height});
    }
    public override void _Draw()
    {
        if (_snapshot is not { } s || _font is null) return;
        _geometry.Clear();
        if(DrawStarter(s))return;
        if(s.CaptureDex is {} registered){DrawCaptureDex(registered);return;}
        if(s.CaptureDisplay is {} captured)
        {
            DrawTexture(_background,Vector2.Zero);
            DrawCaughtSprite(SpriteFor(captured, false)?.Texture,120,80);
            DrawTexture(_commands,new(BattleLayout.Commands.X,BattleLayout.Commands.Y));Menu(s);
            return;
        }
        if(Visual?.Event?.Kind==BattleVisualKind.Transition){DrawTransition(Visual);return;}
        var wallySendOut = WallySendOutFrame;
        var nativeSendOut=NativeSendOut;
        if(!DrawWaterBase())
        {
            int blend = WallyRecallFrame?.BackgroundPalette ?? wallySendOut?.BackgroundPalette ?? nativeSendOut?.Frame.Ball.BackgroundPalette ?? 0;
            DrawTexture(_capturePalette.Texture(_background, blend, 31), Vector2.Zero);
        }
        if (Visual?.Event is { AnimatesPursuit: true } pursuit)
        {
            float darkness = PursuitPresentation.At(Visual.Tick, pursuit.PursuitOnSwitch).Darkness;
            DrawRect(new Rect2(0, 0, 240, BattleLayout.Commands.Y), new Color(0.03f, 0.015f, 0.12f, darkness));
        }
        bool revealPlayer=Visual is null||Visual.PlayerVisible||Visual.Event is{Actor:0,Kind:BattleVisualKind.SendOut or BattleVisualKind.Faint};
        bool revealOpponent=Visual is null||Visual.OpponentVisible||Visual.Event is{Actor:1,Kind:BattleVisualKind.SendOut or BattleVisualKind.Faint or BattleVisualKind.WildEntrance};
        revealPlayer=BounceParticipantVisible(0,revealPlayer);
        revealOpponent=BounceParticipantVisible(1,revealOpponent);
        if(s.Opponent is {} opponent&&revealOpponent&&CaptureFrame?.MonVisible!=false)Battler(opponent,false);
        if(s.Player is {} player&&revealPlayer&&WallyRecallFrame?.MonVisible!=false&&wallySendOut is not { MonScale:0 })Battler(player,true);
        DrawBattleEffects();
        DrawPartySummary();
        DrawWaterForeground();
        DrawCaptureBall();
        DrawShinyStars();
        bool showOpponentHud=s.OpponentAirborne||Visual is null||Visual.OpponentVisible||
            Visual.Event is{Actor:1,Kind:BattleVisualKind.SendOut}&&Visual.Tick>=BattleEntranceTiming.SendOutCryTick||
            Visual.Event is{Actor:1,Kind:BattleVisualKind.WildEntrance}&&Visual.Tick>=BattleEntranceTiming.WildCryTickFor(s);
        bool showPlayerHud = wallySendOut is { } wally
            ? wally.HealthboxOffset.HasValue
            : s.PlayerAirborne||Visual is null||Visual.PlayerVisible||
                Visual.Event is{Actor:0,Kind:BattleVisualKind.SendOut}&&Visual.Tick>=BattleEntranceTiming.SendOutCryTick;
        if(nativeSendOut is { } release)
        {
            if(release.Animation.Player)showPlayerHud=release.Frame.HealthboxOffset.HasValue;
            else showOpponentHud=release.Frame.HealthboxOffset.HasValue;
        }
        if(NativeWild is { } wildEntrance)showOpponentHud=wildEntrance.Frame.HealthboxOffset.HasValue;
        if (Visual is { Event: { Kind: BattleVisualKind.Faint, WallyFaint: false } faint } faintView &&
            faintView.Tick >= SourceCryBoundary.FaintFallTick)
        {
            if (faint.Actor == 0) showPlayerHud = false;
            else showOpponentHud = false;
        }
        if(showOpponentHud)
        {
            var hud=BattleLayout.OpponentHud;
            int offset=nativeSendOut is {Animation.Player:false} opponentRelease?opponentRelease.Frame.HealthboxOffset??0:0;
            if(NativeWild is { } wild)offset=wild.Frame.HealthboxOffset??0;
            Hud(hud with{X=hud.X+offset},s.OpponentName??DisplayName(s.Opponent),s.OpponentLevel,s.OpponentHp,s.OpponentMaxHp,s.OpponentStatus,false,s.OpponentGender,null);
        }
        if(showPlayerHud)
        {
            var hud=BattleLayout.PlayerHud;
            int offset=nativeSendOut is {Animation.Player:true} playerRelease?playerRelease.Frame.HealthboxOffset??0:wallySendOut?.HealthboxOffset??0;
            Hud(hud with{X=hud.X+offset},s.PlayerName??DisplayName(s.Player),s.PlayerLevel,s.PlayerHp,s.PlayerMaxHp,s.PlayerStatus,true,s.PlayerGender,s.PlayerExperience);
        }
        DrawTexture(_commands,new(BattleLayout.Commands.X,BattleLayout.Commands.Y));Menu(s);
        DrawLevelProgression();
        DrawAbilityPopups();
        if(!DrawWaterWindow()&&Visual?.Event?.Kind==BattleVisualKind.SceneReveal)
            DrawRect(new(0,0,240,160),new Color(0,0,0,1f-Visual.Tick/(float)(Visual.Event.Duration-1)));
        if(Visual?.Event?.Kind==BattleVisualKind.Return)DrawRect(new(0,0,240,160),new Color(0,0,0,(float)Visual.Tick/(Visual.Event.Duration-1)));
        if (Visual is { Event: { Kind: BattleVisualKind.FormChange, Duration: > 1 } form } transformation)
        {
            float opacity = 0.8f * MathF.Sin(MathF.PI * transformation.Tick / (form.Duration - 1));
            DrawRect(new Rect2(0, 0, 240, BattleLayout.Commands.Y), new Color(1, 1, 1, opacity));
        }
        if(ShowSafeAreas)foreach(var area in new[]{BattleLayout.PlayerArea,BattleLayout.OpponentArea,BattleLayout.PlayerHud,BattleLayout.OpponentHud,BattleLayout.Commands})
            DrawRect(Rect(area),new Color(1,0,1,0.8f),false,1);
    }
    private static string DisplayName(SpeciesId? id)=>id is {} species?SpeciesCatalog.Get(species).Name:"";
    private void Battler(SpeciesId species,bool player)
    {
        if(Visual is {Event:{Kind:BattleVisualKind.HitFeedback} feedback} hit&&
            feedback.Actor==(player?0:1)&&!SourceTacklePresentation.TargetVisibleDuringHitFeedback(hit.Tick))return;
        if (SpriteFor(species, player) is not { } source)
        {
            _geometry.Add(new { kind = "battler-sprite-unavailable", species, player });
            return;
        }
        var reactionView = Visual?.Knockout?.LastOrDefault(view => view.Reaction.Actor == (player ? 0 : 1));
        bool shiny = (player ? _snapshot?.PlayerShiny : _snapshot?.OpponentShiny) == true;
        bool female = (player ? _snapshot?.PlayerGender : _snapshot?.OpponentGender) == BattleDisplayGender.Female;
        string? entryResource=NativeSendOut is { } entry&&entry.Animation.Player==player
            ?entry.Animation.FrameResourceAt(entry.Tick,shiny,female):null;
        if(!player&&NativeWild is { } wildEntry)
            entryResource=wildEntry.Animation.FrameResourceAt(wildEntry.Tick,shiny,female);
        if (source.Resource.StartsWith("res://", StringComparison.Ordinal) &&
            (entryResource ?? reactionView?.Reaction.FrameResourceAt(reactionView.Tick, shiny, female)) is { } resource)
        {
            if (!_reactionFrames.TryGetValue(resource, out var texture))
            {
                texture = GD.Load<Texture2D>(resource) ?? throw new InvalidDataException("Source reaction frame absent: " + resource);
                if (texture.GetWidth() != 64 || texture.GetHeight() != 64)
                    throw new InvalidDataException("Source reaction frame must retain its native canvas.");
                _reactionFrames.Add(resource, texture);
            }
            source = source with { Texture = texture, Resource = resource };
        }
        var placed=BattleLayout.Place(source.Ink,player);
        int drawnHeight=player?Math.Clamp(BattleLayout.Commands.Y-placed.DrawY,0,source.Texture.GetHeight()):source.Texture.GetHeight();
        if(DrawNativeSendOutBattler(source.Texture,placed.DrawX,placed.DrawY,player))return;
        if(DrawNativeWild(source.Texture,placed.DrawX,placed.DrawY,player))return;
        if (player && WallySendOutFrame is { } sendOut)
        {
            var texture = _capturePalette.Texture(source.Texture, sendOut.MonPalette,
                SourceWallyPresentation.PokeBallRed5, SourceWallyPresentation.PokeBallGreen5, SourceWallyPresentation.PokeBallBlue5);
            Vector2 nativeSize = source.Texture.GetSize(), scaled = nativeSize * (sendOut.MonScale / 256f);
            var sendOutPosition = new Vector2(placed.DrawX + sendOut.MonX, placed.DrawY + sendOut.MonY) + (nativeSize - scaled) / 2;
            base.DrawTextureRectRegion(texture, new(sendOutPosition.Round(), scaled), new(Vector2.Zero, nativeSize));
            return;
        }
        if (player && WallyRecallFrame is { MonVisible:true } recall)
        {
            float scale=256f/recall.Matrix;
            int height=source.Texture.GetHeight(),width=source.Texture.GetWidth();
            // Use the original Zigzagoon back-pic Y offset (6) for the
            // affine correction and the current approved battle placement.
            const int nativeHeight=64-2*6;
            int yOffset=(nativeHeight-(nativeHeight*256/recall.Matrix))/2;
            Vector2 center=new(placed.DrawX+width/2,placed.DrawY+height/2+yOffset);
            var tinted=_capturePalette.Texture(source.Texture,recall.MonPalette,
                SourceWallyPresentation.PokeBallRed5,SourceWallyPresentation.PokeBallGreen5,SourceWallyPresentation.PokeBallBlue5);
            Vector2 scaled=new Vector2(width,height)*scale;
            base.DrawTextureRectRegion(tinted,new((center-scaled/2).Round(),scaled),new(0,0,width,height));
            return;
        }
        if (Visual?.Event?.Faint is { WallyPlayer:false } faint && faint.Player == player)
        {
            var frame = faint.At(Visual.Tick);
            var position = new Vector2(placed.DrawX, placed.DrawY + frame.OffsetY);
            var texture = PaletteTexture(source.Texture, true);
            void DrawRows(int first, int last)
            {
                last = Math.Min(last, drawnHeight);
                if (!frame.Visible || last <= first) return;
                base.DrawTextureRectRegion(texture, new(position + new Vector2(0, first), new(source.Texture.GetWidth(), last - first)),
                    new(0, first, source.Texture.GetWidth(), last - first));
            }
            DrawRows(0, frame.EraseFrom);
            DrawRows(frame.EraseTo, source.Texture.GetHeight());
            _geometry.Add(new { kind="faint-sprite", player, frame.OffsetY, frame.EraseFrom, frame.EraseTo,
                frame.Visible, faint.DestroyTick, faint.Duration });
        }
        else if (reactionView?.Reaction.AffineAt(reactionView.Tick) is { DoubleSize:true } affine)
            DrawAffineReaction(source.Texture,placed.DrawX,placed.DrawY,affine,player);
        else
        {
            var visual=BattlerTransform(player?0:1);int crop=(int)Math.Clamp(drawnHeight*visual.Crop,0,drawnHeight);
            if(!player&&CaptureFrame is {} capture)
                visual=(new Vector2(0,capture.MonY-drawnHeight*(1-capture.MonScale/256f)/2),
                    capture.MonScale/256f,1,1);
            var position=new Vector2(placed.DrawX,placed.DrawY)+visual.Offset;
            var size=new Vector2(source.Texture.GetWidth(),crop)*visual.Scale;
            position+=new Vector2(source.Texture.GetWidth()*(1-visual.Scale)/2,drawnHeight*(1-visual.Scale));
            if(crop>0&&visual.Scale>0)
            {
                var texture=StatBattlerTexture(PaletteTexture(source.Texture,true),player?0:1,position);
                if (Visual?.Event is { } clip && clip.Actor == (player?0:1) &&
                    clip.Kind is BattleVisualKind.BideCharge or BattleVisualKind.BideRelease)
                {
                    int mix = BidePresentation.At(clip.Kind == BattleVisualKind.BideRelease, Visual.Tick).Red;
                    texture = _capturePalette.Texture(texture, mix, 31, 0, 0);
                }
                base.DrawTextureRectRegion(texture,new(position,size),new(0,0,source.Texture.GetWidth(),crop),new Color(1,1,1,visual.Alpha));
            }
        }
        _geometry.Add(new{kind="battler",species,player,resource=source.Resource,originalInk=source.Ink,placement=placed,
            withinSafeArea=(player?BattleLayout.PlayerArea:BattleLayout.OpponentArea).Contains(placed.Visible),
            intersectsCommands=placed.Visible.Intersects(BattleLayout.Commands),nativeScale=1,
            intentionalForegroundOcclusion=placed.HiddenBottomPixels,drawnSourceHeight=drawnHeight});
        if (Visual?.Knockout?.LastOrDefault(view => view.Reaction.Actor == (player ? 0 : 1)) is { } reaction)
            _geometry.Add(new { kind="ko-survivor", player, reaction.Tick, reaction.Reaction.Family,
                reaction.Reaction.AnimationStatus, GraphicFrame=reaction.Reaction.GraphicFrameAt(reaction.Tick),
                GraphicEnded=reaction.Reaction.GraphicEndedAt(reaction.Tick),Affine=reaction.Reaction.AffineAt(reaction.Tick), Pose=reaction.Reaction.WaitCompleteTick is null ?
                    (SourceKnockoutReaction.Pose?)null : reaction.Reaction.At(reaction.Tick) });
    }
    private void Hud(BattleRect rect,string name,byte level,ushort hp,ushort maximum,PrimaryStatusCondition status,bool player,BattleDisplayGender? gender,BattleExperienceView? experience)
    {
        if(Visual is {Event:{Kind:BattleVisualKind.HitFeedback} feedback} hit&&feedback.Actor==(player?0:1))
            rect=rect with{Y=rect.Y+SourceTacklePresentation.HealthboxYDuringHitFeedback(hit.Tick)};
        DrawTexture(player?_hud:_opponentHud,new(rect.X,rect.Y));
        string badge=status switch{PrimaryStatusCondition.Burn=>"BRN",PrimaryStatusCondition.Poison or PrimaryStatusCondition.ToxicPoison=>"PSN",PrimaryStatusCondition.Paralysis=>"PAR",PrimaryStatusCondition.Sleep=>"SLP",PrimaryStatusCondition.Freeze=>"FRZ",_=>""};
        int Measure(string value)=>_healthboxArt.Measure(value,"small");
        string levelText="\uE105"+level;
        int levelX=rect.X+(player?96:88)-Measure(levelText);
        int nameX=rect.X+(player?16:8),genderWidth=gender is null or BattleDisplayGender.Genderless?0:8;
        int nameWidth=Math.Min(55-genderWidth,levelX-nameX-2-genderWidth);
        string shownName=BattleLayout.Fit(name.ToUpperInvariant(),nameWidth,Measure);
        CardText(shownName,nameX,rect.Y+3,nameWidth);CardText(levelText,levelX,rect.Y+3,Measure(levelText));
        if(genderWidth>0)_healthboxArt.Glyph(this,gender==BattleDisplayGender.Male?0xb5:0xb6,
            nameX+Measure(shownName)+1,rect.Y+3,"small",
            gender==BattleDisplayGender.Male?new Color("42ceff"):new Color("ff9c94"),new Color("ded6b5"),true);
        if(badge.Length>0)DrawTexture(_statusTiles[badge],new(rect.X+(player?16:8),rect.Y+(player?24:16)));
        int pixels=BattleLayout.HpFill(hp,maximum,BattleLayout.HpInnerWidth);
        int barX=rect.X+(player?32:24),barY=rect.Y+16;
        DrawTextureRectRegion(_hpBar,new(barX,barY,16,8),new(8,0,16,8));
        bool green=hp*2>maximum;
        var bar=green?_hpBar:_hpAlternate;
        int first=green?24:hp*5>maximum?0:72;
        for(int i=0;i<6;i++)
        {
            int filled=Math.Clamp(pixels-i*8,0,8);
            DrawTextureRectRegion(bar,new(barX+16+i*8,barY,8,8),new(first+filled*8,0,8,8));
        }
        int expPixels=0;
        if(player)
        {
            string numbers=hp+"/"+maximum;CardText(numbers,rect.X+96-Measure(numbers),rect.Y+21,Measure(numbers));
            expPixels=BattleLayout.ExperienceFill(experience,BattleLayout.ExperienceInnerWidth);
            for(int i=0;i<8;i++)
            {
                int filled=Math.Clamp(expPixels-i*8,0,8);
                DrawTextureRectRegion(_expBar,new(rect.X+32+i*8,rect.Y+32,8,8),new(filled*8,0,8,8));
            }
        }
        _geometry.Add(new{kind="hud",player,rect,name,shownName,nameWidth,measuredName=Measure(shownName),level,hp,maximum,hpFillPixels=pixels,innerHpWidth=BattleLayout.HpInnerWidth,status,badge,gender,experience,expFillPixels=expPixels,innerExpWidth=BattleLayout.ExperienceInnerWidth,levelX,nameX,hpRail=new BattleRect(barX+16,barY,48,8),expRail=player?new BattleRect(rect.X+32,rect.Y+32,64,8):(BattleRect?)null,Artwork="Expansion original OBJ"});
    }
    private void Menu(CampaignBattleSnapshot s)
    {
        int y=BattleLayout.Commands.Y;
        if(s.Phase=="Moves"||s.Choices is not null)
        {
            _battleSelectionWindow??=new();
            _battleSelectionWindow.Draw(this,new(0,y,240,48),CaptureWindowFrame);
        }
        if(s.CaptureYesNo)
        {
            var lines=Wrap(s.Message,216).Take(2).ToArray();
            for(int i=0;i<lines.Length;i++)Text(lines[i],12,y+5+i*16,216,light:true);
            DrawCaptureChoice(s.CaptureChoice);
        }
        else if(s.Choices is {} choices)
        {
            for(int i=0;i<choices.Count;i++){int x=17+i%2*112,top=y+1+i/2*16;Text(choices[i],x,top,104);if(s.ChoiceSelection==i)Cursor(x-7,top);}
        }
        else if(s.Phase=="Actions")
        {
            // Original arrangement: message window left, one 2x2 action window right.
            var prompt=BattleLayout.ActionPrompt;var options=BattleLayout.ActionMenu;
            DrawRect(Rect(prompt),new Color("484858"));DrawRect(new(prompt.X+1,prompt.Y+1,prompt.Width-2,prompt.Height-2),new Color("c86060"));
            DrawRect(new(prompt.X+3,prompt.Y+3,prompt.Width-6,prompt.Height-6),new Color("306870"));
            DrawRect(Rect(options),new Color("484058"));DrawRect(new(options.X+2,options.Y+2,options.Width-4,options.Height-4),new Color("a8a8b8"));
            DrawRect(new(options.X+4,options.Y+4,options.Width-8,options.Height-8),new Color("f8f8f8"));
            string name=(s.PlayerName??DisplayName(s.Player)).ToUpperInvariant();name=BattleLayout.Fit(name,106-_font.Measure(" do?"),_font.Measure);
            Text("What will",8,y+5,106,light:true);Text(name+" do?",8,y+21,106,light:true);
            string[] actions=["FIGHT","BAG","POKéMON","RUN"];
            for(int i=0;i<actions.Length;i++)
            {
                var cell=BattleLayout.ActionLabel(i);Text(actions[i],cell.X,cell.Y,cell.Width);
                if(s.ActionSelection==i)Cursor(cell.X-8,cell.Y);
                _geometry.Add(new{kind="action",index=i,label=actions[i],cell,selected=s.ActionSelection==i,withinActionWindow=options.Contains(cell)});
            }
            _geometry.Add(new{kind="actionWindows",prompt,options,sourceArrangement="message-left/actions-right-two-by-two",dynamicPlayerName=name});
        }
        else if(s.Phase=="Moves")
        {
            DrawRect(new(179,y+6,1,30),new Color("b4c79f"));
            for(int i=0;i<4;i++)
            {
                var cell=BattleLayout.MoveLabel(i);
                bool occupied=i<s.Moves.Count;
                string label=occupied?s.Moves[i].Name:"--";
                bool selected=occupied&&s.MoveSelection==i;
                Text(label,cell.X,cell.Y,cell.Width);
                if(selected)Cursor(cell.X-6,cell.Y);
                _geometry.Add(new{kind="moveCell",index=i,cell,label,occupied,selected,withinWindow=BattleLayout.Commands.Contains(cell)});
            }
            if(s.MoveSelection>=0&&s.MoveSelection<s.Moves.Count)
            {var selected=s.Moves[s.MoveSelection];var details=BattleLayout.MoveDetails;Text($"PP {selected.Pp}/{selected.MaxPp}",details.X,details.Y,details.Width);Text(selected.Type?.ToString().ToUpperInvariant()??"",details.X,details.Y+16,details.Width);}
            if (s.MegaAvailable && !MoveInfoOpen)
            {
                string label = MegaSelectKey.ToUpperInvariant() + (s.MegaSelected ? " MEGA ON" : " MEGA");
                DrawRect(new Rect2(119, 6, 104, 16), new Color(s.MegaSelected ? "185b58" : "484858"));
                Text(label, 124, 5, 94, light: true);
            }
            DrawMoveInfo(s);
        }
        else
        {
            string message=s.Message;
            if(s.Phase=="Result")message=s.Outcome switch{"Won"=>"You won!","Lost"=>"Your POKéMON fainted!",_=>message};
            bool prompt=Visual?.Event?.RequiresConfirmation==true || Visual?.Busy!=true&&s.Phase is "Message" or "Result";
            var lines=Wrap(message,prompt?208:216).Take(2).ToArray();for(int i=0;i<lines.Length;i++)Text(lines[i],12,y+5+i*16,216,light:true);
            if(prompt && lines.Length>0)
            {
                DrawTextureRectRegion(_continueArrow,new(14+_font.Measure(lines[^1]),y+5+(lines.Length-1)*16,8,16),
                    new(0,BattleMessagePrompt.ArrowOffset(_messageClock),8,16));
                _geometry.Add(new{kind="continueArrow",tick=_messageClock,sourceY=BattleMessagePrompt.ArrowOffset(_messageClock),
                    x=14+_font.Measure(lines[^1]),y=y+5+(lines.Length-1)*16});
            }
        }
    }
    private IEnumerable<string> Wrap(string text,int maximum)
    {
        string line="";
        foreach(string word in text.Replace('\n',' ').Split(' ',StringSplitOptions.RemoveEmptyEntries))
        {
            if(_font.Measure(line.Length==0?word:line+" "+word)>maximum&&line.Length!=0){yield return line;line="";}
            line=line.Length==0?word:line+" "+word;
        }
        if(line.Length>0)yield return line;
    }
}
