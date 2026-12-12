using Godot;
using Emerald.Application;
using Emerald.World;
using Emerald.MapImport;
using System.Text.Json;

public partial class TraversalHost
{
    private Label? _campaignSaveStatus;
    private SourceActorCatalog? _campaignActors;
    private OriginalCryAudio001? _cries001;
    private OriginalCampaignSound005? _sourceSounds005;
    private PokemonCenterHealOverlay005? _centerHeal005;
    private SourceActorCatalog? _campaignAdditionalActors001;
    private SourceActorCatalog? _campaignActors002;
    private SourceActorCatalog? _campaignNorman002;
    private SourceActorCatalog? _campaignWaldaActors005;
    private SourceActorCatalog? _campaignRustboroActors005;
    private SourceActorCatalog? _campaignRivalMom008;
    private SourceActorCatalog? _campaignTruck008;
    private GodotCampaignActorArt? _installedActorArt;
    private readonly Dictionary<Sprite2D, SourceActorDefinition> _campaignActorDefinitions = [];
    private readonly Dictionary<Sprite2D, SourceActorAnimationClock> _campaignActorClocks = [];
    private readonly DoorPresenter066 _campaignDoors = new();
    private readonly Dictionary<string, Sprite2D> _campaignEmotes = [];
    private readonly HashSet<SourceMetatileChange> _drawnCampaignMetatiles = [];
    private static readonly string[] CampaignBundles = ["source-events.json","interior-events-054.json","movement-events-057.json",
        "new-game-events-065.json","town-transition-events-065.json","mother-events-066.json","clock-events-066.json","story-events-066.json","rescue-events-066.json","lab-start-events-001.json","post-rival-lab-006-r2.json","whiteout-events-067.json","route103-events-001.json","mom-heal-001.json","campaign-services-001.json","oldale-healing-005.json","pc-opening-005-r3.json","opening-accessible008.json","oldale-employee008.json","opening-source-npcs008.json","opening-boundaries008.json","opening-furniture008.json","opening-region-map008.json",
        "walda-events-005.json","rustboro-center-pc-events-005.json","opening-vigoroth008.json","running-shoes-002.json","route102-trainers-002.json","petalburg-center-002.json","petalburg-mart-002.json","repel-events-002.json","center-resume-002.json","petalburg-world-002.json",
        "norman-early-002.json","petalburg-gym-entry-002.json","wally-tutorial-002.json","berry-tree-002.json","wally-house-002.json","surf-002.json","petalburg-profile-002.json","route102-accessible-002.json","item-balls-002.json","petalburg-gym-early-002.json"];
    private static SourceEventBundle[] ReadCampaignBundles() => CampaignBundles.Append("key-item-field-003.json")
        .Append("petalburg-furniture-002.json").Append("petalburg-tv-002.json").Append("questionnaire-002.json")
        .Append("project-world.json")
        .Select(f => JsonSerializer.Deserialize<SourceEventBundle>(Godot.FileAccess.GetFileAsString("res://Events/" + f), EventContentCatalog.JsonOptions)!).ToArray();
    private static EventContentCatalog ReadCampaignContent(IReadOnlyList<SourceEventBundle> bundles)
    {
        return new(new(1, bundles.SelectMany(b => b.Events).GroupBy(e => e.Id).Select(g => g.Last()).ToArray(),
            bundles.SelectMany(b => b.Dialogues).GroupBy(d => d.Id).Select(g => g.Last()).ToArray(), bundles[0].MacroSourceSha256),
            movementEnabled: true, trainerBattlesEnabled: true, sourceObjectsEnabled: true, sceneServicesEnabled: true);
    }
    private static SourceMapScriptDefinition[] ReadCampaignScripts() => new[]
    {
        "lifecycle-066.json", "lab-lifecycle-001.json", "route103-lifecycle-001.json",
        "oldale-center-lifecycle-005.json", "petalburg-center-lifecycle-002.json", "petalburg-lifecycle-002.json", "petalburg-gym-lifecycle-002.json", "wally-house-lifecycle-002.json"
    }.SelectMany(file => JsonSerializer.Deserialize<SourceMapScriptDefinition[]>(
        Godot.FileAccess.GetFileAsString("res://Events/" + file))!).ToArray();
    private static SourceDoorCatalog ReadCampaignDoors() => JsonSerializer.Deserialize<SourceDoorCatalog>(Godot.FileAccess.GetFileAsString("res://Doors066/door-assets.json"))!;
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
        _campaignAdditionalActors001 = new(Godot.FileAccess.GetFileAsString("res://ActorsCampaign001/catalog.json"));
        _campaignActors002 = new(Godot.FileAccess.GetFileAsString("res://ActorsCampaign002/catalog.json"));
        _campaignNorman002 = new(Godot.FileAccess.GetFileAsString("res://ActorsNorman002/catalog.json"));
        _campaignWaldaActors005 = new(Godot.FileAccess.GetFileAsString("res://ActorsWalda005/catalog.json"));
        _campaignRustboroActors005 = new(Godot.FileAccess.GetFileAsString("res://ActorsRustboro005/catalog.json"));
        _campaignRivalMom008 = new(Godot.FileAccess.GetFileAsString("res://ActorsRivalMom008/catalog.json"));
        _campaignTruck008 = new(Godot.FileAccess.GetFileAsString("res://ActorsTruck008/catalog.json"));
        _campaignWateringActors002 = new(Godot.FileAccess.GetFileAsString("res://ActorsBerryWatering002/catalog.json"));
        if (_nativePackages.Count > 0)
            _installedActorArt = GodotCampaignActorArt.Open();
        foreach (var package in _nativePackages)
            CheckForgeCampaignGraphics(package.Project);
        BindCampaignActor(_avatar, _campaignActors.Find(_session.PlayerGender == 0 ? "OBJ_EVENT_GFX_BRENDAN_NORMAL" : "OBJ_EVENT_GFX_MAY_NORMAL")!);
        SetupProductUi();
        _cries001 = new();
        AddChild(_cries001);
        _sourceSounds005 = new()
        {
            BattleCries002 = _cries001
        };
        AddChild(_sourceSounds005);
        _sourceSounds005.PrepareMapMusic102(_session.Catalogue, requireAuthoredMusic: _forgeLaunch is null);
        _centerHeal005 = new()
        {
            ZIndex = 14,
            Visible = false
        };
        _viewport.AddChild(_centerHeal005);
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
        if (_session.Events?.StarterBattle?.Snapshot is not { } view)
            return false;
        CampaignBattleCommand? command = code switch
        {
            Key.Up or Key.W => CampaignBattleCommand.Up,
            Key.Down or Key.S => CampaignBattleCommand.Down,
            Key.Left or Key.A => CampaignBattleCommand.Left,
            Key.Right or Key.D => CampaignBattleCommand.Right,
            Key.Z or Key.Enter or Key.Space => CampaignBattleCommand.Confirm,
            Key.X or Key.Escape => CampaignBattleCommand.Cancel,
            _ => null
        };
        if (command is { } c)
            _session.Events.SubmitStarterCommand(view.ExecutionId, view.Revision, c);
        return true;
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
        if (!PresentSurf002(world, playerFacing, playerWalking))
        {
            BindWateringAvatar002();
            int playerElapsed = _campaignActorClocks[_avatar].Sample(world.Tick, playerFacing, playerWalking, continuingStep, running);
#if DEBUG
            _renderPlayerClock102 = playerElapsed;
#endif
            PoseCampaignActor(_avatar, _campaignActorDefinitions[_avatar], playerFacing, playerWalking || continuingStep, playerElapsed, running);
        }
        foreach (var pair in _npcs)
        {
            if (!pair.Value.Visible || _departingActorSprites008.Contains(pair.Key))
                continue;
            if (!_renderActors102.TryGetValue(pair.Key, out var actor))
                continue;
            var map = _session.Catalogue.Find(actor.Map)!;
            var definition = map.Objects.Single(o => o.LocalId == actor.LocalId);
            if (definition.BerryPlotId002.HasValue)
                continue;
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
            if (definition.LocalId == PokemonCenterMaintenance001.LocalId)
                pair.Value.ZIndex = (2 - PokemonCenterMaintenance001.SourceVisualPriority(map, definition)) * 10;
            var pose = ActorMovementPose008(actor.LocalId);
            bool idle = definition.MovementType.StartsWith("MOVEMENT_TYPE_WALK_IN_PLACE", StringComparison.Ordinal);
            var facing = pose?.Facing ?? actor.Facing;
            bool walking = pose?.Command.StartsWith("walk", StringComparison.Ordinal) == true || idle;
            int elapsed = _campaignActorClocks[pair.Value].Sample(world.Tick, facing, walking);
            PoseCampaignActor(pair.Value, asset, facing, walking, elapsed);
            if (pose?.Command == "nurse_joy_bow" && asset.GraphicsId == "OBJ_EVENT_GFX_NURSE")
            {
                int frame = PokemonCenterHealEffect005.NurseBowSourceFrame(pose.ElapsedTicks - 1);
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
        PresentBerryPlots002();
        var openingTruck = FindOpeningTruck008(world);
        PresentTruckStep008(world, moving, openingTruck);
        if (world.Map == "MAP_INSIDE_OF_TRUCK" && _session.Truck is { } sequence)
            _camera.Offset = new(sequence.Snapshot.CameraX, sequence.Snapshot.CameraY);
        else
            _camera.Offset = Vector2.Zero;
        _campaignDoors.Update(_session.Events?.Doors?.Poses ?? [], _nodes, _maps);
        _clockOverlay?.Present(_session.Events?.Clock.Snapshot, _session.PlayerGender);
        if (_session.Snapshot.Map == "MAP_INSIDE_OF_TRUCK")
            UpdateTruckDoor();
        float darkness = PendingCampaignTrainerWhiteout008() && !_battleVisual003.Busy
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
        var effects = (_session.Events?.Emotes ?? []).ToDictionary(e => $"{e.ExecutionId}:{e.ObjectId}:{e.StartTick}");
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
            var actor = effect.ObjectId == "PLAYER" ? _avatar : _npcs[effect.Map + ":" + effect.ObjectId];
            int height = _campaignActorDefinitions.TryGetValue(actor, out var d) ? d.Height : 32;
            icon.Position = actor.Position + new Vector2(0, -height / 2f - 16 + effect.OffsetY);
        }
        var healing = _session.Events?.PokemonCenterHeal005;
        if (_centerHeal005 is not null)
        {
            // Source effect coordinates use the nurse-counter view, with the
            // player's feet at 120,88. The Godot camera may clamp and center
            // a narrow map differently, so anchor to the original map cell.
            Vector2 origin = healing is null ? Vector2.Zero
                : Pixel(new(healing.Map, 7, 4)) - new Vector2(120, 88);
            _centerHeal005.Present(healing, origin);
        }
        string? battleMusic = CampaignBattleMusic005();
        _sourceSounds005?.Observe(_session, battleMusic);
        UpdateNativeCampaignDialogue();
        UpdateGrassFieldEffects001();
        UpdateLocationTitle008();
    }
    private SourceActorDefinition? FindCampaignActor(string symbol) =>
        _campaignActors!.Find(symbol) ?? _campaignAdditionalActors001?.Find(symbol) ?? _campaignActors002?.Find(symbol) ?? _campaignNorman002?.Find(symbol)
        ?? _campaignWaldaActors005?.Find(symbol) ?? _campaignRustboroActors005?.Find(symbol)
        ?? _campaignRivalMom008?.Find(symbol) ?? _campaignTruck008?.Find(symbol) ?? _installedActorArt?.Find(symbol);
    private bool PendingCampaignTrainerWhiteout008() =>
        _session.IsCampaign &&
        _session.Events is { IsActive: true, TrainerBattles: { Phase: TrainerCampaignPhase098.Lost, Request: { } request } } &&
        _session.Whiteout?.Owner != request.ExecutionId;

    private string? CampaignBattleMusic005()
    {
        var presentation = _battleVisual003.Sample;
        string? trainerId = CurrentTrainerSymbol003() ?? (presentation.Busy ? presentation.TrainerSymbol : null);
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
        if (PendingCampaignTrainerWhiteout008())
            return presentation.Busy && trainerMusic is not null ? trainerMusic : "MUS_DUMMY";
        if (_session.Whiteout is { Phase: "Warping" or "Arrival" } &&
            presentation.Event?.Kind is not BattleVisualKind003.Return)
            return "MUS_DUMMY";
        if (trainerMusic is not null && trainerPhase == TrainerCampaignPhase098.DefeatText)
            return _battleVisual003.Busy ? trainerMusic : "MUS_VICTORY_TRAINER";
        var raw = RawBattle003();
        if ((raw ?? presentation.Snapshot) is not { Player: not null, Opponent: not null } battle)
            return null;
        if (battle.Outcome == "Won" && (!presentation.Busy ||
            battle.CatchTutorial002 && _session.Events?.WallyTutorial002?.Phase == WallyTutorialPhase002.Experience ||
            raw is null && presentation.Event?.Kind is BattleVisualKind003.Outcome or BattleVisualKind003.Return))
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
    private Sprite2D? FindOpeningTruck008(TraversalSnapshot world)
    {
        if (world.Map != "MAP_LITTLEROOT_TOWN" || _session.Events?.Snapshot is not
            { Active: true, EventId: "LittlerootTown_EventScript_StepOffTruckMale" or "LittlerootTown_EventScript_StepOffTruckFemale" })
            return null;

        return _npcs.Values.FirstOrDefault(sprite => sprite.Visible &&
            _campaignActorDefinitions.GetValueOrDefault(sprite)?.GraphicsId == "OBJ_EVENT_GFX_TRUCK");
    }

    private void PresentTruckStep008(TraversalSnapshot world, TimedMovementPose? motion, Sprite2D? truck)
    {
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
