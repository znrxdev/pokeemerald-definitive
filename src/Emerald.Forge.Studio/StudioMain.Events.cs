using System.Text;
using Emerald.Content;
using Emerald.Core;
using Emerald.Forge.Core;
using Godot;

namespace Emerald.Forge.Studio;

public sealed partial class StudioMain
{
    private enum EventActionKind
    {
        Dialogue, SetFlag, CheckFlag, SetVariable, CheckVariable, FaceActor, MoveActor, SetActorVisible,
        TrainerBattle, CheckTrainerDefeated, GiveItem, HealParty
    }
    private enum EventBranchKind { Then, Otherwise, BagFull }
    private readonly record struct EventBranch(int Action, EventBranchKind Kind);

    private ConfirmationDialog _eventDialog = null!;
    private ItemList _eventPicker = null!, _eventActionList = null!;
    private LineEdit _eventId = null!;
    private OptionButton _eventActionType = null!;
    private VBoxContainer _eventProperties = null!;
    private Label _eventBranchLabel = null!, _eventNotice = null!;
    private Button _eventNew = null!, _eventRemove = null!, _eventBack = null!, _eventUp = null!, _eventDown = null!,
        _eventDeleteAction = null!, _eventAddAction = null!, _eventStepTriggers = null!;
    private MenuButton _eventTemplate = null!;
    private string? _eventOriginalId;
    private NativeAction[] _eventDraft = [];
    private readonly List<EventBranch> _eventBranches = [];
    private bool _eventDraftChanged;

    private bool EventDialogOpen => _eventDialog?.Visible == true;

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
        _eventPicker.ItemSelected += index => SelectEvent(_eventPicker.GetItemText((int)index));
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

        var propertiesScroll = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, CustomMinimumSize = new Vector2(0, 158)
        };
        _eventProperties = Column(7);
        _eventProperties.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        propertiesScroll.AddChild(_eventProperties);
        editor.AddChild(Panel(propertiesScroll, StudioTheme.Panel));
        _eventNotice = TextLabel("", 12, StudioTheme.Error);
        _eventNotice.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        editor.AddChild(_eventNotice);
        columns.AddChild(editor);

        _eventDialog.AddChild(columns);
        AddChild(_eventDialog);
        BuildStepTriggerDialog();
    }

    private void ShowEvents() =>
        ShowEvent(ActiveMap?.Actors.FirstOrDefault(actor => actor.At == _inspected)?.Event);

    private void ShowEvent(string? eventId)
    {
        if (ActiveMap is not { } map) return;
        _eventPicker.Clear();
        foreach (var entry in map.Events.OrderBy(item => item.Id, StringComparer.Ordinal)) _eventPicker.AddItem(entry.Id);
        ResetEventDraft(eventId ?? map.Events.FirstOrDefault()?.Id);
        _eventDialog.PopupCentered(new Vector2I(875, 590));
        if (_eventOriginalId is null) _eventId.GrabFocus();
    }

    private void SelectEvent(string? id)
    {
        if (id == _eventOriginalId) return;
        if (_eventDraftChanged)
        {
            SelectCurrentEvent();
            EventError(Tr("Apply or reset the current draft before opening another event."));
            return;
        }
        ResetEventDraft(id);
        if (id is null) _eventId.GrabFocus();
    }

    private void ResetEventDraft() => ResetEventDraft(_eventOriginalId);

    private void ResetEventDraft(string? id)
    {
        NativeEvent? entry = ActiveMap?.Events.FirstOrDefault(item => item.Id == id);
        _eventOriginalId = entry?.Id;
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
            if (_eventPicker.GetItemText(i) == _eventOriginalId)
                _eventPicker.Select(i);
        _eventNew.Disabled = _eventOriginalId is null;
        var assigned = ActiveMap?.Actors.Where(actor => actor.Event == _eventOriginalId).Select(actor => actor.Id).ToArray() ?? [];
        var triggers = ActiveMap?.StepTriggers?.Where(trigger => trigger.Event == _eventOriginalId).Select(trigger => trigger.Id).ToArray() ?? [];
        _eventRemove.Disabled = _eventOriginalId is null || assigned.Length > 0 || triggers.Length > 0;
        _eventRemove.TooltipText = triggers.Length > 0
            ? Tr("Used by step triggers {0}. Reassign them before removing the event.").FormatWith(string.Join(", ", triggers))
            : assigned.Length > 0
                ? Tr("Used by {0}. Reassign these actors before removing it.").FormatWith(string.Join(", ", assigned))
                : Tr("Remove an unused event");
    }

    private void ApplyEventDraft()
    {
        if (!_eventDraftChanged && _eventOriginalId is not null) { _eventDialog.Hide(); return; }
        string id = _eventId.Text.Trim();
        ChangeEvents((project, map) =>
        {
            if (!NativeContentValidation.IsId(id)) throw new ArgumentException(Tr("Start the event ID with a letter. Use ASCII letters, digits, underscores or hyphens."));
            if (_eventOriginalId is null && map.Events.Any(item => item.Id.Equals(id, StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException(Tr("This map already contains event ID '{0}'.").FormatWith(id));
            if (_eventDraft.Length == 0) throw new ArgumentException(Tr("Add at least one action."));
            return ForgeWorkspace.PutEvent(project, map.Id, new NativeEvent(id, _eventDraft));
        });
    }

    private void RemoveEventDraft()
    {
        if (_eventOriginalId is not { } id) return;
        if (_eventDraftChanged) { EventError(Tr("Reset the draft before removing this event.")); return; }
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
        catch (Exception error) when (IsWorkspaceError(error)) { EventError(error.Message); }
    }

    private void EventError(string message)
    {
        _eventNotice.Text = message;
        _eventNotice.TooltipText = message;
    }

    private NativeAction[] CurrentEventActions()
    {
        NativeAction[] actions = _eventDraft;
        foreach (EventBranch step in _eventBranches) actions = EventBranchActions(actions[step.Action], step.Kind);
        return actions;
    }

    private void SetEventActions(NativeAction[] actions)
    {
        NativeAction[] Replace(NativeAction[] parent, int depth)
        {
            if (depth == _eventBranches.Count) return actions;
            EventBranch step = _eventBranches[depth];
            var changed = (NativeAction[])parent.Clone();
            NativeAction[] children = Replace(EventBranchActions(parent[step.Action], step.Kind), depth + 1);
            changed[step.Action] = (parent[step.Action], step.Kind) switch
            {
                (IfFlagAction flag, EventBranchKind.Then) => flag with { Then = children },
                (IfFlagAction flag, EventBranchKind.Otherwise) => flag with { Otherwise = children },
                (IfVariableAction variable, EventBranchKind.Then) => variable with { Then = children },
                (IfVariableAction variable, EventBranchKind.Otherwise) => variable with { Otherwise = children },
                (IfTrainerDefeatedAction defeated, EventBranchKind.Then) => defeated with { Then = children },
                (IfTrainerDefeatedAction defeated, EventBranchKind.Otherwise) => defeated with { Otherwise = children },
                (GiveItemAction item, EventBranchKind.BagFull) => item with { IfFull = children },
                _ => throw new InvalidOperationException("Invalid event branch.")
            };
            return changed;
        }
        _eventDraft = Replace(_eventDraft, 0);
        _eventDraftChanged = true;
        EventError("");
    }

    private static NativeAction[] EventBranchActions(NativeAction action, EventBranchKind branch) => (action, branch) switch
    {
        (IfFlagAction flag, EventBranchKind.Then) => flag.Then,
        (IfFlagAction flag, EventBranchKind.Otherwise) => flag.Otherwise ?? [],
        (IfVariableAction variable, EventBranchKind.Then) => variable.Then,
        (IfVariableAction variable, EventBranchKind.Otherwise) => variable.Otherwise ?? [],
        (IfTrainerDefeatedAction defeated, EventBranchKind.Then) => defeated.Then,
        (IfTrainerDefeatedAction defeated, EventBranchKind.Otherwise) => defeated.Otherwise ?? [],
        (GiveItemAction item, EventBranchKind.BagFull) => item.IfFull ?? [],
        _ => throw new InvalidOperationException("Invalid event branch.")
    };

    private void EnterEventBranch(int action, EventBranchKind kind)
    {
        _eventBranches.Add(new(action, kind));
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
        _eventTemplate.Disabled = _eventBranches.Count != 0 || actions.Length > 0;
        string path = Tr("Actions");
        foreach (EventBranch branch in _eventBranches)
            path += $" › {branch.Action + 1} {EventBranchName(branch.Kind)}";
        _eventBranchLabel.Text = path;
        _eventBranchLabel.TooltipText = path;
        if (actions.Length == 0) ShowEventActionForm(-1);
        else
        {
            selected = Math.Clamp(selected, 0, actions.Length - 1);
            _eventActionList.Select(selected);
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
        NativeAction action = (EventActionKind)_eventActionType.GetSelectedId() switch
        {
            EventActionKind.Dialogue => new SayAction(""),
            EventActionKind.SetFlag => new SetFlagAction(""),
            EventActionKind.CheckFlag => new IfFlagAction("", true, []),
            EventActionKind.SetVariable => new SetVariableAction("", 0),
            EventActionKind.CheckVariable => new IfVariableAction("", 0, []),
            EventActionKind.FaceActor => new FaceActorAction("PLAYER", NativeFacing.Down),
            EventActionKind.MoveActor => new MoveActorAction("PLAYER", [NativeFacing.Down]),
            EventActionKind.SetActorVisible => new SetActorVisibleAction("", true),
            EventActionKind.TrainerBattle => new TrainerBattleAction("", ""),
            EventActionKind.CheckTrainerDefeated => new IfTrainerDefeatedAction("", []),
            EventActionKind.GiveItem => new GiveItemAction((ushort)ItemId.Potion, 1),
            _ => new HealPartyAction()
        };
        SetEventActions([.. actions, action]);
        RefreshEventActions(actions.Length);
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

    private void ShowEventActionForm(int index)
    {
        ReplaceChildren(_eventProperties);
        var actions = CurrentEventActions();
        _eventUp.Disabled = index <= 0;
        _eventDown.Disabled = index < 0 || index + 1 >= actions.Length;
        _eventDeleteAction.Disabled = index < 0;
        if (index < 0)
        {
            _eventProperties.AddChild(TextLabel("Add an action to this list.", 13, StudioTheme.Muted));
            return;
        }

        switch (actions[index])
        {
            case SayAction say:
                var dialogue = new TextEdit
                {
                    Text = say.Text.Replace("\f", "\n\n", StringComparison.Ordinal), WrapMode = TextEdit.LineWrappingMode.Boundary,
                    CustomMinimumSize = new Vector2(0, 103)
                };
                dialogue.TextChanged += () =>
                {
                    if (dialogue.IsInsideTree())
                        UpdateEventAction<SayAction>(index, action => action with
                        {
                            Text = dialogue.Text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\n\n", "\f", StringComparison.Ordinal)
                        });
                };
                _eventProperties.AddChild(dialogue);
                _eventProperties.AddChild(TextLabel("Use a blank line between pages. Up to 84 characters per page, 300 in total.", 12, StudioTheme.Muted));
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
            case IfVariableAction check:
                EventText("Variable ID", check.Variable, value => UpdateEventAction<IfVariableAction>(index, action => action with { Variable = value }));
                EventNumber("Equals", check.Value, 0, value => UpdateEventAction<IfVariableAction>(index, action => action with { Value = value }));
                AddEventBranches(index, EventBranchKind.Then, EventBranchKind.Otherwise);
                break;
            case FaceActorAction face:
                EventChoice("Actor", new[] { "PLAYER" }.Concat(ActiveMap?.Actors.Select(actor => actor.Id) ?? [])
                    .Select(id => (id, id)).ToArray(), face.Actor,
                    value => UpdateEventAction<FaceActorAction>(index, action => action with { Actor = value }));
                EventChoice("Direction", Enum.GetValues<NativeFacing>().Select(facing => (facing, Tr(facing.ToString()))).ToArray(), face.Direction,
                    value => UpdateEventAction<FaceActorAction>(index, action => action with { Direction = value }));
                break;
            case MoveActorAction move:
                EventChoice("Actor", new[] { "PLAYER" }.Concat(ActiveMap?.Actors.Select(actor => actor.Id) ?? [])
                    .Select(id => (id, id)).ToArray(), move.Actor,
                    value => UpdateEventAction<MoveActorAction>(index, action => action with { Actor = value }));
                EventMoveSteps(index, move.Steps);
                break;
            case SetActorVisibleAction visible:
                string[] visibleActors = ActiveMap?.Actors.Select(actor => actor.Id).ToArray() ?? [];
                if (visibleActors.Length > 0)
                    EventChoice("Actor", visibleActors.Select(id => (id, id)).ToArray(), visible.Actor,
                        value => UpdateEventAction<SetActorVisibleAction>(index, action => action with { Actor = value }));
                else
                {
                    EventText("Actor ID", visible.Actor,
                        value => UpdateEventAction<SetActorVisibleAction>(index, action => action with { Actor = value }));
                    _eventProperties.AddChild(TextLabel("Add a map actor before using this action.", 12, StudioTheme.Muted));
                }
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
            case GiveItemAction item:
                EventItemChoice(item.Item,
                    value => UpdateEventAction<GiveItemAction>(index, action => action with { Item = value }));
                EventNumber("Quantity", item.Quantity, 1, value => UpdateEventAction<GiveItemAction>(index, action => action with { Quantity = value }));
                AddEventBranches(index, EventBranchKind.BagFull);
                break;
            case HealPartyAction:
                _eventProperties.AddChild(TextLabel("Restore the party using the campaign healing service.", 13, StudioTheme.Muted));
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

    private void EventMoveSteps(int index, NativeFacing[] steps)
    {
        var directions = new ItemList { CustomMinimumSize = new Vector2(0, 68) };
        foreach (NativeFacing step in steps) directions.AddItem(Tr(step.ToString()));
        if (steps.Length > 0) directions.Select(0);
        var picker = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        foreach (NativeFacing facing in Enum.GetValues<NativeFacing>())
            picker.AddItem(Tr(facing.ToString()), (int)facing);
        var controls = Row(5);
        controls.AddChild(picker);
        Command(controls, "Add step", () =>
        {
            if (steps.Length >= 64) return;
            UpdateEventAction<MoveActorAction>(index, action => action with { Steps = [.. action.Steps, (NativeFacing)picker.GetSelectedId()] });
            ShowEventActionForm(index);
        }, "Append one cardinal movement step.");
        Command(controls, "Set selected", () =>
        {
            int[] selected = directions.GetSelectedItems();
            if (selected.Length == 0) return;
            UpdateEventAction<MoveActorAction>(index, action =>
            {
                var changed = (NativeFacing[])action.Steps.Clone();
                changed[selected[0]] = (NativeFacing)picker.GetSelectedId();
                return action with { Steps = changed };
            });
            ShowEventActionForm(index);
        }, "Change the selected step's direction.");
        Command(controls, "↑", () => MoveStep(-1), "Move the selected step earlier.");
        Command(controls, "↓", () => MoveStep(1), "Move the selected step later.");
        Command(controls, "Remove step", () =>
        {
            int[] selected = directions.GetSelectedItems();
            if (selected.Length == 0) return;
            UpdateEventAction<MoveActorAction>(index, action => action with { Steps = action.Steps.Where((_, i) => i != selected[0]).ToArray() });
            ShowEventActionForm(index);
        }, "Remove the selected movement step.");
        _eventProperties.AddChild(directions);
        _eventProperties.AddChild(controls);
        _eventProperties.AddChild(TextLabel("Steps run in order; the actor stops if a step is blocked.", 12, StudioTheme.Muted));

        void MoveStep(int offset)
        {
            int[] selected = directions.GetSelectedItems();
            if (selected.Length == 0) return;
            int destination = selected[0] + offset;
            if (destination < 0 || destination >= steps.Length) return;
            UpdateEventAction<MoveActorAction>(index, action =>
            {
                var changed = (NativeFacing[])action.Steps.Clone();
                (changed[selected[0]], changed[destination]) = (changed[destination], changed[selected[0]]);
                return action with { Steps = changed };
            });
            ShowEventActionForm(index);
        }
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
        AddField(_eventProperties, label, input);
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

    private static LineEdit EventIdInput(string value) => new() { Text = value, MaxLength = 64 };

    private void EventBoolean(string label, bool value, Action<bool> update)
    {
        var field = new CheckButton { Text = Tr(label), ButtonPressed = value };
        field.Toggled += next => update(next);
        _eventProperties.AddChild(field);
    }

    private void EventNumber(string label, ushort value, ushort minimum, Action<ushort> update)
    {
        var number = new SpinBox { MinValue = minimum, MaxValue = ushort.MaxValue, Step = 1, Value = value };
        number.ValueChanged += next => update((ushort)next);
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

    private void EventItemChoice(ushort selected, Action<ushort> update)
    {
        var search = new LineEdit { PlaceholderText = Tr("Filter by item name or ID"), ClearButtonEnabled = true };
        var picker = new OptionButton { FitToLongestItem = false };
        var items = Enum.GetValues<ItemId>().Distinct().Where(item => item != 0)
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

    private string EventBranchName(EventBranchKind branch) => branch switch
    {
        EventBranchKind.Then => Tr("Then"),
        EventBranchKind.Otherwise => Tr("Otherwise"),
        _ => Tr("Bag full")
    };

    private string EventActionName(EventActionKind kind) => kind switch
    {
        EventActionKind.Dialogue => Tr("Show dialogue"),
        EventActionKind.SetFlag => Tr("Set flag"),
        EventActionKind.CheckFlag => Tr("Check flag"),
        EventActionKind.SetVariable => Tr("Set variable"),
        EventActionKind.CheckVariable => Tr("Check variable"),
        EventActionKind.FaceActor => Tr("Face actor"),
        EventActionKind.MoveActor => Tr("Move actor"),
        EventActionKind.SetActorVisible => Tr("Set actor visibility"),
        EventActionKind.TrainerBattle => Tr("Trainer battle"),
        EventActionKind.CheckTrainerDefeated => Tr("Check trainer defeated"),
        EventActionKind.GiveItem => Tr("Give item"),
        _ => Tr("Heal party")
    };

    private static string ItemName(ushort id) => ItemCatalog.TryGet(id, out var item) ? item.Name : ((ItemId)id).ToString();

    private string EventActionSummary(NativeAction action) => action switch
    {
        SayAction say => Tr("Dialogue · {0}").FormatWith(say.Text.Split('\n', '\f')[0]),
        SetFlagAction flag => Tr("Set flag · {0} = {1}").FormatWith(flag.Flag, flag.Value),
        IfFlagAction flag => Tr("Check flag · {0} = {1}").FormatWith(flag.Flag, flag.Value),
        SetVariableAction variable => Tr("Set variable · {0} = {1}").FormatWith(variable.Variable, variable.Value),
        IfVariableAction variable => Tr("Check variable · {0} = {1}").FormatWith(variable.Variable, variable.Value),
        FaceActorAction face => Tr("Face · {0} {1}").FormatWith(face.Actor, Tr(face.Direction.ToString())),
        MoveActorAction move => Tr("Move · {0} ({1} steps)").FormatWith(move.Actor, move.Steps.Length),
        SetActorVisibleAction visible => Tr("Actor visibility · {0} = {1}").FormatWith(visible.Actor, visible.Visible),
        TrainerBattleAction battle => Tr("Trainer battle · {0}").FormatWith(battle.Trainer),
        IfTrainerDefeatedAction defeated => Tr("Check trainer defeated · {0}").FormatWith(defeated.Trainer),
        GiveItemAction give => Tr("Give · {0} × {1}").FormatWith(ItemName(give.Item), give.Quantity),
        _ => EventActionName(EventActionKind.HealParty)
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
        if (_eventOriginalId is not null) await Click(Place(_eventNew));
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
