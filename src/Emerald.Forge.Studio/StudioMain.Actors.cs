using Emerald.Application;
using Emerald.Content;
using Emerald.Forge.Core;
using Godot;

namespace Emerald.Forge.Studio;

public sealed partial class StudioMain : Control
{
    private Button _placeTree = null!;
    private Button _placeRock = null!;
    private CheckButton _rockUsesTile = null!;
    private CheckButton _resetVisibility = null!;
    private Button _editActor = null!;
    private Button _editEvents = null!;
    private ConfirmationDialog _actorDialog = null!;
    private ScrollContainer _actorScroll = null!;
    private FileDialog _artChooser = null!;
    private LineEdit _actorId = null!;
    private LineEdit _actorFilter = null!;
    private ItemList _actorArtList = null!;
    private OptionButton _actorFacing = null!;
    private OptionButton _actorEvent = null!;
    private SpinBox _actorX = null!;
    private SpinBox _actorY = null!;
    private OptionButton _actorMovement = null!;
    private Control _actorMovementRanges = null!;
    private SpinBox _actorRangeX = null!, _actorRangeY = null!;
    private CheckButton _actorHasVisibility = null!, _actorVisibilityValue = null!;
    private LineEdit _actorVisibilityFlag = null!;
    private CheckButton _actorHasTrainerSight = null!;
    private OptionButton _actorSightTrainer = null!;
    private SpinBox _actorSightBadge = null!;
    private CheckBox _actorSightRunInteraction = null!;
    private SpinBox _actorSightRange = null!;
    private TextEdit _actorSightIntro = null!, _actorSightDefeat = null!;
    private TextEdit _actorDialogue = null!;
    private TextEdit _existingDialogue = null!;
    private Label _actorEventNote = null!;
    private TextureRect _actorSprite = null!;
    private Label _actorError = null!;
    private NativeActor? _editedActor;
    private string? _actorGraphics;
    private string? _actorCharacter;
    private string? _artworkRoot;
    private string[] _actorEventIds = [];
    private Dictionary<string, SourceActorDefinition>? _actorArt;
    private readonly Dictionary<(string, NativeFacing), ForgeImage> _actorFrames = [];
    private bool ActorDialogOpen => _actorDialog.Visible || _artChooser.Visible;

    private void BuildActorDialog()
    {
        _actorDialog = new ConfirmationDialog { Title = Tr("Map NPC"), OkButtonText = Tr("Apply"), DialogHideOnOk = false };
        AddChild(_actorDialog);
        var body = Column(6);
        _actorDialog.AddChild(body);
        _actorScroll = new ScrollContainer
        {
            FollowFocus = true, SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        body.AddChild(_actorScroll);
        var form = Column(6);
        form.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _actorScroll.AddChild(form);
        _actorId = new LineEdit();
        AddField(form, "Actor ID", _actorId);
        _actorX = Coordinate();
        _actorY = Coordinate();
        var position = Row(8);
        position.AddChild(_actorX);
        position.AddChild(_actorY);
        AddField(form, "Position (X, Y)", position);
        _actorFacing = FacingOptions();
        _actorFacing.ItemSelected += _ => RefreshActorSprite();
        AddField(form, "Initial facing", _actorFacing);
        BuildActorMovementFields(form);
        _actorHasVisibility = new CheckButton { Text = Tr("Use a flag-based visibility condition") };
        _actorHasVisibility.Toggled += visible =>
        {
            _actorVisibilityFlag.Visible = visible;
            _actorVisibilityValue.Visible = visible;
            _resetVisibility.Visible = visible;
        };
        form.AddChild(_actorHasVisibility);
        var visibility = Row(6);
        _actorVisibilityFlag = new LineEdit { MaxLength = 64, PlaceholderText = Tr("Visibility flag ID"), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        visibility.AddChild(_actorVisibilityFlag);
        _actorVisibilityValue = new CheckButton { Text = Tr("Flag set"), ButtonPressed = true };
        visibility.AddChild(_actorVisibilityValue);
        _resetVisibility = new CheckButton { Text = Tr("Reset on map exit") };
        visibility.AddChild(_resetVisibility);
        form.AddChild(visibility);
        _actorHasTrainerSight = new CheckButton { Text = Tr("Enable trainer sight") };
        _actorHasTrainerSight.Toggled += visible => SetTrainerSightFieldsVisible(visible);
        form.AddChild(_actorHasTrainerSight);
        _actorSightTrainer = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        AddField(form, "Trainer definition", _actorSightTrainer);
        _actorSightRange = new SpinBox { MinValue = 1, MaxValue = 8, Step = 1 };
        AddField(form, "Sight range", _actorSightRange);
        _actorSightBadge = new SpinBox { MinValue = 0, MaxValue = 8, Step = 1 };
        AddField(form, "Stop challenges after badge (0 = never)", _actorSightBadge);
        _actorSightRunInteraction = new CheckBox();
        AddField(form, "Run interaction after victory", _actorSightRunInteraction);
        _actorSightIntro = TrainerSightDialogue("Optional battle introduction");
        AddField(form, "Trainer intro", _actorSightIntro);
        _actorSightDefeat = TrainerSightDialogue("Defeat dialogue");
        AddField(form, "Post-battle dialogue", _actorSightDefeat);
        _actorEvent = new OptionButton();
        _actorEvent.ItemSelected += _ => RefreshActorDialogue();
        AddField(form, "Event", _actorEvent);
        _actorDialogue = new TextEdit { PlaceholderText = Tr("Enter the NPC's dialogue"), CustomMinimumSize = new Vector2(0, 60), WrapMode = TextEdit.LineWrappingMode.Boundary };
        form.AddChild(_actorDialogue);
        _existingDialogue = new TextEdit
        {
            CustomMinimumSize = new Vector2(0, 76),
            WrapMode = TextEdit.LineWrappingMode.Boundary
        };
        form.AddChild(_existingDialogue);
        _actorEventNote = TextLabel("", 12, StudioTheme.Muted);
        _actorEventNote.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        form.AddChild(_actorEventNote);

        var tools = Row(8);
        _actorFilter = new LineEdit { PlaceholderText = Tr("Filter sprites…"), ClearButtonEnabled = true, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _actorFilter.TextChanged += _ => RefreshActorList();
        tools.AddChild(_actorFilter);
        Command(tools, "Artwork folder…", () => _artChooser.PopupCentered(new Vector2I(780, 520)), "Choose a local Emerald Engine checkout.");
        form.AddChild(tools);
        _actorArtList = new ItemList { CustomMinimumSize = new Vector2(0, 155), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _actorArtList.ItemSelected += index =>
        {
            string selected = _actorArtList.GetItemMetadata((int)index).AsString();
            _actorCharacter = selected.StartsWith("character:", StringComparison.Ordinal) ? selected[10..] : null;
            _actorGraphics = _actorCharacter is null ? selected : null;
            RefreshActorSprite();
        };
        var graphics = Row(8);
        graphics.AddChild(_actorArtList);
        _actorSprite = new TextureRect
        {
            CustomMinimumSize = new Vector2(96, 96), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, TextureFilter = TextureFilterEnum.Nearest
        };
        graphics.AddChild(_actorSprite);
        form.AddChild(graphics);
        _rockUsesTile = new CheckButton { Text = Tr("Use selected palette tile for rock obstacle") };
        form.AddChild(_rockUsesTile);
        _actorError = FormError(body);
        _actorDialog.GetOkButton().Pressed += () => ApplyObjectForm(_actorDialog, _actorError, SaveActor);
        _actorDialog.AddButton(Tr("Remove NPC"), true, "remove");
        _placeTree = _actorDialog.AddButton(Tr("Place Cut tree"), true, "cut-tree");
        _placeRock = _actorDialog.AddButton(Tr("Place rock obstacle"), true, "rock");
        _actorDialog.CustomAction += action =>
        {
            if (action == "cut-tree" && _editedActor is null && ActiveMap is { } current)
            {
                ApplyObjectForm(_actorDialog, _actorError, () => CommitObject(ForgeWorkspace.PlaceCutTree(
                    _source!.Project, current.Id, _actorId.Text.Trim(), new((int)_actorX.Value, (int)_actorY.Value))));
                return;
            }
            if (action == "rock" && _editedActor is null && ActiveMap is { } rockMap)
            {
                ApplyObjectForm(_actorDialog, _actorError, () => CommitObject(ForgeWorkspace.PlaceRockObstacle(
                    _source!.Project, rockMap.Id, _actorId.Text.Trim(), new((int)_actorX.Value, (int)_actorY.Value),
                    graphics: _rockUsesTile.ButtonPressed ? null : _actorGraphics,
                    tile: _rockUsesTile.ButtonPressed ? _selectedTile : null)));
                return;
            }
            if (action != "remove" || _editedActor is not { } actor || ActiveMap is not { } map) return;
            ApplyObjectForm(_actorDialog, _actorError, () => CommitObject(ForgeWorkspace.RemoveActor(_source!.Project, map.Id, actor.Id)));
        };

        _artChooser = new FileDialog { Title = Tr("Choose a local game checkout"), Access = FileDialog.AccessEnum.Filesystem, FileMode = FileDialog.FileModeEnum.OpenDir };
        _artChooser.DirSelected += path => TryWork(() =>
        {
            LoadArtwork(path);
            RefreshActorList();
            RefreshActorSprite();
            RenderCurrent();
        });
        AddChild(_artChooser);
    }

    private void UpdateObjectCommands()
    {
        _editActor.Visible = ActiveMap is not null && _inspected is not null;
        _editEvents.Visible = ActiveMap is not null;
        UpdateLinkCommands();
    }

    private void ShowActor()
    {
        if (ActiveMap is not { } map || _inspected is not { } point) return;
        _editedActor = map.Actors.FirstOrDefault(actor => actor.At == point);
        _actorId.Text = _editedActor?.Id ?? NewActorId(map);
        _actorX.MaxValue = map.Width - 1;
        _actorY.MaxValue = map.Height - 1;
        _actorX.Value = point.X;
        _actorY.Value = point.Y;
        _actorFacing.Select(_actorFacing.GetItemIndex((int)(_editedActor?.Facing ?? NativeFacing.Down)));
        var movement = _editedActor?.Movement;
        _actorMovement.Select(_actorMovement.GetItemIndex(movement is null ? 0 : (int)movement.Kind + 1));
        _actorRangeX.Value = movement?.RangeX ?? 0;
        _actorRangeY.Value = movement?.RangeY ?? 0;
        RefreshActorMovementFields();
        _actorHasVisibility.SetPressedNoSignal(_editedActor?.VisibleWhen is not null);
        _actorVisibilityFlag.Text = _editedActor?.VisibleWhen?.Flag ?? "";
        _actorVisibilityValue.SetPressedNoSignal(_editedActor?.VisibleWhen?.Value ?? true);
        _actorVisibilityFlag.Visible = _actorHasVisibility.ButtonPressed;
        _actorVisibilityValue.Visible = _actorHasVisibility.ButtonPressed;
        _resetVisibility.Visible = _actorHasVisibility.ButtonPressed;
        _resetVisibility.SetPressedNoSignal(_editedActor?.VisibleWhen?.ResetOnExit ?? false);
        _placeTree.Visible = _editedActor is null;
        _placeRock.Visible = _editedActor is null;
        _rockUsesTile.Visible = _editedActor is null && map.CampaignBase is null;
        _rockUsesTile.SetPressedNoSignal(false);
        _actorHasTrainerSight.SetPressedNoSignal(_editedActor?.TrainerSight is not null);
        _actorSightTrainer.Clear();
        foreach (NativeTrainerDefinition trainer in _source?.Project.Trainers ?? [])
        {
            int index = _actorSightTrainer.ItemCount;
            _actorSightTrainer.AddItem($"{trainer.ClassName} {trainer.Name} · {trainer.Id}");
            _actorSightTrainer.SetItemMetadata(index, trainer.Id);
            if (trainer.Id == _editedActor?.TrainerSight?.Trainer) _actorSightTrainer.Select(index);
        }
        if (_actorSightTrainer.Selected < 0 && _actorSightTrainer.ItemCount > 0) _actorSightTrainer.Select(0);
        _actorSightBadge.Value = _editedActor?.TrainerSight?.StopAfterBadge ?? 0;
        _actorSightRunInteraction.ButtonPressed = _editedActor?.TrainerSight?.RunInteractionAfterVictory ?? false;
        _actorSightRange.Value = _editedActor?.TrainerSight?.Range ?? 1;
        _actorSightIntro.Text = DisplayTrainerSightText(_editedActor?.TrainerSight?.Intro);
        _actorSightDefeat.Text = DisplayTrainerSightText(_editedActor?.TrainerSight?.Defeat);
        SetTrainerSightFieldsVisible(_actorHasTrainerSight.ButtonPressed);
        _actorGraphics = _editedActor?.CampaignGraphics;
        _actorCharacter = _editedActor?.Sprite;
        _actorEventIds = map.Events.Select(entry => entry.Id).Order(StringComparer.Ordinal).ToArray();
        _actorEvent.Clear();
        _actorEvent.AddItem(Tr("New dialogue"));
        foreach (string id in _actorEventIds) _actorEvent.AddItem(id);
        _actorEvent.Select(Array.IndexOf(_actorEventIds, _editedActor?.Event) + 1);
        _actorDialogue.Clear();
        _existingDialogue.Text = DialogueForThisActor() ?? "";
        RefreshActorDialogue();
        _actorFilter.Clear();
        _actorError.Text = "";
        EnsureArtwork();
        RefreshActorList();
        RefreshActorSprite();
        _actorDialog.PopupCenteredClamped(new Vector2I(620, 790));
        _actorId.GrabFocus();
        _actorScroll.ScrollVertical = 0;
    }

    private string? DialogueForThisActor()
    {
        if (ActiveMap is not { } map || _editedActor is not { } actor || _actorEvent.Selected <= 0 ||
            _actorEventIds[_actorEvent.Selected - 1] != actor.Event)
            return null;
        // Una edición en la ficha de un NPC no debe cambiar lo que dice otro ni lo que dispara una casilla.
        if (map.Actors.Any(other => other.Id != actor.Id && other.Event == actor.Event) ||
            map.StepTriggers?.Any(trigger => trigger.Event == actor.Event) == true)
            return null;
        var entry = map.Events.FirstOrDefault(item => item.Id == actor.Event);
        return entry?.Actions is [SayAction dialogue] ? EditableDialogue(dialogue.Text, entry.CampaignDialogue) : null;
    }

    private void RefreshActorDialogue()
    {
        _actorDialogue.Visible = _actorEvent.Selected == 0;
        _existingDialogue.Visible = DialogueForThisActor() is not null;
        _actorEventNote.Text = _actorDialogue.Visible || _existingDialogue.Visible
            ? Tr("Use a blank line between pages.")
            : Tr("Use Events… to inspect linked scripts or edit shared dialogue.");
    }

    private void SetTrainerSightFieldsVisible(bool visible)
    {
        _actorSightTrainer.GetParent<Control>().Visible = visible;
        _actorSightBadge.GetParent<Control>().Visible = visible;
        _actorSightRange.GetParent<Control>().Visible = visible;
        _actorSightIntro.GetParent<Control>().Visible = visible;
        _actorSightRunInteraction.GetParent<Control>().Visible = visible;
        _actorSightDefeat.GetParent<Control>().Visible = visible;
    }

    private void BuildActorMovementFields(VBoxContainer form)
    {
        _actorMovement = new OptionButton();
        _actorMovement.AddItem(Tr("Default (stationary)"), 0);
        foreach (NativeActorMovementKind kind in Enum.GetValues<NativeActorMovementKind>())
            _actorMovement.AddItem(MovementName(kind), (int)kind + 1);
        _actorMovement.ItemSelected += _ => RefreshActorMovementFields();
        AddField(form, "Movement", _actorMovement);
        var ranges = Row(8);
        _actorRangeX = MovementRange("Horizontal range in tiles", ranges);
        _actorRangeY = MovementRange("Vertical range in tiles", ranges);
        AddField(form, "Range (X, Y)", ranges);
        _actorMovementRanges = ranges.GetParent<Control>();
    }

    private SpinBox MovementRange(string tooltip, HBoxContainer row)
    {
        var range = new SpinBox
        {
            MinValue = 0, MaxValue = 15, Step = 1, TooltipText = Tr(tooltip), SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        row.AddChild(range);
        return range;
    }

    private NativeActorMovementKind? ActorMovementKind => _actorMovement.GetSelectedId() is > 0 and var id
        ? (NativeActorMovementKind)(id - 1) : null;

    private void RefreshActorMovementFields() => _actorMovementRanges.Visible = ActorMovementKind is
        NativeActorMovementKind.WanderAround or NativeActorMovementKind.WanderHorizontal or NativeActorMovementKind.WanderVertical or
        NativeActorMovementKind.WalkSequenceDownRightUpLeft or NativeActorMovementKind.WalkSequenceDownLeftUpRight;

    private NativeActorMovement? ReadActorMovement()
    {
        if (ActorMovementKind is not { } kind) return null;
        return _actorMovementRanges.Visible ? new(kind, (int)_actorRangeX.Value, (int)_actorRangeY.Value) : new(kind);
    }

    private string MovementName(NativeActorMovementKind kind) => Tr(kind switch
    {
        NativeActorMovementKind.Stationary => "Stationary",
        NativeActorMovementKind.LookAround => "Look around",
        NativeActorMovementKind.FaceDownAndUp => "Face down or up",
        NativeActorMovementKind.FaceLeftAndRight => "Face left or right",
        NativeActorMovementKind.FaceUpAndLeft => "Face up or left",
        NativeActorMovementKind.FaceUpAndRight => "Face up or right",
        NativeActorMovementKind.FaceDownAndLeft => "Face down or left",
        NativeActorMovementKind.FaceDownAndRight => "Face down or right",
        NativeActorMovementKind.FaceDownLeftAndRight => "Face down, left or right",
        NativeActorMovementKind.FaceDownUpAndRight => "Face down, up or right",
        NativeActorMovementKind.RotateClockwise => "Rotate clockwise",
        NativeActorMovementKind.RotateCounterclockwise => "Rotate counterclockwise",
        NativeActorMovementKind.WanderAround => "Wander within bounds",
        NativeActorMovementKind.WanderHorizontal => "Wander horizontally",
        NativeActorMovementKind.WanderVertical => "Wander vertically",
        NativeActorMovementKind.WalkSequenceDownRightUpLeft => "Patrol down → right → up → left",
        NativeActorMovementKind.WalkSequenceDownLeftUpRight => "Patrol down → left → up → right",
        _ => kind.ToString()
    });

    private TextEdit TrainerSightDialogue(string placeholder) => new()
    {
        PlaceholderText = Tr(placeholder), TooltipText = Tr("Use a blank line between dialogue pages."),
        WrapMode = TextEdit.LineWrappingMode.Boundary, CustomMinimumSize = new Vector2(0, 58)
    };

    private static string DisplayTrainerSightText(string? text) => (text ?? "").Replace("\f", "\n\n", StringComparison.Ordinal);

    private static string? ReadTrainerSightText(TextEdit field, string? previous)
    {
        if (field.Text == DisplayTrainerSightText(previous)) return previous;
        string text = field.Text.Trim();
        return text.Length == 0 ? null : text.Replace("\n\n", "\f", StringComparison.Ordinal);
    }

    private static string NewActorId(NativeMap map)
    {
        string id = "npc-1";
        for (int n = 2; map.Actors.Any(actor => actor.Id == id); n++) id = $"npc-{n}";
        return id;
    }

    private void EnsureArtwork()
    {
        if (_actorArt is not null) return;
        var starts = new[] { _legacyRoot, _source is { } source ? Path.GetDirectoryName(source.Path) : null,
            Directory.GetCurrentDirectory(), Path.GetDirectoryName(OS.GetExecutablePath()) };
        foreach (string? start in starts)
        for (var dir = start is null ? null : new DirectoryInfo(start); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "src", "Emerald.Godot", "project.godot")) ||
                File.Exists(Path.Combine(dir.FullName, "ActorsCampaign001", "catalog.json")))
            {
                LoadArtwork(dir.FullName);
                return;
            }
    }

    private void LoadArtwork(string path)
    {
        var art = GameArtwork.ListActors(path);
        if (art.Count == 0) throw new InvalidDataException(Tr("No campaign actor graphics were found in this folder."));
        _artworkRoot = path;
        _actorArt = art.ToDictionary(actor => actor.GraphicsId, StringComparer.Ordinal);
        _actorFrames.Clear();
    }

    private void RefreshActorList()
    {
        _actorArtList.Clear();
        string filter = _actorFilter.Text.Trim().Replace(' ', '_');
        foreach (var character in _source?.Project.CharacterSprites ?? [])
        {
            if (!character.Id.Contains(filter, StringComparison.OrdinalIgnoreCase)) continue;
            int index = _actorArtList.AddItem(character.Id + " · " + Tr("Project"));
            _actorArtList.SetItemMetadata(index, "character:" + character.Id);
            _actorArtList.SetItemTooltip(index, character.Image);
            if (character.Id == _actorCharacter) _actorArtList.Select(index);
        }
        foreach (var actor in _actorArt?.Values ?? Enumerable.Empty<SourceActorDefinition>())
        {
            if (!actor.GraphicsId.Contains(filter, StringComparison.OrdinalIgnoreCase)) continue;
            string name = actor.GraphicsId.Replace("OBJ_EVENT_GFX_", "", StringComparison.Ordinal).Replace('_', ' ');
            int index = _actorArtList.AddItem(name);
            _actorArtList.SetItemMetadata(index, actor.GraphicsId);
            _actorArtList.SetItemTooltip(index, actor.GraphicsId);
            if (actor.GraphicsId == _actorGraphics) _actorArtList.Select(index);
        }
        if (_actorArtList.ItemCount == 0)
            _actorArtList.SetItemDisabled(_actorArtList.AddItem(_actorArt is null ? Tr("Choose an artwork folder to browse sprites.") : Tr("No matching sprites.")), true);
    }

    private void RefreshActorSprite()
    {
        _actorSprite.Texture = null;
        if (_actorGraphics is null && _actorCharacter is null) return;
        TryWork(() =>
        {
            var facing = (NativeFacing)_actorFacing.GetSelectedId();
            var frame = _actorCharacter is { } character ? ForgeWorkspace.CharacterFrame(_source!, character, facing) :
                ActorFrame(_actorGraphics!, facing);
            if (frame is null) return;
            using Image pixels = Image.CreateFromData(frame.Width, frame.Height, false, Image.Format.Rgba8, frame.Rgba);
            _actorSprite.Texture = ImageTexture.CreateFromImage(pixels);
        });
    }

    private ForgeImage? PreviewActor(NativeActor actor)
    {
        if (actor.CampaignGraphics is not { } id) return null;
        try
        {
            EnsureArtwork();
            return ActorFrame(id, actor.Facing);
        }
        catch (Exception error) when (IsWorkspaceError(error)) { return null; }
    }

    private ForgeImage? ActorFrame(string id, NativeFacing facing)
    {
        if (_actorFrames.TryGetValue((id, facing), out var frame)) return frame;
        if (_artworkRoot is not { } root || _actorArt?.GetValueOrDefault(id) is not { } definition) return null;
        return _actorFrames[(id, facing)] = GameArtwork.ActorFrame(root, definition, facing);
    }

    private void SaveActor()
    {
        if (_source is not { } source || ActiveMap is not { } map) return;
        string id = _actorId.Text.Trim();
        if (_editedActor is null && map.Actors.Any(actor => actor.Id.Equals(id, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException(Tr("An actor already uses that ID."));
        string? sprite = _actorGraphics;
        string? tile = sprite is null && _actorCharacter is null ? _editedActor?.Tile : null;
        if (sprite is null && tile is null && _actorCharacter is null) throw new ArgumentException(Tr("Choose a sprite."));
        NativeProject edit = source.Project;
        string eventId;
        if (_actorEvent.Selected == 0)
        {
            string dialogue = _actorDialogue.Text.Trim();
            if (dialogue.Length == 0) throw new ArgumentException(Tr("Enter dialogue or select an existing event."));
            string root = id + "-talk";
            eventId = root;
            for (int n = 2; map.Events.Any(entry => entry.Id == eventId); n++) eventId = $"{root}-{n}";
            edit = ForgeWorkspace.PutEvent(edit, map.Id, new(eventId, [new SayAction(ForgeWorkspace.DialoguePages(dialogue))]));
        }
        else
        {
            eventId = _actorEventIds[_actorEvent.Selected - 1];
            if (DialogueForThisActor() is { } current && _existingDialogue.Text != current)
                edit = ForgeWorkspace.SetDialogue(edit, map.Id, eventId, "0", _existingDialogue.Text);
        }
        NativeTrainerSight? trainerSight = null;
        if (_actorHasTrainerSight.ButtonPressed)
        {
            int selected = _actorSightTrainer.Selected;
            if (selected < 0) throw new ArgumentException(Tr("Choose a project trainer definition."));
            string trainerId = _actorSightTrainer.GetItemMetadata(selected).AsString();
            trainerSight = new NativeTrainerSight(trainerId, (byte)_actorSightRange.Value,
                ReadTrainerSightText(_actorSightDefeat, _editedActor?.TrainerSight?.Defeat) ?? "",
                ReadTrainerSightText(_actorSightIntro, _editedActor?.TrainerSight?.Intro),
                _actorSightBadge.Value == 0 ? null : (int)_actorSightBadge.Value, _actorSightRunInteraction.ButtonPressed);
        }
        NativePoint at = new((int)_actorX.Value, (int)_actorY.Value);
        var facing = (NativeFacing)_actorFacing.GetSelectedId();
        var actor = (_editedActor ?? new NativeActor(id, at, facing, tile, eventId)) with
        {
            Id = id, At = at, Facing = facing, Tile = tile, Event = eventId,
            CampaignGraphics = sprite,
            Sprite = _actorCharacter,
            TrainerSight = trainerSight,
            Movement = ReadActorMovement(),
            VisibleWhen = _actorHasVisibility.ButtonPressed
                ? new NativeActorVisibility(_actorVisibilityFlag.Text.Trim(), _actorVisibilityValue.ButtonPressed)
                    { ResetOnExit = _resetVisibility.ButtonPressed }
                : null
        };
        CommitObject(ForgeWorkspace.PutActor(edit, map.Id, actor, _editedActor?.Id));
    }

    private static SpinBox Coordinate() => new() { MinValue = 0, MaxValue = 255, Step = 1, CustomMinimumSize = new Vector2(86, 0) };

    private OptionButton FacingOptions()
    {
        var picker = new OptionButton();
        foreach (var facing in Enum.GetValues<NativeFacing>()) picker.AddItem(Tr(facing.ToString()), (int)facing);
        return picker;
    }

    private Label FormError(VBoxContainer form)
    {
        var label = TextLabel("", 12, StudioTheme.Error);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        form.AddChild(label);
        return label;
    }

    private void ApplyObjectForm(Window dialog, Label issue, Action edit)
    {
        try
        {
            edit();
            dialog.Hide();
        }
        catch (Exception error) when (IsWorkspaceError(error))
        {
            issue.Text = error is NativeContentException content
                ? $"{_source?.Project.Id} · {content.Diagnostics[0].Location} · {content.Diagnostics[0].Message}"
                : error.Message;
        }
    }

    private void CommitObject(NativeProject project)
    {
        var diagnostics = ForgeWorkspace.Validate(_source! with { Project = project });
        if (diagnostics.Count > 0) throw new NativeContentException(diagnostics);
        Commit(project);
    }
}
