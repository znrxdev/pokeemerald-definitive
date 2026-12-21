using Godot;
using Emerald.Application;
using Emerald.World;
using Emerald.MapImport;

public partial class TraversalHost
{
    private Label? _campaignSaveStatus;
    private SourceActorCatalog? _campaignActors;
    private OriginalCryAudio? _cries;
    private OriginalCampaignSound? _sourceSounds;
    private PokemonCenterHealOverlay? _centerHeal;
    private SourceActorCatalog? _campaignAdditionalActors;
    private SourceActorCatalog? _campaignExtendedActors;
    private SourceActorCatalog? _campaignNorman;
    private SourceActorCatalog? _campaignWaldaActors;
    private SourceActorCatalog? _campaignRustboroActors;
    private SourceActorCatalog? _campaignRivalMom;
    private SourceActorCatalog? _campaignTruck;
    private GodotCampaignActorArt? _installedActorArt;
    private readonly Dictionary<Sprite2D, SourceActorDefinition> _campaignActorDefinitions = [];
    private readonly Dictionary<Sprite2D, SourceActorAnimationClock> _campaignActorClocks = [];
    private readonly DoorPresenter _campaignDoors = new();
    private readonly Dictionary<string, Sprite2D> _campaignEmotes = [];
    private readonly HashSet<SourceMetatileChange> _drawnCampaignMetatiles = [];

    private void SetupCampaignPresentation()
    {
        if (!_normalCampaign)
            return;
        foreach (var child in GetChildren())
            if (child is Control control)
                control.Visible = false;
        _picture.GetParent().RemoveChild(_picture);
        AddChild(_picture);
        _picture.Visible = true;
        void CenterWorld()
        {
            var nativeDisplay = new Vector2(720, 480);
            // Owner-selected fill mode: keep logical gameplay/UI coordinates
            // intact and fill the complete window, including widescreen.
            _picture.Size = nativeDisplay;
            _picture.Scale = Size / nativeDisplay;
            _picture.Position = Vector2.Zero;
            if (_campaignSaveStatus is not null)
            {
                _campaignSaveStatus.Position = new(24, Size.Y - 25);
                _campaignSaveStatus.Size = new(Size.X - 48, 20);
            }
        }
        CenterWorld();
        Resized += CenterWorld;
        _dialogueSpeaker.Visible = false;
        _campaignSaveStatus = Text("", 15);
        _campaignSaveStatus.Visible = false;
        _campaignSaveStatus.Position = new(24, Size.Y - 42);
        AddChild(_campaignSaveStatus);
        _campaignSaveStatus.AutowrapMode = TextServer.AutowrapMode.Off;
        CenterWorld();
        _campaignActors = new(Godot.FileAccess.GetFileAsString("res://Actors066/catalog.json"));
        _campaignAdditionalActors = new(Godot.FileAccess.GetFileAsString("res://ActorsCampaign001/catalog.json"));
        _campaignExtendedActors = new(Godot.FileAccess.GetFileAsString("res://ActorsCampaign002/catalog.json"));
        _campaignNorman = new(Godot.FileAccess.GetFileAsString("res://ActorsNorman002/catalog.json"));
        _campaignWaldaActors = new(Godot.FileAccess.GetFileAsString("res://ActorsWalda005/catalog.json"));
        _campaignRustboroActors = new(Godot.FileAccess.GetFileAsString("res://ActorsRustboro005/catalog.json"));
        _campaignRivalMom = new(Godot.FileAccess.GetFileAsString("res://ActorsRivalMom008/catalog.json"));
        _campaignTruck = new(Godot.FileAccess.GetFileAsString("res://ActorsTruck008/catalog.json"));
        _campaignWateringActors = new(Godot.FileAccess.GetFileAsString("res://ActorsBerryWatering002/catalog.json"));
        if (_nativePackages.Count > 0)
            _installedActorArt = GodotCampaignActorArt.Open();
        foreach (var package in _nativePackages)
            CheckForgeCampaignGraphics(package.Project);
        if (!BindForgePlayer())
            BindCampaignActor(_avatar, _campaignActors.Find(_session.PlayerGender == 0 ? "OBJ_EVENT_GFX_BRENDAN_NORMAL" : "OBJ_EVENT_GFX_MAY_NORMAL")!);
        SetupProductUi();
        _cries = new();
        AddChild(_cries);
        _sourceSounds = new()
        {
            BattleCries = _cries
        };
        AddChild(_sourceSounds);
        _sourceSounds.PrepareMapMusic(_session.Catalogue, requireAuthoredMusic: _forgeLaunch is null);
        _centerHeal = new()
        {
            ZIndex = 14,
            Visible = false
        };
        _viewport.AddChild(_centerHeal);
        _clockOverlay = new()
        {
            Size = new(240, 160),
            Visible = false
        };
        var layer = new CanvasLayer { Layer = 101 };
        _viewport.AddChild(layer);
        layer.AddChild(_clockOverlay);
    }
    private bool HandleCampaignSceneKey(Key code)
    {
        if (_session.Events?.AuthoredChoice is { } authoredChoice)
        {
            switch (code)
            {
                case Key.Up or Key.Left:
                    _session.Events.NavigateAuthoredChoice(-1);
                    break;
                case Key.Down or Key.Right:
                    _session.Events.NavigateAuthoredChoice(1);
                    break;
                case Key.Z or Key.Enter or Key.Space:
                    _session.Events.SelectAuthoredChoice(authoredChoice.ExecutionId, authoredChoice.Revision);
                    break;
                case Key.X or Key.Escape:
                    _session.Events.SelectAuthoredChoice(authoredChoice.ExecutionId, authoredChoice.Revision, cancel: true);
                    break;
            }
            return true;
        }
        if (_session.Events?.Choice is { } choice)
        {
            if (code is Key.Up or Key.Down or Key.Left or Key.Right)
                _session.Events.NavigateChoice();
            else if (code is Key.Z or Key.Enter or Key.Space)
                _session.Events.SelectChoice(choice.ExecutionId, choice.Revision);
            else if (code is Key.X or Key.Escape)
                _session.Events.SelectChoice(choice.ExecutionId, choice.Revision, false);
            return true;
        }
        if (_session.Events?.Nickname is { } request)
        {
            if (code is Key.X or Key.Escape)
                _session.Events.SubmitNickname(request.ExecutionId, null);
            return true;
        }
        if (_session.Events?.Clock.Snapshot is { } clock)
        {
            if (code is Key.Z or Key.Enter or Key.Space)
                _session.Events.Clock.Confirm();
            else if (code is Key.Up or Key.Down)
                _session.Events.Clock.Navigate();
            else if (code is Key.X or Key.Escape)
                _session.Events.Clock.Cancel();
            return true;
        }
        return false;
    }

    private void PresentEmotes(string map)
    {
        var poses = _session.Events?.Emotes ?? [];
        if (poses.Count == 0 && _campaignEmotes.Count == 0) return;
        var effects = poses.ToDictionary(e => $"{e.ExecutionId}:{e.ObjectId}:{e.StartTick}");
        foreach (string key in _campaignEmotes.Keys.Where(k => !effects.ContainsKey(k)).ToArray())
        {
            _campaignEmotes[key].QueueFree();
            _campaignEmotes.Remove(key);
        }
        foreach (var pair in effects)
        {
            if (!_campaignEmotes.TryGetValue(pair.Key, out var icon))
            {
                icon = new()
                {
                    Texture = GD.Load<Texture2D>("res://Effects066/exclamation.png"),
                    ZIndex = 40,
                    TextureFilter = TextureFilterEnum.Nearest
                };
                _viewport.AddChild(icon);
                _campaignEmotes[pair.Key] = icon;
            }
            var effect = pair.Value;
            var actor = effect.ObjectId == "PLAYER" ? _avatar : _npcs.GetValueOrDefault(effect.Map + ":" + effect.ObjectId);
            icon.Visible = actor is { Visible: true } && effect.Map == map;
            if (!icon.Visible || actor is null) continue;
            int height = _campaignActorDefinitions.TryGetValue(actor, out var d) ? d.Height : 32;
            icon.Position = (actor.Position + new Vector2(0, -height / 2f - 16 + effect.OffsetY)).Round();
        }
    }

    private void UpdateCampaignPresentation()
    {
        if (!_normalCampaign)
            return;
        _campaignSaveStatus!.Visible = false;
        if (_session.WildFailure is not null)
            _campaignSaveStatus!.Text = "Este contexto de encuentro todavía no está disponible.";
        _avatar.Visible = !_session.IsPlayerHidden;
        if (_session.Events?.Choice is { } choice)
        {
            _dialoguePanel.Visible = true;
            _dialogueSpeaker.Text = "";
            _dialogueText.Text = choice.Prompt.Replace("\f", "\n");
            _dialogueHint.Text = (choice.Yes ? "> SÍ     NO" : "  SÍ   > NO") + "    Z / Enter: aceptar";
        }
        var world = _session.Snapshot;
        var moving = _session.Events?.MovementPoses.FirstOrDefault(p => p.ObjectId == "PLAYER");
        bool playerWalking = moving?.Command.StartsWith("walk", StringComparison.Ordinal) == true || world.Phase is "Walking" or "Transition";
        var playerFacing = moving?.Facing ?? world.Facing;
        bool continuingStep = moving is null && world.Phase == "Idle" && HeldDirection() == playerFacing &&
            world.CompletedSteps > 0 && world.DurationTicks is TraversalSession.WalkTicks or TraversalSession.RunTicks &&
            world.LastOutcome is "Moved" or "Warped" && _session.SaveBlockedReason is null &&
            _session.Events is not { RequiresNeutralInput: true };
        bool running = moving is null && (_session.IsRunningStep ||
            continuingStep && world.DurationTicks == TraversalSession.RunTicks);
        if (_forgeCharacterActors.Contains(_avatar))
        {
            int elapsed = _campaignActorClocks[_avatar].Sample(world.Tick, playerFacing, playerWalking, continuingStep, running);
            PoseForgeCharacter(_avatar, playerFacing, playerWalking || continuingStep, elapsed);
        }
        else if (!PresentSurf(world, playerFacing, playerWalking))
        {
            BindWateringAvatar();
            int playerElapsed = _campaignActorClocks[_avatar].Sample(world.Tick, playerFacing, playerWalking, continuingStep, running);
#if DEBUG
            _renderPlayerClock = playerElapsed;
#endif
            PoseCampaignActor(_avatar, _campaignActorDefinitions[_avatar], playerFacing, playerWalking || continuingStep, playerElapsed, running);
        }
        foreach (var pair in _npcs)
        {
            if (!pair.Value.Visible || _departingActorSprites.Contains(pair.Key))
                continue;
            if (!_renderActors.TryGetValue(pair.Key, out var actor))
                continue;
            var map = _session.Catalogue.Find(actor.Map)!;
            var definition = map.Objects.Single(o => o.LocalId == actor.LocalId);
            if (definition.BerryPlotId.HasValue)
                continue;
            if (_forgeCharacterActors.Contains(pair.Value))
            {
                var motion = ActorMovementPose(actor.LocalId);
                var direction = motion?.Facing ?? actor.Facing;
                bool walk = motion?.Command.StartsWith("walk", StringComparison.Ordinal) == true;
                int characterElapsed = _campaignActorClocks[pair.Value].Sample(world.Tick, direction, walk);
                PoseForgeCharacter(pair.Value, direction, walk, characterElapsed);
                continue;
            }
            string symbol = _session.ResolveSourceGraphics(definition.GraphicsId);
            var asset = FindCampaignActor(symbol);
            if (asset is null)
            {
                if (definition.AuthoredStillTile is null)
                    pair.Value.Hide();
                continue;
            }
            if (!_campaignActorDefinitions.TryGetValue(pair.Value, out var prior) || prior.GraphicsId != symbol)
                BindCampaignActor(pair.Value, asset);
            if (definition.LocalId == PokemonCenterMaintenance.LocalId)
                pair.Value.ZIndex = (2 - PokemonCenterMaintenance.SourceVisualPriority(map, definition)) * 10;
            var pose = ActorMovementPose(actor.LocalId);
            bool idle = definition.MovementType.StartsWith("MOVEMENT_TYPE_WALK_IN_PLACE", StringComparison.Ordinal);
            var facing = pose?.Facing ?? actor.Facing;
            bool walking = pose?.Command.StartsWith("walk", StringComparison.Ordinal) == true || idle;
            int elapsed = _campaignActorClocks[pair.Value].Sample(world.Tick, facing, walking);
            PoseCampaignActor(pair.Value, asset, facing, walking, elapsed);
            if (pose?.Command == "nurse_joy_bow" && asset.GraphicsId == "OBJ_EVENT_GFX_NURSE")
            {
                int frame = PokemonCenterHealEffect.NurseBowSourceFrame(pose.ElapsedTicks - 1);
                pair.Value.RegionRect = new(frame * asset.Width, 0, asset.Width, asset.Height);
                pair.Value.FlipH = false;
            }
            if (world.Map == "MAP_INSIDE_OF_TRUCK" && _session.Truck is { } truck)
            {
                var t = truck.Snapshot;
                var offset = actor.LocalId == "LOCALID_TRUCK_BOX_TOP" ? new Vector2(3 - t.CameraX, t.BoxTopY) : actor.LocalId == "LOCALID_TRUCK_BOX_BOTTOM_L" ? new Vector2(-t.CameraX, t.BoxLeftY) : new Vector2(-3 - t.CameraX, t.BoxRightY);
                pair.Value.Position = Pixel(new(actor.Map, actor.X, actor.Y)) + offset;
            }
        }
        PresentBerryPlots();
        var openingTruck = FindOpeningTruck(world);
        PresentTruckStep(world, moving, openingTruck);
        if (world.Map == "MAP_INSIDE_OF_TRUCK" && _session.Truck is { } sequence)
            _camera.Offset = new(sequence.Snapshot.CameraX, sequence.Snapshot.CameraY);
        else
            _camera.Offset = Vector2.Zero;
        _campaignDoors.Update(_session.Events?.Doors?.Poses ?? [], _nodes, _maps);
        _clockOverlay?.Present(_session.Events?.Clock.Snapshot, _session.PlayerGender);
        if (_session.Snapshot.Map == "MAP_INSIDE_OF_TRUCK")
            UpdateTruckDoor();
        float darkness = PendingCampaignTrainerWhiteout() && !_battleVisual.Busy
            ? 1 : _session.Events?.SceneDarkness ?? 0;
        _warpShade.Color = new(0, 0, 0, Math.Max(darkness, _session.Truck?.Snapshot.Darkness ?? 0));
        foreach (var old in _drawnCampaignMetatiles.Where(m => !_session.MetatileChanges.Contains(m)).ToArray())
        {
            var m = _maps[old.Position.Map];
            var node = _nodes[old.Position.Map];
            foreach (var cell in m.DrawCells.Where(c => c.X / 2 == old.Position.X && c.Y / 2 == old.Position.Y))
            {
                int flip = (cell.FlipH ? (int)TileSetAtlasSource.TransformFlipH : 0) | (cell.FlipV ? (int)TileSetAtlasSource.TransformFlipV : 0);
                node.GetNode<TileMapLayer>("BG" + cell.Background).SetCell(new(cell.X, cell.Y), 0, new(cell.AtlasIndex % 32, cell.AtlasIndex / 32), flip);
            }
            _drawnCampaignMetatiles.Remove(old);
        }
        foreach (var change in _session.MetatileChanges)
            if (_drawnCampaignMetatiles.Add(change))
                ApplySourceMetatile(change.Position.Map, change.Position.X, change.Position.Y, change.MetatileId);
        PresentEmotes(world.Map);
        var healing = _session.Events?.PokemonCenterHeal;
        if (_centerHeal is not null)
        {
            // Source effect coordinates use the nurse-counter view, with the
            // player's feet at 120,88. The Godot camera may clamp and center
            // a narrow map differently, so anchor to the original map cell.
            Vector2 origin = healing is null ? Vector2.Zero
                : Pixel(healing.Counter ?? new(healing.Map, 7, 4)) - new Vector2(120, 88);
            _centerHeal.Present(healing, origin);
        }
        string? battleMusic = CampaignBattleMusic();
        _sourceSounds?.Observe(_session, battleMusic);
        UpdateNativeCampaignDialogue();
        UpdateGrassFieldEffects();
        UpdateCutEffect();
        UpdateLocationTitle();
    }
    private SourceActorDefinition? FindCampaignActor(string symbol) =>
        _campaignActors!.Find(symbol) ?? _campaignAdditionalActors?.Find(symbol) ?? _campaignExtendedActors?.Find(symbol) ?? _campaignNorman?.Find(symbol)
        ?? _campaignWaldaActors?.Find(symbol) ?? _campaignRustboroActors?.Find(symbol)
        ?? _campaignRivalMom?.Find(symbol) ?? _campaignTruck?.Find(symbol) ?? _installedActorArt?.Find(symbol);
    private bool PendingCampaignTrainerWhiteout() =>
        _session.IsCampaign &&
        _session.Events is { IsActive: true, TrainerBattles: { Phase: TrainerCampaignPhase.Lost, Request: { } request } } &&
        _session.Whiteout?.Owner != request.ExecutionId;

    private string? CampaignBattleMusic()
    {
        var presentation = _battleVisual.Sample;
        string? trainerId = CurrentTrainerSymbol() ?? (presentation.Busy ? presentation.TrainerSymbol : null);
        bool rival = trainerId is not null &&
            (trainerId.StartsWith("TRAINER_MAY_ROUTE_103_", StringComparison.Ordinal) ||
             trainerId.StartsWith("TRAINER_BRENDAN_ROUTE_103_", StringComparison.Ordinal));
        bool ordinaryTrainer = trainerId is not null &&
            (trainerId.StartsWith("forge:", StringComparison.Ordinal) ||
             Emerald.Battle.ProjectTrainerCatalog.Find(trainerId) is not null ||
             Emerald.Battle.TrainerCatalog.ValidatedMetadata.TryGetValue(trainerId, out var profile) &&
             profile.ClassName is "Youngster" or "Bug Catcher" or "Lass");
        string? trainerMusic = rival ? "MUS_VS_RIVAL" : ordinaryTrainer ? "MUS_VS_TRAINER" : null;
        var trainerPhase = _session.Events?.TrainerBattles?.Phase;
        if (PendingCampaignTrainerWhiteout())
            return presentation.Busy && trainerMusic is not null ? trainerMusic : "MUS_DUMMY";
        if (_session.Whiteout is { Phase: "Warping" or "Arrival" } &&
            presentation.Event?.Kind is not BattleVisualKind.Return)
            return "MUS_DUMMY";
        if (trainerMusic is not null && trainerPhase == TrainerCampaignPhase.DefeatText)
            return _battleVisual.Busy ? trainerMusic : "MUS_VICTORY_TRAINER";
        var raw = CurrentBattleSnapshot();
        if ((raw ?? presentation.Snapshot) is not { Player: not null, Opponent: not null } battle)
            return null;
        if (battle.Outcome == "Won" && (!presentation.Busy ||
            battle.CatchTutorial && _session.Events?.WallyTutorial?.Phase == WallyTutorialPhase.Experience ||
            raw is null && presentation.Event?.Kind is BattleVisualKind.Outcome or BattleVisualKind.Return))
            return trainerId is not null ? (trainerMusic is null ? null : "MUS_VICTORY_TRAINER") : "MUS_VICTORY_WILD";
        return trainerId is not null ? trainerMusic : "MUS_VS_WILD";
    }

    private void BindCampaignActor(Sprite2D sprite, SourceActorDefinition definition)
    {
        foreach (var marker in sprite.GetChildren())
            marker.QueueFree();
        sprite.Texture = CampaignActorTexture(definition) ?? throw new InvalidDataException("Original actor texture missing.");
        sprite.Scale = Vector2.One;
        sprite.Offset = new(0, -definition.Height / 2f);
        sprite.RegionEnabled = true;
        sprite.RegionRect = new(0, 0, definition.Width, definition.Height);
        _campaignActorDefinitions[sprite] = definition;
        _campaignActorClocks[sprite] = new();
    }
    private Texture2D? CampaignActorTexture(SourceActorDefinition definition) =>
        definition.Texture.StartsWith("res://", StringComparison.Ordinal)
            ? GD.Load<Texture2D>(definition.Texture)
            : _installedActorArt?.Load(definition);
    private static void PoseCampaignActor(Sprite2D sprite, SourceActorDefinition definition, Facing facing, bool walk, int elapsed, bool run = false)
    {
        var frame = SourceActorCatalog.Pose(definition, facing, walk, elapsed, run);
        sprite.RegionRect = new(frame.Frame * definition.Width, 0, definition.Width, definition.Height);
        sprite.FlipH = frame.FlipH;
    }
    private void UpdateTruckDoor()
    {
        int state = _session.Truck?.Snapshot.DoorOpen == false ? 0 : 1;
        if (state == _truckDoorState)
            return;
        _truckDoorState = state;
        for (int y = 1; y <= 3; y++)
            ApplySourceMetatile("MAP_INSIDE_OF_TRUCK", 4, y, (state == 1 ? 520 : 525) + (y - 1) * 8);
    }
    private Sprite2D? FindOpeningTruck(TraversalSnapshot world)
    {
        if (world.Map != "MAP_LITTLEROOT_TOWN" || _session.Events?.Snapshot is not
            { Active: true, EventId: "LittlerootTown_EventScript_StepOffTruckMale" or "LittlerootTown_EventScript_StepOffTruckFemale" })
            return null;

        return _npcs.Values.FirstOrDefault(sprite => sprite.Visible &&
            _campaignActorDefinitions.GetValueOrDefault(sprite)?.GraphicsId == "OBJ_EVENT_GFX_TRUCK");
    }

    private void PresentTruckStep(TraversalSnapshot world, TimedMovementPose? motion, Sprite2D? truck)
    {
        if (_forgeCharacterActors.Contains(_avatar)) return;
        _avatar.Offset = new Vector2(0, -_campaignActorDefinitions[_avatar].Height / 2f);
        _avatar.ZIndex = 0;
        if (truck is null)
            return;

        int doorX = _session.PlayerGender == 0 ? 3 : 12;
        float remaining;
        if (motion is { Command: "jump_right" } jump && jump.From.X == doorX && jump.From.Y == 10)
            remaining = Math.Clamp(1 - (float)jump.ElapsedTicks / jump.DurationTicks, 0, 1);
        else if (world.X == doorX && world.Y == 10)
            remaining = 1;
        else
            return;

        _avatar.Offset = new Vector2(-5 * remaining,
            _avatar.Offset.Y - 8 * remaining).Round();

        // The opaque cargo side covers the avatar until it clears the rear edge.
        // Clip only the screen-left part of this pose, keeping its ground anchor.
        Rect2 pose = _avatar.RegionRect;
        float rearX = truck.Position.X + truck.GetRect().End.X;
        float avatarLeft = _avatar.Position.X + _avatar.GetRect().Position.X;
        int covered = Mathf.Clamp(Mathf.CeilToInt(rearX - avatarLeft), 0, (int)pose.Size.X);
        if (covered == (int)pose.Size.X)
        {
            _avatar.Hide();
            return;
        }

        _avatar.ZIndex = 1;
        if (covered == 0)
            return;
        if (!_avatar.FlipH)
            pose.Position += new Vector2(covered, 0);
        pose.Size -= new Vector2(covered, 0);
        _avatar.RegionRect = pose;
        _avatar.Offset += new Vector2(covered / 2f, 0);
    }
    private void ApplySourceMetatile(string mapId, int x, int y, int id)
    {
        var map = _maps[mapId];
        var node = _nodes[mapId];
        var meta = map.Metatiles.Single(m => m.Id == id);
        int unused = meta.LayerType switch
        {
            0 => 3,
            1 => 1,
            2 => 2,
            _ => throw new InvalidDataException("Unknown metatile layer")
        };
        var filler = MapImporter.DecodeTile(meta.LayerType == 0 ? (ushort)0x3014 : (ushort)0);
        for (int q = 0; q < 4; q++)
            SetTruckTile(node, map, unused, x * 2 + q % 2, y * 2 + q / 2, filler);
        for (int q = 0; q < 8; q++)
            SetTruckTile(node, map, MapImporter.BackgroundFor(meta.LayerType, q), x * 2 + q % 2, y * 2 + q % 4 / 2, meta.Tiles[q]);
    }
    private static void SetTruckTile(Node2D node, ImportedMap map, int bg, int x, int y, TileReference tile)
    {
        var atlas = map.Atlas.Single(a => a.TileId == tile.TileId && a.Palette == tile.Palette);
        int transform = (tile.FlipH ? (int)TileSetAtlasSource.TransformFlipH : 0) | (tile.FlipV ? (int)TileSetAtlasSource.TransformFlipV : 0);
        node.GetNode<TileMapLayer>("BG" + bg).SetCell(new(x, y), 0, new(atlas.Index % 32, atlas.Index / 32), transform);
    }
}
