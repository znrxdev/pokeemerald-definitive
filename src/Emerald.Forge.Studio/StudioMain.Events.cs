using System.Text;
using Emerald.Content;
using Emerald.Core;
using Emerald.Forge.Core;
using Godot;

namespace Emerald.Forge.Studio;

public sealed partial class StudioMain
{
    private string WalkDistance(MoveActorAction move)
    {
        int length = move.Segments.Sum(step => step.Tiles);
        return length == 1 ? Tr("1 tile") : Tr("{0} tiles").FormatWith(length);
    }

    private enum EventActionKind
    {
        GivePokemon, NicknamePokemon, ChoosePokemon, WildBattle, CameraMove, CameraFocus, CameraRestore, PositionActor, Door, FadeScreen, Transfer, Dialogue, CloseDialogue, SetFlag, CheckFlag, SetVariable, CheckVariable, CheckFacing,
        FaceActor, FacePlayer, RestoreFacing, Emote, MoveActor, ParallelMovement, Wait, SetActorVisible, SceneMusic,
        TrainerBattle, CheckTrainerDefeated, GiveItem, HealParty, EndEvent, Condition, RemoveItem, PayMoney, ExchangeItem, CampaignBattle, JumpLedge, AwardBadge, CheckAvatar, CheckStarter, Choice, ChooseStarter, CampaignMessage, CampaignWarp, UnlockPokedex, Fanfare, WaitFanfare, EditTrend, DayCare
    }

    private ConfirmationDialog _eventDialog = null!;
    private ItemList _eventPicker = null!, _eventActionList = null!;
    private LineEdit _eventId = null!;
    private OptionButton _eventActionType = null!;
    private VBoxContainer _eventProperties = null!;
    private ScrollContainer _eventPropertiesScroll = null!;
    private Label _eventBranchLabel = null!, _eventNotice = null!;
    private Button _eventNew = null!, _eventRemove = null!, _eventBack = null!, _eventUp = null!, _eventDown = null!,
        _eventDeleteAction = null!, _eventAddAction = null!, _eventStepTriggers = null!;
    private MenuButton _eventTemplate = null!;
    private NativeEvent? _eventOriginal;
    private NativeAction[] _eventDraft = [];
    private readonly List<EventBranch> _eventBranches = [];
    private bool _eventDraftChanged;

    private bool EventDialogOpen => _eventDialog?.Visible == true;
    private string? OriginalEventId => _eventOriginal?.Id;

    private static string EditableDialogue(string text, string? campaignDialogue)
    {
        if (campaignDialogue is not null)
            text = text.Replace(@"\n", "\n", StringComparison.Ordinal).Replace(@"\p", "\f", StringComparison.Ordinal);
        return text.Replace("\f", "\n\n", StringComparison.Ordinal);
    }

    private void BuildEventDialog()
    {
        _eventDialog = new ConfirmationDialog
        {
            Title = Tr("Map events"), OkButtonText = Tr("Apply event"), DialogHideOnOk = false
        };
        _eventDialog.Confirmed += ApplyEventDraft;
        var columns = Row(14);

        var navigation = Column(7);
        navigation.CustomMinimumSize = new Vector2(215, 0);
        navigation.AddChild(TextLabel("Events on this map", 14, StudioTheme.Muted));
        _eventPicker = new ItemList { SizeFlagsVertical = SizeFlags.ExpandFill };
        _eventPicker.ItemSelected += index => SelectEvent(EventPickerId((int)index));
        navigation.AddChild(_eventPicker);
        _eventNew = Command(navigation, "New event", () => SelectEvent(null), "Create an event for this map");
        Command(navigation, "Reset draft", ResetEventDraft, "Discard edits to the current event");
        _eventRemove = Command(navigation, "Remove event", RemoveEventDraft, "Remove an event with no actor using it");
        columns.AddChild(Panel(navigation, StudioTheme.Panel));

        var editor = Column(8);
        editor.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _eventId = EventIdInput("");
        _eventId.PlaceholderText = Tr("e.g. creekside-guide");
        _eventId.TextChanged += _ => _eventDraftChanged = true;
        AddField(editor, "Event ID", _eventId);
        BuildActivationControls(editor);

        var branch = Row(8);
        _eventBack = Command(branch, "‹ Parent actions", ExitEventBranch, "Go back to the parent action list");
        _eventBranchLabel = TextLabel("Actions", 14, StudioTheme.Accent);
        _eventBranchLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        branch.AddChild(_eventBranchLabel);
        _eventTemplate = new MenuButton { Text = Tr("Start from template…") };
        string[] templates = ["Dialogue", "Conditional dialogue", "One-time item reward", "Repeatable healing"];
        for (int i = 0; i < templates.Length; i++) _eventTemplate.GetPopup().AddItem(Tr(templates[i]), i);
        _eventTemplate.GetPopup().IdPressed += id => LoadEventTemplate((int)id);
        branch.AddChild(_eventTemplate);
        _eventStepTriggers = Command(branch, "Step triggers…", ShowStepTriggers, "Edit coordinate triggers that start map events.");
        editor.AddChild(branch);

        _eventActionList = new ItemList
        {
            SizeFlagsVertical = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 126)
        };
        _eventActionList.ItemSelected += index => ShowEventActionForm((int)index);
        editor.AddChild(Panel(_eventActionList, StudioTheme.Page, 6, 5));
        _eventActionList.GetParent<PanelContainer>().SizeFlagsVertical = SizeFlags.ExpandFill;

        var tools = Row(6);
        _eventActionType = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        foreach (EventActionKind kind in Enum.GetValues<EventActionKind>())
            _eventActionType.AddItem(EventActionName(kind), (int)kind);
        tools.AddChild(_eventActionType);
        _eventAddAction = Command(tools, "Add", AddEventAction, "Append an action to this list");
        _eventUp = Command(tools, "↑", () => MoveEventAction(-1), "Move selected action earlier");
        _eventDown = Command(tools, "↓", () => MoveEventAction(1), "Move selected action later");
        _eventDeleteAction = Command(tools, "Remove", DeleteEventAction, "Remove the selected action");
        editor.AddChild(tools);

        _eventPropertiesScroll = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, CustomMinimumSize = new Vector2(0, 158)
        };
        _eventProperties = Column(7);
        _eventProperties.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _eventPropertiesScroll.AddChild(_eventProperties);
        editor.AddChild(Panel(_eventPropertiesScroll, StudioTheme.Panel));
        _eventNotice = TextLabel("", 12, StudioTheme.Error);
        _eventNotice.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        editor.AddChild(_eventNotice);
        columns.AddChild(editor);

        _eventDialog.AddChild(columns);
        AddChild(_eventDialog);
        BuildStepTriggerDialog();
    }

    private string EventPickerId(int row) => _eventPicker.GetItemMetadata(row).AsString();

    private void ShowEvents() =>
        ShowEvent(ActiveMap?.Actors.FirstOrDefault(actor => actor.At == _inspected)?.Event);

    private void ShowEvent(string? eventId)
    {
        if (ActiveMap is not { } map) return;
        _eventPicker.Clear();
        string prefix = map.CampaignBase + "_EventScript_";
        foreach (var entry in map.Events.OrderBy(item => item.Id, StringComparer.Ordinal))
        {
            string label = map.CampaignBase is not null && entry.Id.StartsWith(prefix, StringComparison.Ordinal)
                ? entry.Id[prefix.Length..] : entry.Id;
            int row = _eventPicker.AddItem(label);
            _eventPicker.SetItemMetadata(row, entry.Id);
            _eventPicker.SetItemTooltip(row, entry.Id);
        }
        ResetEventDraft(eventId ?? map.Events.FirstOrDefault()?.Id);
        _eventDialog.PopupCentered(new Vector2I(986, 633));
        if (_eventOriginal is null)
            _eventId.GrabFocus();
    }

    private void SelectEvent(string? id)
    {
        if (id == OriginalEventId)
            return;
        if (_eventDraftChanged)
        {
            SelectCurrentEvent();
            EventError(Tr("Apply or reset the current draft before opening another event."));
            return;
        }
        ResetEventDraft(id);
        if (id is null) _eventId.GrabFocus();
    }

    private void ResetEventDraft() => ResetEventDraft(OriginalEventId);

    private void ResetEventDraft(string? id)
    {
        NativeEvent? entry = ActiveMap?.Events.FirstOrDefault(item => item.Id == id);
        _eventOriginal = entry;
        ResetActivationControls(entry);
        _eventId.Text = entry?.Id ?? "";
        _eventId.Editable = entry is null;
        _eventId.TooltipText = entry is null ? Tr("Stable ID for this map") : Tr("Existing event IDs stay stable.");
        _eventDraft = entry?.Actions ?? [];
        _eventDraftChanged = false;
        _eventBranches.Clear();
        SelectCurrentEvent();
        EventError("");
        RefreshEventActions();
    }

    private void SelectCurrentEvent()
    {
        _eventPicker.DeselectAll();
        for (int i = 0; i < _eventPicker.ItemCount; i++)
            if (EventPickerId(i) == OriginalEventId)
                _eventPicker.Select(i);
        _eventNew.Disabled = _eventOriginal is null;
        var assigned = ActiveMap?.Actors.Where(actor => actor.Event == OriginalEventId).Select(actor => actor.Id).ToArray() ?? [];
        var triggers = ActiveMap?.StepTriggers?.Where(trigger => trigger.Event == OriginalEventId).Select(trigger => trigger.Id).ToArray() ?? [];
        if (_eventOriginal?.Story?.Step is { } step)
            triggers = [.. triggers, .. step.Tiles().Select(tile => $"({tile.X}, {tile.Y})")];
        _eventRemove.Disabled = _eventOriginal is null || assigned.Length > 0 || triggers.Length > 0;
        _eventRemove.TooltipText = triggers.Length > 0
            ? Tr("Used by step triggers {0}. Reassign them before removing the event.").FormatWith(string.Join(", ", triggers))
            : assigned.Length > 0
                ? Tr("Used by {0}. Reassign these actors before removing it.").FormatWith(string.Join(", ", assigned))
                : Tr("Remove an unused event");
    }

    private void ApplyEventDraft()
    {
        if (!_eventDraftChanged && _eventOriginal is not null)
        {
            _eventDialog.Hide();
            return;
        }
        string id = _eventId.Text.Trim();
        ChangeEvents((project, map) =>
        {
            if (!(_eventOriginal?.Story is null ? NativeContentValidation.IsId(id) : NativeContentValidation.IsCampaignId(id)))
                throw new ArgumentException(Tr("Start the event ID with a letter. Use ASCII letters, digits, underscores or hyphens."));
            if (_eventOriginal is null && map.Events.Any(item => item.Id.Equals(id, StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException(Tr("This map already contains event ID '{0}'.").FormatWith(id));
            if (_eventDraft.Length == 0)
                throw new ArgumentException(Tr("Add at least one action."));
            var entry = _eventOriginal is null ? new NativeEvent(id, _eventDraft)
                : _eventOriginal with { Actions = _eventDraft };
            return ForgeWorkspace.PutEvent(project, map.Id, ApplyActivation(entry));
        });
    }

    private void RemoveEventDraft()
    {
        if (OriginalEventId is not { } id)
            return;
        if (_eventDraftChanged)
        {
            EventError(Tr("Reset the draft before removing this event."));
            return;
        }
        ChangeEvents((project, map) => ForgeWorkspace.RemoveEvent(project, map.Id, id));
    }

    private void ChangeEvents(Func<NativeProject, NativeMap, NativeProject> change)
    {
        if (_source is not { } source || ActiveMap is not { } map) return;
        try
        {
            NativeProject draft = change(source.Project, map);
            var diagnostics = ForgeWorkspace.Validate(source with { Project = draft });
            if (diagnostics.Count > 0)
            {
                var before = ForgeWorkspace.Validate(source);
                var introduced = diagnostics.Where(item => !before.Contains(item) ||
                    item.Location.StartsWith($"maps/{map.Id}/events/", StringComparison.Ordinal)).ToArray();
                if (introduced.Length > 0) throw new NativeContentException(introduced);
            }
            Commit(draft);
            _eventDialog.Hide();
        }
        catch (NativeContentException error)
        {
            var first = error.Diagnostics[0];
            EventError($"{source.Project.Id} · {first.Location} · {first.Message}");
        }
        catch (Exception error) when (IsWorkspaceError(error))
        {
            EventError(error.Message);
        }
    }

    private void EventError(string message)
    {
        _eventNotice.Text = message;
        _eventNotice.TooltipText = message;
    }

    private NativeAction[] CurrentEventActions()
    {
        NativeAction[] actions = _eventDraft;
        foreach (EventBranch step in _eventBranches) actions = EventBranchActions(actions[step.Action], step.Kind, step.OptionId);
        return actions;
    }

    private void SetEventActions(NativeAction[] actions)
    {
        _eventDraft = ForgeWorkspace.ReplaceEventActions(_eventDraft, _eventBranches, actions);
        _eventDraftChanged = true;
        EventError("");
    }

    private static NativeAction[] EventBranchActions(NativeAction action, EventBranchKind branch, string? optionId = null) =>
        ForgeWorkspace.EventBranchActions(action, branch, optionId) ?? throw new InvalidOperationException("Invalid event branch.");

    private void EnterEventBranch(int action, EventBranchKind kind, string? optionId = null)
    {
        _eventBranches.Add(new(action, kind, optionId));
        RefreshEventActions();
    }

    private void ExitEventBranch()
    {
        if (_eventBranches.Count == 0) return;
        int action = _eventBranches[^1].Action;
        _eventBranches.RemoveAt(_eventBranches.Count - 1);
        RefreshEventActions(action);
    }

    private void RefreshEventActions(int selected = 0)
    {
        NativeAction[] actions = CurrentEventActions();
        _eventActionList.Clear();
        for (int i = 0; i < actions.Length; i++)
            _eventActionList.AddItem(EventActionSummary(actions[i]));
        _eventBack.Disabled = _eventBranches.Count == 0;
        bool linked = _eventOriginal?.CampaignScript is not null;
        _eventTemplate.Disabled = linked || _eventBranches.Count != 0 || actions.Length > 0;
        _eventAddAction.Disabled = linked;
        _eventActionType.Disabled = linked;
        int campaign = _eventActionType.GetItemIndex((int)EventActionKind.CampaignBattle);
        int starter = _eventActionType.GetItemIndex((int)EventActionKind.CheckStarter);
        int chooseStarter = _eventActionType.GetItemIndex((int)EventActionKind.ChooseStarter);
        bool canChooseStarter = _eventBranches.Count == 0 && _eventDraft.Length == 0 &&
            ActiveMap is { } map && _eventOriginal is { } entry && ChooseStarterAction.CanUse(map, entry);
        _eventActionType.SetItemDisabled(chooseStarter, !canChooseStarter);
        _eventActionType.SetItemTooltip(chooseStarter, canChooseStarter
            ? Tr("Open the campaign starter selection.")
            : Tr("Legacy selection requires an empty starter event. Use Choose Pokémon for native branches."));
        _eventActionType.SetItemDisabled(_eventActionType.GetItemIndex((int)EventActionKind.CampaignMessage), _eventOriginal?.Story is null);
        _eventActionType.SetItemDisabled(_eventActionType.GetItemIndex((int)EventActionKind.CampaignWarp),
            _eventOriginal?.Story is null || _eventBranches.Count > 0 || actions.Any(action => action is CampaignWarpAction));
        _eventActionType.SetItemDisabled(campaign, _eventOriginal?.Story is null);
        _eventActionType.SetItemDisabled(starter, _eventOriginal?.Story?.Variables?.Contains("VAR_STARTER_MON") != true);
        if (_eventActionType.Selected >= 0 && _eventActionType.IsItemDisabled(_eventActionType.Selected))
            _eventActionType.Select(0);
        string path = Tr("Actions");
        foreach (EventBranch branch in _eventBranches)
            path += $" › {branch.Action + 1} {EventBranchName(branch.Kind, branch.OptionId)}";
        _eventBranchLabel.Text = path;
        _eventBranchLabel.TooltipText = path;
        if (actions.Length == 0) ShowEventActionForm(-1);
        else
        {
            selected = Math.Clamp(selected, 0, actions.Length - 1);
            _eventActionList.Select(selected);
            _eventActionList.EnsureCurrentIsVisible();
            ShowEventActionForm(selected);
        }
    }

    private int SelectedEventAction()
    {
        int[] selected = _eventActionList.GetSelectedItems();
        return selected.Length > 0 ? selected[0] : -1;
    }

    private void AddEventAction()
    {
        NativeAction[] actions = CurrentEventActions();
        var kind = (EventActionKind)_eventActionType.GetSelectedId();
        string? firstNpc = EventMap.EventActorIds().FirstOrDefault();
        if (firstNpc is null && kind is (EventActionKind.ParallelMovement or EventActionKind.FacePlayer or EventActionKind.RestoreFacing))
        {
            EventError(Tr("Add a map actor before using this action."));
            return;
        }
        NativeAction action = kind switch
        {
            EventActionKind.GivePokemon => new GivePokemonAction((ushort)SpeciesId.Treecko, 5, ""),
            EventActionKind.NicknamePokemon => new NicknamePokemonAction(""),
            EventActionKind.Dialogue => new SayAction(""),
            EventActionKind.Choice => NewYesNoChoice(),
            EventActionKind.ChoosePokemon => new ChoosePokemonAction([NewPokemonOption([])]),
            EventActionKind.WildBattle => new WildBattleAction((ushort)SpeciesId.Zigzagoon, 5),
            EventActionKind.ChooseStarter => new ChooseStarterAction(),
            EventActionKind.CampaignMessage => new CampaignMessageAction(""),
            EventActionKind.CloseDialogue => new CloseDialogueAction(),
            EventActionKind.CameraMove => new CameraMoveAction(EventMap.Spawn),
            EventActionKind.CameraFocus => new CameraFocusAction(firstNpc ?? "PLAYER"),
            EventActionKind.CameraRestore => new CameraRestoreAction(),
            EventActionKind.PositionActor => new SetActorPositionAction("PLAYER", EventMap.Spawn),
            EventActionKind.Door => new DoorAction(FirstDoorTile(EventMap), true),
            EventActionKind.FadeScreen => new FadeScreenAction(true),
            EventActionKind.Transfer => NewTransfer(),
            EventActionKind.CampaignWarp => new CampaignWarpAction("MAP_", default),
            EventActionKind.SceneMusic => new SceneMusicAction(),
            EventActionKind.UnlockPokedex => new UnlockPokedexAction(),
            EventActionKind.Fanfare => new FanfareAction("MUS_OBTAIN_ITEM"),
            EventActionKind.WaitFanfare => new WaitFanfareAction(),
            EventActionKind.EditTrend => new EditTrendAction("trend-result"),
            EventActionKind.DayCare => new DayCareAction(),
            EventActionKind.EndEvent => new EndEventAction(),
            EventActionKind.SetFlag => new SetFlagAction(""),
            EventActionKind.CheckFlag => new IfFlagAction("", true, []),
            EventActionKind.SetVariable => new SetVariableAction("", 0),
            EventActionKind.CheckVariable => new IfVariableAction("", 0, []),
            EventActionKind.CheckFacing => new IfVariableAction("$playerFacing", 1, []),
            EventActionKind.FaceActor => new FaceActorAction("PLAYER", NativeFacing.Down),
            EventActionKind.FacePlayer => new FacePlayerAction(firstNpc!),
            EventActionKind.RestoreFacing => new RestoreFacingAction(firstNpc!),
            EventActionKind.Emote => new EmoteAction("PLAYER", EmoteExpression.Exclamation),
            EventActionKind.MoveActor => NewWalk("PLAYER"),
            EventActionKind.ParallelMovement => new ParallelMovementAction([NewWalk(firstNpc!), NewWalk("PLAYER")]),
            EventActionKind.Wait => new WaitAction(SimulationHz / 2),
            EventActionKind.SetActorVisible => new SetActorVisibleAction(firstNpc ?? "PLAYER", true),
            EventActionKind.TrainerBattle => new TrainerBattleAction("", ""),
            EventActionKind.CheckTrainerDefeated => new IfTrainerDefeatedAction("", []),
            EventActionKind.CampaignBattle => new CampaignBattleAction("", ""),
            EventActionKind.AwardBadge => new AwardBadgeAction(_source?.Project.Trainers?.FirstOrDefault()?.Id ?? "", 1),
            EventActionKind.CheckAvatar => new IfVariableAction("$playerGender", 0, []),
            EventActionKind.CheckStarter => new IfVariableAction("VAR_STARTER_MON", 0, []),
            EventActionKind.JumpLedge => new JumpLedgeAction("PLAYER", NativeFacing.Down),
            EventActionKind.Condition => new IfAction(NewRequirement(Requirement.Inventory), []),
            EventActionKind.RemoveItem => new RemoveItemAction((ushort)ItemId.Potion, 1),
            EventActionKind.PayMoney => new PayMoneyAction(50),
            EventActionKind.ExchangeItem => new ExchangeItemAction((ushort)ItemId.Potion, 1, (ushort)ItemId.PokeBall, 1),
            EventActionKind.GiveItem => new GiveItemAction((ushort)ItemId.Potion, 1),
            _ => new HealPartyAction()
        };
        int insertion = actions is [.., CampaignWarpAction] ? actions.Length - 1 : actions.Length;
        SetEventActions([.. actions[..insertion], action, .. actions[insertion..]]);
        RefreshEventActions(insertion);
    }

    private void MoveEventAction(int offset)
    {
        int index = SelectedEventAction();
        var actions = (NativeAction[])CurrentEventActions().Clone();
        int destination = index + offset;
        if (index < 0 || destination < 0 || destination >= actions.Length) return;
        (actions[index], actions[destination]) = (actions[destination], actions[index]);
        SetEventActions(actions);
        RefreshEventActions(destination);
    }

    private void DeleteEventAction()
    {
        int index = SelectedEventAction();
        if (index < 0) return;
        SetEventActions(CurrentEventActions().Where((_, i) => i != index).ToArray());
        RefreshEventActions(index);
    }

    private void UpdateEventAction<TAction>(int index, Func<TAction, TAction> update) where TAction : NativeAction
    {
        var actions = (NativeAction[])CurrentEventActions().Clone();
        if (index >= actions.Length || actions[index] is not TAction current) return;
        actions[index] = update(current);
        SetEventActions(actions);
        _eventActionList.SetItemText(index, EventActionSummary(actions[index]));
    }

    private void ShowEventActionForm(int index, int participant = 0)
    {
        ReplaceChildren(_eventProperties);
        var actions = CurrentEventActions();
        _eventPropertiesScroll.CustomMinimumSize = new Vector2(0, actions.ElementAtOrDefault(index) switch
        {
            IfAction or RemoveItemAction => 280,
            PayMoneyAction => 300,
            ExchangeItemAction => 400,
            ChoiceAction or ChoosePokemonAction or WildBattleAction => 300,
            ParallelMovementAction => 294,
            MoveActorAction => 252,
            _ => 158
        });
        _eventPropertiesScroll.ScrollVertical = 0;
        _eventUp.Disabled = index <= 0 || actions[index] is CampaignWarpAction;
        _eventDown.Disabled = index < 0 || index + 1 >= actions.Length || actions[index + 1] is CampaignWarpAction;
        _eventDeleteAction.Disabled = index < 0 || _eventOriginal?.CampaignScript is not null;
        if (index < 0)
        {
            string note = _eventOriginal?.CampaignScript is { } script
                ? Tr("Linked campaign script · {0} (read-only)").FormatWith(script)
                : Tr("Add an action to this list.");
            _eventProperties.AddChild(TextLabel(note, 13, StudioTheme.Muted));
            return;
        }

        switch (actions[index])
        {
            case CampaignMessageAction message:
                EventText("Campaign text ID", message.TextId,
                    value => UpdateEventAction<CampaignMessageAction>(index, action => action with { TextId = value }));
                EventText("Species receipt (ID or project:ID)", message.SpeciesReceipt ?? "",
                    value => UpdateEventAction<CampaignMessageAction>(index, action => action with
                    {
                        SpeciesReceipt = string.IsNullOrWhiteSpace(value) ? null : value.Trim(),
                        RecoverSoleMember = !string.IsNullOrWhiteSpace(value) && action.RecoverSoleMember
                    }));
                EventBoolean("Recover missing receipt from sole party member", message.RecoverSoleMember,
                    value => UpdateEventAction<CampaignMessageAction>(index, action => action with { RecoverSoleMember = value }));
                break;
            case SayAction say:
                string? linkedDialogue = _eventOriginal?.CampaignDialogue ?? say.TextId;
                var dialogue = new TextEdit
                {
                    Text = EditableDialogue(say.Text, linkedDialogue),
                    WrapMode = TextEdit.LineWrappingMode.Boundary,
                    CustomMinimumSize = new Vector2(0, 103)
                };
                dialogue.TextChanged += () =>
                {
                    if (!dialogue.IsInsideTree())
                        return;
                    var edited = ForgeWorkspace.ReplaceDialogue(CurrentEventActions(), index, dialogue.Text, linkedDialogue);
                    SetEventActions(edited);
                    _eventActionList.SetItemText(index, EventActionSummary(edited[index]));
                };
                _eventProperties.AddChild(dialogue);
                string help = linkedDialogue is null
                    ? Tr("Use a blank line between pages. Up to 84 characters per page, 300 in total.")
                    : Tr(@"Linked text · {0}. Blank lines start pages. Keep \l to scroll.").FormatWith(linkedDialogue);
                _eventProperties.AddChild(TextLabel(help, 12, StudioTheme.Muted));
                break;
            case ChoiceAction choice:
                BuildChoiceEditor(index, choice, participant);
                break;
            case ChoosePokemonAction choose:
                BuildPokemonChoiceEditor(index, choose, participant);
                break;
            case WildBattleAction battle:
                BuildWildBattleEditor(index, battle);
                break;
            case ChooseStarterAction:
                _eventProperties.AddChild(TextLabel(
                    "Open the configured starter selection. Continue after the player confirms a Pokémon.",
                    13, StudioTheme.Muted));
                break;
            case CloseDialogueAction:
                _eventProperties.AddChild(TextLabel("Close the current text window before the next action.", 13, StudioTheme.Muted));
                break;
            case EndEventAction:
                _eventProperties.AddChild(TextLabel("Finish the entire event here, even inside a branch.", 13, StudioTheme.Muted));
                break;
            case CameraMoveAction pan:
                EventPosition(pan.Position, at => UpdateEventAction<CameraMoveAction>(index, action => action with { Position = at }),
                    SetActorPositionAction.MaxConnectedDepth);
                EventText("Moving subject graphics (optional)", pan.SubjectGraphics ?? "",
                    value => UpdateEventAction<CameraMoveAction>(index, action =>
                        action with { SubjectGraphics = string.IsNullOrWhiteSpace(value) ? null : value.Trim() }));
                EventConnectedMap(pan.ConnectedMap, map =>
                    UpdateEventAction<CameraMoveAction>(index, action => action with { ConnectedMap = map }));
                EventNumber("Duration (ticks)", checked((ushort)pan.DurationTicks), 0,
                    ticks => UpdateEventAction<CameraMoveAction>(index, action => action with { DurationTicks = ticks }),
                    CameraMoveAction.MaxDurationTicks);
                break;
            case CameraFocusAction focus:
                EventChoice("Actor", EventActorChoices(includePlayer: true),
                    focus.Actor, value => UpdateEventAction<CameraFocusAction>(index, action => action with { Actor = value }));
                EventNumber("Duration (ticks)", checked((ushort)focus.DurationTicks), 0,
                    ticks => UpdateEventAction<CameraFocusAction>(index, action => action with { DurationTicks = ticks }),
                    CameraMoveAction.MaxDurationTicks);
                EventBoolean("Follow after focusing", focus.Follow,
                    value => UpdateEventAction<CameraFocusAction>(index, action => action with { Follow = value }));
                break;
            case CameraRestoreAction:
                _eventProperties.AddChild(TextLabel("Follow the player again.", 13, StudioTheme.Muted));
                break;
            case SetActorPositionAction position:
                BuildPositionEditor(index, position);
                break;
            case DoorAction door:
                EventPosition(door.At, at => UpdateEventAction<DoorAction>(index, action => action with { At = at }));
                EventBoolean("Open", door.Open, open => UpdateEventAction<DoorAction>(index, action => action with { Open = open }));
                break;
            case FadeScreenAction fade:
                EventBoolean("Fade out", fade.Out, value => UpdateEventAction<FadeScreenAction>(index, action => action with { Out = value }));
                break;
            case CampaignWarpAction warp:
                EventText("Campaign map ID", warp.Map,
                    value => UpdateEventAction<CampaignWarpAction>(index, action => action with { Map = value }));
                EventPosition(warp.Position,
                    point => UpdateEventAction<CampaignWarpAction>(index, action => action with { Position = point }));
                _eventProperties.AddChild(TextLabel(Tr("Ends this event at the destination. New actions go before this warp."), 12, StudioTheme.Muted));
                break;
            case WarpAction transfer:
                BuildTransferEditor(index, transfer);
                break;
            case SceneMusicAction music:
                EventMusic(index, music.Track);
                BuildMusicPersistence(index, music);
                break;
            case SetFlagAction flag:
                EventText("Flag ID", flag.Flag, value => UpdateEventAction<SetFlagAction>(index, action => action with { Flag = value }));
                EventBoolean("Flag set", flag.Value, value => UpdateEventAction<SetFlagAction>(index, action => action with { Value = value }));
                break;
            case IfFlagAction check:
                EventText("Flag ID", check.Flag, value => UpdateEventAction<IfFlagAction>(index, action => action with { Flag = value }));
                EventBoolean("Check for set flag", check.Value, value => UpdateEventAction<IfFlagAction>(index, action => action with { Value = value }));
                AddEventBranches(index, EventBranchKind.Then, EventBranchKind.Otherwise);
                break;
            case SetVariableAction variable:
                EventText("Variable ID", variable.Variable, value => UpdateEventAction<SetVariableAction>(index, action => action with { Variable = value }));
                EventNumber("Value", variable.Value, 0, value => UpdateEventAction<SetVariableAction>(index, action => action with { Value = value }));
                break;
            case IfVariableAction { Variable: "$playerFacing" } facing:
                EventChoice("Player faces", FacingChoices(), facing.Value,
                    value => UpdateEventAction<IfVariableAction>(index, action => action with { Value = value }));
                AddEventBranches(index, EventBranchKind.Then, EventBranchKind.Otherwise);
                break;
            case IfVariableAction { Variable: "VAR_STARTER_MON" } check:
                BuildStarterChoice(index, check);
                AddEventBranches(index, EventBranchKind.Then, EventBranchKind.Otherwise);
                break;
            case IfVariableAction { Variable: "$playerGender" } avatar:
                EventChoice<ushort>("Protagonist", [(0, "Brendan"), (1, "May")], avatar.Value,
                    value => UpdateEventAction<IfVariableAction>(index, action => action with { Value = value }));
                AddEventBranches(index, EventBranchKind.Then, EventBranchKind.Otherwise);
                break;
            case IfVariableAction check:
                EventText("Variable ID", check.Variable, value => UpdateEventAction<IfVariableAction>(index, action => action with { Variable = value }));
                EventNumber("Equals", check.Value, 0, value => UpdateEventAction<IfVariableAction>(index, action => action with { Value = value }));
                AddEventBranches(index, EventBranchKind.Then, EventBranchKind.Otherwise);
                break;
            case FaceActorAction face:
                EventChoice("Actor", EventActorChoices(includePlayer: true), face.Actor,
                    value => UpdateEventAction<FaceActorAction>(index, action => action with { Actor = value }));
                EventChoice("Direction", Enum.GetValues<NativeFacing>().Select(facing => (facing, Tr(facing.ToString()))).ToArray(), face.Direction,
                    value => UpdateEventAction<FaceActorAction>(index, action => action with { Direction = value }));
                break;
            case FacePlayerAction turn:
                EventChoice("Actor", EventActorChoices(includePlayer: false), turn.Actor,
                    value => UpdateEventAction<FacePlayerAction>(index, action => action with { Actor = value }));
                break;
            case RestoreFacingAction turn:
                EventChoice("Actor", EventActorChoices(includePlayer: false), turn.Actor,
                    value => UpdateEventAction<RestoreFacingAction>(index, action => action with { Actor = value }));
                break;
            case EmoteAction emote:
                BuildEmoteEditor(index, emote);
                break;
            case MoveActorAction move:
                BuildPathEditor(index, move, changed => UpdateEventAction<MoveActorAction>(index, _ => changed));
                break;
            case ParallelMovementAction group:
                BuildGroupEditor(index, group, participant);
                break;
            case WaitAction wait:
                BuildWaitEditor(index, wait);
                break;
            case SetActorVisibleAction visible:
                EventChoice("Actor", EventActorChoices(includePlayer: true), visible.Actor,
                    value => UpdateEventAction<SetActorVisibleAction>(index, action => action with { Actor = value }));
                EventBoolean("Actor visible", visible.Visible,
                    value => UpdateEventAction<SetActorVisibleAction>(index, action => action with { Visible = value }));
                break;
            case TrainerBattleAction battle:
                EventTrainerChoice(battle.Trainer,
                    value => UpdateEventAction<TrainerBattleAction>(index, action => action with { Trainer = value }));
                EventDialogue("Intro dialogue (optional)", battle.Intro ?? "",
                    value => UpdateEventAction<TrainerBattleAction>(index, action => action with { Intro = string.IsNullOrWhiteSpace(value) ? null : value }));
                EventDialogue("Defeat dialogue", battle.Defeat,
                    value => UpdateEventAction<TrainerBattleAction>(index, action => action with { Defeat = value }));
                break;
            case IfTrainerDefeatedAction defeated:
                EventTrainerChoice(defeated.Trainer,
                    value => UpdateEventAction<IfTrainerDefeatedAction>(index, action => action with { Trainer = value }));
                AddEventBranches(index, EventBranchKind.Then, EventBranchKind.Otherwise);
                break;
            case AwardBadgeAction badge:
                EventTrainerChoice(badge.Trainer, value => UpdateEventAction<AwardBadgeAction>(index,
                    action => action with { Trainer = value }));
                EventChoice("Badge", BadgeNames.Select((name, i) => (i + 1, Tr(name))).ToArray(), badge.Badge,
                    value => UpdateEventAction<AwardBadgeAction>(index, action => action with { Badge = value }));
                _eventProperties.AddChild(TextLabel("Awarded only after this trainer is defeated. Existing badges are kept.", 13, StudioTheme.Muted));
                break;
            case CampaignBattleAction battle:
                BuildCampaignBattle(index, battle);
                break;
            case JumpLedgeAction jump:
                BuildJumpLedge(index, jump);
                break;
            case IfAction conditional:
                BuildRequirementEditor(index, conditional, []);
                break;
            case PayMoneyAction payment:
                EventInteger("Price", (int)payment.Amount, 1, (int)WalletState.MaxMoney,
                    value => UpdateEventAction<PayMoneyAction>(index, action => action with { Amount = (uint)value }));
                AddEventBranches(index, EventBranchKind.Insufficient);
                _eventProperties.AddChild(TextLabel("Insufficient funds run this branch and end the event.", 12, StudioTheme.Muted));
                break;
            case ExchangeItemAction exchange:
                _eventProperties.AddChild(TextLabel("Item surrendered", 12));
                EventItemChoice(exchange.OutgoingItem,
                    value => UpdateEventAction<ExchangeItemAction>(index, action => action with { OutgoingItem = value }), false);
                EventNumber("Quantity surrendered", exchange.OutgoingQuantity, 1,
                    value => UpdateEventAction<ExchangeItemAction>(index, action => action with { OutgoingQuantity = value }));
                _eventProperties.AddChild(TextLabel("Item received", 12));
                EventItemChoice(exchange.IncomingItem,
                    value => UpdateEventAction<ExchangeItemAction>(index, action => action with { IncomingItem = value }), false);
                EventNumber("Quantity received", exchange.IncomingQuantity, 1,
                    value => UpdateEventAction<ExchangeItemAction>(index, action => action with { IncomingQuantity = value }));
                AddEventBranches(index, EventBranchKind.Unavailable);
                _eventProperties.AddChild(TextLabel("If either transfer fails, this branch runs and ends the event.", 12, StudioTheme.Muted));
                break;
            case RemoveItemAction remove:
                EventItemChoice(remove.Item,
                    value => UpdateEventAction<RemoveItemAction>(index, action => action with { Item = value }), false);
                EventNumber("Quantity", remove.Quantity, 1,
                    value => UpdateEventAction<RemoveItemAction>(index, action => action with { Quantity = value }));
                AddEventBranches(index, EventBranchKind.Insufficient);
                _eventProperties.AddChild(TextLabel("Success continues below. Insufficient stock runs this branch and ends the event.", 12, StudioTheme.Muted));
                break;
            case GivePokemonAction gift:
                EventSpecies(gift.Species, value => UpdateEventAction<GivePokemonAction>(index, action => action with { Species = value }));
                EventNumber("Level", gift.Level, 1,
                    value => UpdateEventAction<GivePokemonAction>(index, action => action with { Level = (byte)value }), 100);
                EventText("Receipt ID (one per gift)", gift.Receipt,
                    value => UpdateEventAction<GivePokemonAction>(index, action => action with { Receipt = value }));
                AddEventBranches(index, EventBranchKind.Unavailable);
                _eventProperties.AddChild(TextLabel("The gift requires a free party slot and grants once per save.", 12, StudioTheme.Muted));
                break;
            case NicknamePokemonAction naming:
                EventText("Receipt (ID or project:ID)", naming.Receipt,
                    value => UpdateEventAction<NicknamePokemonAction>(index, action => action with { Receipt = value }));
                AddEventBranches(index, EventBranchKind.Unavailable);
                _eventProperties.AddChild(TextLabel("Opens the naming screen for the Pokémon granted by this receipt.", 12, StudioTheme.Muted));
                break;
            case GiveItemAction item:
                EventItemChoice(item.Item,
                    value => UpdateEventAction<GiveItemAction>(index, action => action with { Item = value }),
                    storyGift: item.Receipt is not null);
                EventNumber("Quantity", item.Quantity, 1, value => UpdateEventAction<GiveItemAction>(index, action => action with { Quantity = value }));
                AddEventBranches(index, EventBranchKind.BagFull);
                if (_eventOriginal?.Story is not null)
                    EventText("Campaign receipt (optional)", item.Receipt ?? "",
                        value => UpdateEventAction<GiveItemAction>(index, action => action with
                        {
                            Receipt = string.IsNullOrWhiteSpace(value) ? null : value
                        }));
                break;
            case FanfareAction fanfare:
                var tracks = new OptionButton { Name = "FanfareTrack" };
                foreach (string track in FanfareCatalog.Tracks.Order())
                {
                    tracks.AddItem(track);
                    if (track == fanfare.Track) tracks.Select(tracks.ItemCount - 1);
                }
                tracks.ItemSelected += selected => UpdateEventAction<FanfareAction>(index,
                    action => action with { Track = tracks.GetItemText((int)selected) });
                AddField(_eventProperties, "Fanfare", tracks);
                break;
            case WaitFanfareAction:
                _eventProperties.AddChild(TextLabel(Tr("Wait for the current fanfare to finish."), 13, StudioTheme.Muted));
                break;
            case UnlockPokedexAction:
                _eventProperties.AddChild(TextLabel(Tr("Enable the Pokédex and keep seen and caught records."), 13, StudioTheme.Muted));
                break;
            case EditTrendAction trend:
                EventText("Result variable", trend.ResultVariable, value =>
                    UpdateEventAction<EditTrendAction>(index, action => action with { ResultVariable = value }));
                _eventProperties.AddChild(TextLabel(Tr("0 cancelled · 1 accepted · 2 not the leading trend"), 13, StudioTheme.Muted));
                break;
            case HealPartyAction heal:
                var nurses = new OptionButton { Name = "HealingNurse" };
                var nurseIds = ActiveMap!.Actors.Where(actor => actor.CampaignGraphics == "OBJ_EVENT_GFX_NURSE" &&
                    actor.At.Y + 2 < ActiveMap.Height).Select(actor => actor.Id).ToArray();
                nurses.AddItem(Tr("No animation"));
                foreach (string nurse in nurseIds)
                    nurses.AddItem(nurse);
                nurses.Select(Array.IndexOf(nurseIds, heal.Nurse) + 1);
                nurses.ItemSelected += selected => UpdateEventAction<HealPartyAction>(index,
                    action => action with { Nurse = selected == 0 ? null : nurseIds[(int)selected - 1] });
                AddField(_eventProperties, Tr("Healing animation"), nurses);
                break;
            case DayCareAction:
                _eventProperties.AddChild(TextLabel(Tr("Open the campaign Day Care training service."), 13, StudioTheme.Muted));
                break;
            default:
                _eventProperties.AddChild(TextLabel("This action is read-only. Other edits preserve its data.", 13, StudioTheme.Muted));
                break;
        }
    }

    private void AddEventBranches(int index, params EventBranchKind[] branches)
    {
        var row = Row(6);
        foreach (EventBranchKind branch in branches)
        {
            int count = EventBranchActions(CurrentEventActions()[index], branch).Length;
            Command(row, $"{EventBranchName(branch)} ({count}) ›", () => EnterEventBranch(index, branch), "Edit actions inside this branch");
        }
        _eventProperties.AddChild(row);
    }


    private void EventTrainerChoice(string selected, Action<string> update)
    {
        string[] trainers = _source?.Project.Trainers?.Select(trainer => trainer.Id).Order(StringComparer.Ordinal).ToArray() ?? [];
        if (trainers.Length == 0)
        {
            EventText("Trainer ID", selected, update);
            _eventProperties.AddChild(TextLabel("Add a trainer definition to the project before building.", 12, StudioTheme.Muted));
            return;
        }
        EventChoice("Trainer", trainers.Select(id => (id, id)).ToArray(), selected, update);
    }

    private void EventText(string label, string value, Action<string> update)
    {
        var input = EventIdInput(value);
        input.TextChanged += value => update(value.Trim());
        string[]? storyIds = label switch
        {
            "Flag ID" => _eventOriginal?.Story?.Flags,
            "Variable ID" => _eventOriginal?.Story?.Variables,
            _ => null
        };
        if (storyIds is not { Length: > 0 })
        {
            AddField(_eventProperties, label, input);
            return;
        }
        var row = Row(6);
        input.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(input);
        var menu = new MenuButton { Text = Tr("Story IDs…"), TooltipText = Tr("Other IDs are local to this package.") };
        foreach (string id in storyIds) menu.GetPopup().AddItem(id);
        menu.GetPopup().IndexPressed += i => { input.Text = storyIds[i]; update(input.Text); };
        row.AddChild(menu);
        AddField(_eventProperties, label, row);
    }

    private void EventDialogue(string label, string value, Action<string> update)
    {
        var input = new TextEdit
        {
            Text = value.Replace("\f", "\n\n", StringComparison.Ordinal),
            WrapMode = TextEdit.LineWrappingMode.Boundary,
            CustomMinimumSize = new Vector2(0, 58)
        };
        input.TextChanged += () =>
        {
            if (input.IsInsideTree())
                update(input.Text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\n\n", "\f", StringComparison.Ordinal));
        };
        AddField(_eventProperties, label, input);
    }

    private static LineEdit EventIdInput(string value) => new() { MaxLength = 129, Text = value };

    private void EventBoolean(string label, bool value, Action<bool> update)
    {
        var field = new CheckButton { Text = Tr(label), ButtonPressed = value };
        field.Toggled += next => update(next);
        _eventProperties.AddChild(field);
    }

    private void EventNumber(string label, ushort value, ushort minimum, Action<ushort> update, ushort maximum = ushort.MaxValue) =>
        EventInteger(label, value, minimum, maximum, next => update((ushort)next));

    private void EventInteger(string label, int value, int minimum, int maximum, Action<int> update)
    {
        var number = new SpinBox { MinValue = minimum, MaxValue = maximum, Step = 1, Value = value };
        number.ValueChanged += next => update((int)next);
        AddField(_eventProperties, label, number);
    }

    private void EventChoice<T>(string label, (T Value, string Name)[] choices, T selected, Action<T> update)
    {
        var picker = new OptionButton();
        foreach (var choice in choices) picker.AddItem(choice.Name);
        picker.Select(Array.FindIndex(choices, choice => EqualityComparer<T>.Default.Equals(choice.Value, selected)));
        picker.ItemSelected += index => update(choices[(int)index].Value);
        AddField(_eventProperties, label, picker);
    }

    private static bool HasGiftPresentation(ItemId item)
    {
        try
        {
            return Emerald.Application.CampaignItemServices.Describe(item).Pocket is
                "POCKET_ITEMS" or "POCKET_POKE_BALLS" or "POCKET_BERRIES" or "POCKET_TM_HM";
        }
        catch (KeyNotFoundException) { return false; }
    }

    private void EventItemChoice(ushort selected, Action<ushort> update, bool storyGift)
    {
        var search = new LineEdit { PlaceholderText = Tr("Filter by item name or ID"), ClearButtonEnabled = true };
        var picker = new OptionButton { FitToLongestItem = false };
        var items = ItemCatalog.DefinedItems.Distinct().Where(item => item != 0)
            .Where(item => !storyGift || HasGiftPresentation(item))
            .Select(item => (Id: (ushort)item, Name: ItemName((ushort)item), Identifier: item.ToString()))
            .OrderBy(item => item.Name, StringComparer.Ordinal).ToArray();

        void Filter(string query)
        {
            query = query.Trim();
            picker.Clear();
            foreach (var item in items.Where(item => item.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                item.Identifier.Contains(query, StringComparison.OrdinalIgnoreCase) || item.Id.ToString() == query))
                picker.AddItem(item.Name, item.Id);
            picker.Disabled = picker.ItemCount == 0;
            int index = picker.GetItemIndex(selected);
            picker.Select(index);
            picker.Text = picker.Disabled ? Tr("No matching items") : ItemName(selected);
        }

        picker.ItemSelected += index =>
        {
            selected = (ushort)picker.GetItemId((int)index);
            update(selected);
        };
        search.TextChanged += Filter;
        Filter("");
        AddField(_eventProperties, "Item search", search);
        AddField(_eventProperties, "Item", picker);
    }

    private void LoadEventTemplate(int template)
    {
        if (_eventBranches.Count != 0 || _eventDraft.Length > 0) return;
        string id = _eventId.Text.Trim();
        if (!NativeContentValidation.IsId(id))
        {
            EventError(Tr("Enter an event ID before choosing a template."));
            _eventId.GrabFocus();
            return;
        }
        if (template is 1 or 2)
        {
            _eventId.Editable = false;
            _eventId.TooltipText = Tr("This template uses the event ID for its flag. Reset the draft to choose another ID.");
        }
        string suffix = NativeContentFiles.Fingerprint(Encoding.UTF8.GetBytes($"{ActiveMap!.Id}\n{id}"))[..12];
        string flag = $"event-{suffix}";
        SetEventActions(template switch
        {
            0 => [new SayAction("")],
            1 => [new IfFlagAction(flag, true, [new SayAction("Welcome back.")],
                [new SayAction("Hello, traveler."), new SetFlagAction(flag)])],
            2 => [new IfFlagAction(flag, true, [new SayAction("You already received this gift.")],
                [new SetFlagAction(flag), new GiveItemAction((ushort)ItemId.Potion, 1,
                    [new SetFlagAction(flag, false), new SayAction("Make room in your bag and come back.")]),
                    new IfFlagAction(flag, true, [new SayAction("This is for you. I hope it helps!")])])],
            _ => [new SayAction("Your party can rest here."), new HealPartyAction()]
        });
        RefreshEventActions();
    }

    private string EventBranchName(EventBranchKind branch, string? optionId = null) => branch switch
    {
        EventBranchKind.Arrival => Tr("Arrival"),
        EventBranchKind.Then => Tr("Then"),
        EventBranchKind.Otherwise => Tr("Otherwise"),
        EventBranchKind.Insufficient => Tr("Not enough items"),
        EventBranchKind.Unavailable => Tr("If unavailable"),
        EventBranchKind.Cancelled => Tr("On cancel"),
        EventBranchKind.Win => Tr("Victory"),
        EventBranchKind.Loss => Tr("Defeat"),
        EventBranchKind.Escape => Tr("Escape"),
        EventBranchKind.OpponentFlee => Tr("Opponent fled"),
        EventBranchKind.Capture => Tr("Capture"),
        EventBranchKind.Option => Tr("Option · {0}").FormatWith(optionId ?? ""),
        _ => Tr("Bag full")
    };

    private (ushort Value, string Name)[] FacingChoices() =>
        [(1, Tr("Down")), (2, Tr("Up")), (3, Tr("Left")), (4, Tr("Right"))];

    private string EventActionName(EventActionKind kind) => kind switch
    {
        EventActionKind.Dialogue => Tr("Show dialogue"),
        EventActionKind.Choice => Tr("Ask a choice"),
        EventActionKind.ChooseStarter => Tr("Choose starter"),
        EventActionKind.ChoosePokemon => Tr("Choose Pokémon"),
        EventActionKind.WildBattle => Tr("Wild battle"),
        EventActionKind.CampaignMessage => Tr("Campaign message"),
        EventActionKind.CampaignWarp => Tr("Warp to campaign map"),
        EventActionKind.CloseDialogue => Tr("Close dialogue"),
        EventActionKind.CameraMove => Tr("Move camera"),
        EventActionKind.CameraFocus => Tr("Focus camera on actor"),
        EventActionKind.CameraRestore => Tr("Restore player camera"),
        EventActionKind.PositionActor => Tr("Place actor"),
        EventActionKind.Door => Tr("Animate door"),
        EventActionKind.FadeScreen => Tr("Fade screen"),
        EventActionKind.Transfer => Tr("Transfer to map"),
        EventActionKind.SceneMusic => Tr("Scene music"),
        EventActionKind.Fanfare => Tr("Play fanfare"),
        EventActionKind.WaitFanfare => Tr("Wait for fanfare"),
        EventActionKind.EditTrend => Tr("Edit trendy phrase"),
        EventActionKind.DayCare => Tr("Open Day Care"),
        EventActionKind.UnlockPokedex => Tr("Unlock Pokédex"),
        EventActionKind.EndEvent => Tr("End event"),
        EventActionKind.SetFlag => Tr("Set flag"),
        EventActionKind.CheckFlag => Tr("Check flag"),
        EventActionKind.SetVariable => Tr("Set variable"),
        EventActionKind.CheckVariable => Tr("Check variable"),
        EventActionKind.CheckFacing => Tr("Check player facing"),
        EventActionKind.FaceActor => Tr("Face actor"),
        EventActionKind.FacePlayer => Tr("Turn toward player"),
        EventActionKind.RestoreFacing => Tr("Restore original facing"),
        EventActionKind.Emote => Tr("Actor expression"),
        EventActionKind.MoveActor => Tr("Move actor"),
        EventActionKind.ParallelMovement => Tr("Coordinated movement"),
        EventActionKind.Wait => Tr("Wait"),
        EventActionKind.SetActorVisible => Tr("Set actor visibility"),
        EventActionKind.TrainerBattle => Tr("Trainer battle"),
        EventActionKind.CheckTrainerDefeated => Tr("Check trainer defeated"),
        EventActionKind.CampaignBattle => Tr("Campaign battle"),
        EventActionKind.AwardBadge => Tr("Award badge"),
        EventActionKind.CheckAvatar => Tr("Check protagonist"),
        EventActionKind.CheckStarter => Tr("Check starter"),
        EventActionKind.JumpLedge => Tr("Jump ledge"),
        EventActionKind.Condition => Tr("If condition"),
        EventActionKind.RemoveItem => Tr("Remove item"),
        EventActionKind.PayMoney => Tr("Charge money"),
        EventActionKind.ExchangeItem => Tr("Exchange items"),
        EventActionKind.GiveItem => Tr("Give item"),
        EventActionKind.GivePokemon => Tr("Give Pokémon"),
        EventActionKind.NicknamePokemon => Tr("Nickname a gifted Pokémon"),
        _ => Tr("Heal party")
    };

    private static string ItemName(ushort id) => ItemCatalog.TryGet(id, out var item) ? item.Name : ((ItemId)id).ToString();

    private string EventActionSummary(NativeAction action) => action switch
    {
        CampaignMessageAction message => Tr("Campaign message · {0}").FormatWith(message.TextId),
        SayAction say => Tr("Dialogue · {0}").FormatWith(EditableDialogue(say.Text, say.TextId).Split('\n')[0]),
        CloseDialogueAction => EventActionName(EventActionKind.CloseDialogue),
        ChoiceAction choice => Tr("Choice · {0} · {1} options").FormatWith(choice.TextId ?? choice.Prompt, choice.Options.Length),
        ChooseStarterAction => EventActionName(EventActionKind.ChooseStarter),
        ChoosePokemonAction choice => Tr("Choose Pokémon · {0} candidates").FormatWith(choice.Options.Length),
        WildBattleAction battle => Tr("Wild battle · {0} · Lv. {1}").FormatWith(EventSpeciesName(battle.Species), battle.Level),
        EndEventAction => EventActionName(EventActionKind.EndEvent),
        CameraMoveAction pan => Tr("Camera · {0}, {1} · {2}").FormatWith(pan.Position.X, pan.Position.Y, TickDuration(pan.DurationTicks)),
        CameraFocusAction focus => Tr("Camera focus · {0} · {1}").FormatWith(focus.Actor, TickDuration(focus.DurationTicks)),
        CameraRestoreAction => Tr("Restore player camera"),
        SetActorPositionAction place => Tr("Place · {0} · {1}, {2}").FormatWith(place.Actor, place.Position.X, place.Position.Y),
        DoorAction door => Tr("{0} · {1}, {2}").FormatWith(door.Open ? Tr("Open door") : Tr("Close door"), door.At.X, door.At.Y),
        FadeScreenAction fade => fade.Out ? Tr("Fade out") : Tr("Fade in"),
        CampaignWarpAction warp => Tr("Campaign warp · {0} · {1}, {2}").FormatWith(warp.Map, warp.Position.X, warp.Position.Y),
        WarpAction transfer => Tr("Transfer · {0}").FormatWith(transfer.Map),
        FanfareAction fanfare => Tr("Fanfare · {0}").FormatWith(fanfare.Track),
        WaitFanfareAction => EventActionName(EventActionKind.WaitFanfare),
        UnlockPokedexAction => EventActionName(EventActionKind.UnlockPokedex),
        SceneMusicAction music => music.Track is null ? Tr("Restore map music") : Tr("Scene music · {0}").FormatWith(music.Track),
        SetFlagAction flag => Tr("Set flag · {0} = {1}").FormatWith(flag.Flag, flag.Value),
        IfFlagAction flag => Tr("Check flag · {0} = {1}").FormatWith(flag.Flag, flag.Value),
        SetVariableAction variable => Tr("Set variable · {0} = {1}").FormatWith(variable.Variable, variable.Value),
        IfVariableAction { Variable: "$playerFacing", Value: >= 1 and <= 4 } facing =>
            Tr("Player faces · {0}").FormatWith(FacingChoices()[facing.Value - 1].Name),
        IfVariableAction variable => Tr("Check variable · {0} = {1}").FormatWith(variable.Variable, variable.Value),
        FacePlayerAction turn => Tr("Turn toward player · {0}").FormatWith(turn.Actor),
        RestoreFacingAction turn => Tr("Restore original facing · {0}").FormatWith(turn.Actor),
        EmoteAction emote => Tr("Emote · {0} · {1} · {2}").FormatWith(emote.Actor,
            Tr(emote.Expression.ToString()), emote.WaitForCompletion ? Tr("Wait") : Tr("Continue")),
        FaceActorAction face => Tr("Face · {0} {1}").FormatWith(face.Actor, Tr(face.Direction.ToString())),
        MoveActorAction { ConnectedMap: { } map } move => Tr("Move · {0} ({1}) → {2}").FormatWith(move.Actor, WalkDistance(move), map),
        MoveActorAction { Path.Length: 0 } move => Tr("Turn · {0} · {1} · {2}").FormatWith(move.Actor,
            Tr(move.FinishFacing.ToString() ?? ""), TickDuration(move.DurationTicks)),
        MoveActorAction move => Tr("Move · {0} ({1})").FormatWith(move.Actor, WalkDistance(move)),
        ParallelMovementAction group => Tr("Coordinated movement · {0} actors · wait for all · {1}")
            .FormatWith(group.Movements.Length, TickDuration(group.Movements.Max(move => move.DurationTicks))),
        WaitAction wait => Tr("Wait · {0}").FormatWith(TickDuration(wait.Ticks)),
        SetActorVisibleAction visible => Tr("Actor visibility · {0} = {1}").FormatWith(visible.Actor, visible.Visible),
        TrainerBattleAction battle => Tr("Trainer battle · {0}").FormatWith(battle.Trainer),
        IfTrainerDefeatedAction defeated => Tr("Check trainer defeated · {0}").FormatWith(defeated.Trainer),
        CampaignBattleAction battle => Tr("Campaign battle · {0}").FormatWith(battle.Trainer),
        JumpLedgeAction jump => Tr("Jump ledge · {0} · {1}").FormatWith(jump.Actor, jump.Direction),
        IfAction test => Tr("If · {0}").FormatWith(RequirementSummary(test.Condition)),
        RemoveItemAction remove => Tr("Remove · {0} × {1}").FormatWith(ItemName(remove.Item), remove.Quantity),
        PayMoneyAction payment => Tr("Charge {0}").FormatWith(payment.Amount),
        ExchangeItemAction exchange => Tr("Exchange · {0} → {1}").FormatWith(ItemName(exchange.OutgoingItem), ItemName(exchange.IncomingItem)),
        GivePokemonAction gift => Tr("Give {0} · Lv. {1}").FormatWith(EventSpeciesName(gift.Species), gift.Level),
        NicknamePokemonAction naming => Tr("Nickname gift · {0}").FormatWith(naming.Receipt),
        GiveItemAction give => Tr("Give · {0} × {1}").FormatWith(ItemName(give.Item), give.Quantity),
        HealPartyAction => EventActionName(EventActionKind.HealParty),
        EditTrendAction => EventActionName(EventActionKind.EditTrend),
        DayCareAction => EventActionName(EventActionKind.DayCare),
        AwardBadgeAction badge => Tr("Award {0} · {1}").FormatWith(BadgeNames.ElementAtOrDefault(badge.Badge - 1) ?? "?", badge.Trainer),
        _ => Tr("Unsupported action (read-only)")
    };

    private async Task<string> VerifyEventAuthoring()
    {
        const string dialogue = "This is the Studio checkpoint.";
        string id = "studio-checkpoint";
        for (int suffix = 2; ActiveMap!.Events.Any(entry => entry.Id.Equals(id, StringComparison.OrdinalIgnoreCase)); suffix++)
            id = $"studio-checkpoint-{suffix}";

        Vector2 Place(Control control) => (Vector2)_eventDialog.Position + control.GetGlobalRect().GetCenter();
        await Click(_editEvents.GetGlobalRect().GetCenter());
        Require(EventDialogOpen, "The Events command did not open its form.");
        if (_eventOriginal is not null)
            await Click(Place(_eventNew));
        Require(_eventId.Editable, "A new event did not get an editable stable ID.");
        _eventId.Text = id;
        _eventTemplate.GetPopup().EmitSignal(PopupMenu.SignalName.IdPressed, 1);
        await NextFrame();

        var branches = _eventProperties.GetChildren().OfType<HBoxContainer>().Last();
        var otherwise = branches.GetChild<Button>(1);
        await Click(Place(otherwise));
        Require(_eventBranches.Count == 1 && _eventBranches[0].Kind == EventBranchKind.Otherwise,
            "The event action form did not open the Otherwise branch.");
        var text = _eventProperties.GetChild<TextEdit>(0);
        text.Text = dialogue;
        text.EmitSignal(TextEdit.SignalName.TextChanged);
        Vector2 actionList = (Vector2)_eventDialog.Position + _eventActionList.GetGlobalRect().Position;
        await Click(actionList + _eventActionList.GetItemRect(1).GetCenter());
        await Click(Place(_eventUp));
        await Click(Place(_eventBack));
        await Click(Place(_eventDialog.GetOkButton()));

        NativeEvent? Current() => ActiveMap!.Events.FirstOrDefault(entry => entry.Id == id);
        var authored = Current();
        Require(!EventDialogOpen && authored?.Actions is [IfFlagAction { Otherwise: [SetFlagAction, SayAction say] }] &&
            say.Text == dialogue, $"The event form did not commit edited and reordered native actions. {_eventNotice.Text}");
        await Click(_undoCommand.GetGlobalRect().GetCenter());
        Require(Current() is null, "Undo did not remove the authored event.");
        await Click(_redoCommand.GetGlobalRect().GetCenter());
        Require(Current() == authored, "Redo did not restore the authored event.");
        return id;
    }
}
