using Emerald.Content;
using Emerald.Forge.Core;
using Godot;

namespace Emerald.Forge.Studio;

public sealed partial class StudioMain
{
    private ConfirmationDialog _stepTriggerDialog = null!;
    private ItemList _stepTriggerList = null!;
    private LineEdit _stepTriggerId = null!, _stepTriggerVariable = null!;
    private SpinBox _stepTriggerX = null!, _stepTriggerY = null!, _stepTriggerValue = null!;
    private OptionButton _stepTriggerEvent = null!;
    private Label _stepTriggerNotice = null!;
    private Button _stepTriggerNew = null!, _stepTriggerSave = null!;
    private NativeStepTrigger[] _stepTriggerDraft = [];
    private string? _stepTriggerOriginalId;
    private string[] _stepTriggerEventIds = [];
    private bool _updatingStepTriggerList;

    private void BuildStepTriggerDialog()
    {
        _stepTriggerDialog = new ConfirmationDialog
        {
            Title = Tr("Coordinate step triggers"), OkButtonText = Tr("Apply triggers"), DialogHideOnOk = false
        };
        _stepTriggerDialog.Confirmed += ApplyStepTriggerDraft;
        var columns = Row(12);
        var navigation = Column(6);
        navigation.CustomMinimumSize = new Vector2(220, 0);
        _stepTriggerList = new ItemList { CustomMinimumSize = new Vector2(200, 190), SizeFlagsVertical = SizeFlags.ExpandFill };
        _stepTriggerList.ItemSelected += SelectStepTrigger;
        navigation.AddChild(_stepTriggerList);
        _stepTriggerNew = Command(navigation, "New trigger", BeginStepTrigger, "Create a trigger at the inspected map coordinate.");
        Command(navigation, "Remove trigger", RemoveStepTrigger, "Remove this trigger from the draft.");
        columns.AddChild(Panel(navigation, StudioTheme.Panel));

        var form = Column(7);
        _stepTriggerId = new LineEdit { MaxLength = 64 };
        AddField(form, "Trigger ID", _stepTriggerId);
        var position = Row(6);
        _stepTriggerX = TriggerCoordinate();
        _stepTriggerY = TriggerCoordinate();
        position.AddChild(_stepTriggerX);
        position.AddChild(_stepTriggerY);
        AddField(form, "Coordinate (X, Y)", position);
        _stepTriggerEvent = new OptionButton();
        AddField(form, "Event", _stepTriggerEvent);
        _stepTriggerVariable = new LineEdit { MaxLength = 64, PlaceholderText = Tr("e.g. garden-stage") };
        AddField(form, "World variable", _stepTriggerVariable);
        _stepTriggerValue = new SpinBox { MinValue = 0, MaxValue = ushort.MaxValue, Step = 1 };
        AddField(form, "Required value", _stepTriggerValue);
        _stepTriggerSave = Command(form, "Add / update draft trigger", () => SaveStepTriggerToDraft(), "Keep this trigger in the draft without saving the project yet.");
        _stepTriggerNotice = FormError(form);
        _stepTriggerNotice.CustomMinimumSize = new Vector2(0, 40);
        columns.AddChild(Panel(form, StudioTheme.Page));
        _stepTriggerDialog.AddChild(columns);
        _eventDialog.AddChild(_stepTriggerDialog);
    }

    private static SpinBox TriggerCoordinate() => new()
    {
        MinValue = 0, MaxValue = NativeContentValidation.MaxMapExtent - 1, Step = 1,
        CustomMinimumSize = new Vector2(86, 0)
    };

    private void ShowStepTriggers()
    {
        if (ActiveMap is not { } map) return;
        _stepTriggerDraft = map.StepTriggers ?? [];
        _stepTriggerEventIds = map.Events.Select(entry => entry.Id).Order(StringComparer.Ordinal).ToArray();
        _stepTriggerEvent.Clear();
        foreach (string id in _stepTriggerEventIds) _stepTriggerEvent.AddItem(id);
        _updatingStepTriggerList = true;
        _stepTriggerList.Clear();
        foreach (var trigger in _stepTriggerDraft.OrderBy(item => item.Id, StringComparer.Ordinal))
        {
            int item = _stepTriggerList.AddItem($"{trigger.Id} · ({trigger.At.X}, {trigger.At.Y}) → {trigger.Event}");
            _stepTriggerList.SetItemMetadata(item, trigger.Id);
        }
        _updatingStepTriggerList = false;
        _stepTriggerOriginalId = null;
        if (_stepTriggerList.ItemCount > 0)
        {
            _stepTriggerList.Select(0);
            SelectStepTrigger(0);
        }
        else BeginStepTrigger();
        _stepTriggerDialog.PopupCentered(new Vector2I(690, 440));
    }

    private void SelectStepTrigger(long selected)
    {
        if (_updatingStepTriggerList) return;
        string id = _stepTriggerList.GetItemMetadata((int)selected).AsString();
        if (_stepTriggerOriginalId is not null && !SaveStepTriggerToDraft(showNotice: false))
        {
            SelectStepTriggerById(_stepTriggerOriginalId);
            return;
        }
        if (_stepTriggerDraft.FirstOrDefault(item => item.Id == id) is not { } trigger) return;
        LoadStepTriggerForm(trigger);
    }

    private void LoadStepTriggerForm(NativeStepTrigger trigger)
    {
        _stepTriggerOriginalId = trigger.Id;
        _stepTriggerId.Text = trigger.Id;
        _stepTriggerId.Editable = false;
        _stepTriggerX.Value = trigger.At.X;
        _stepTriggerY.Value = trigger.At.Y;
        _stepTriggerEvent.Select(Array.IndexOf(_stepTriggerEventIds, trigger.Event));
        _stepTriggerVariable.Text = trigger.Variable;
        _stepTriggerValue.Value = trigger.Value;
        _stepTriggerNotice.Text = "";
    }

    private void BeginStepTrigger()
    {
        if (_stepTriggerOriginalId is not null && !SaveStepTriggerToDraft(showNotice: false)) return;
        _stepTriggerOriginalId = null;
        _stepTriggerId.Text = NextStepTriggerId();
        _stepTriggerId.Editable = true;
        _stepTriggerX.Value = _inspected?.X ?? 0;
        _stepTriggerY.Value = _inspected?.Y ?? 0;
        _stepTriggerEvent.Select(_stepTriggerEvent.ItemCount > 0 ? 0 : -1);
        _stepTriggerVariable.Clear();
        _stepTriggerValue.Value = 0;
        _stepTriggerList.DeselectAll();
        _stepTriggerNotice.Text = "";
    }

    private string NextStepTriggerId()
    {
        string id = "step-1";
        for (int n = 2; _stepTriggerDraft.Any(trigger => trigger.Id.Equals(id, StringComparison.OrdinalIgnoreCase)); n++)
            id = $"step-{n}";
        return id;
    }

    private bool SaveStepTriggerToDraft(bool showNotice = true)
    {
        void Notice(string message)
        {
            if (showNotice) _stepTriggerNotice.Text = message;
        }

        string id = _stepTriggerId.Text.Trim();
        if (!NativeContentValidation.IsId(id))
        {
            Notice(Tr("Start the trigger ID with a letter and use ASCII letters, digits, underscores or hyphens."));
            return false;
        }
        if (_stepTriggerEvent.Selected < 0 || _stepTriggerEvent.Selected >= _stepTriggerEventIds.Length)
        {
            Notice(Tr("Create an event before assigning a step trigger."));
            return false;
        }
        if (!NativeContentValidation.IsId(_stepTriggerVariable.Text.Trim()))
        {
            Notice(Tr("Enter a valid world variable ID."));
            return false;
        }
        if (_stepTriggerOriginalId is null && _stepTriggerDraft.Any(trigger => trigger.Id.Equals(id, StringComparison.OrdinalIgnoreCase)))
        {
            Notice(Tr("A step trigger already uses this ID."));
            return false;
        }
        var trigger = new NativeStepTrigger(id, new((int)_stepTriggerX.Value, (int)_stepTriggerY.Value),
            _stepTriggerEventIds[_stepTriggerEvent.Selected], _stepTriggerVariable.Text.Trim(), (ushort)_stepTriggerValue.Value);
        if (_stepTriggerOriginalId is { } original)
            _stepTriggerDraft = _stepTriggerDraft.Select(item => item.Id == original ? trigger : item).ToArray();
        else
            _stepTriggerDraft = [.. _stepTriggerDraft, trigger];
        RefreshStepTriggerList(id);
        _stepTriggerOriginalId = id;
        _stepTriggerId.Editable = false;
        _stepTriggerNotice.Text = "";
        return true;
    }

    private void RefreshStepTriggerList(string? selectedId)
    {
        _updatingStepTriggerList = true;
        _stepTriggerList.Clear();
        foreach (var trigger in _stepTriggerDraft.OrderBy(item => item.Id, StringComparer.Ordinal))
        {
            int item = _stepTriggerList.AddItem($"{trigger.Id} · ({trigger.At.X}, {trigger.At.Y}) → {trigger.Event}");
            _stepTriggerList.SetItemMetadata(item, trigger.Id);
            if (trigger.Id == selectedId) _stepTriggerList.Select(item);
        }
        _updatingStepTriggerList = false;
    }

    private void SelectStepTriggerById(string? id)
    {
        if (id is null) return;
        for (int index = 0; index < _stepTriggerList.ItemCount; index++)
            if (_stepTriggerList.GetItemMetadata(index).AsString() == id)
            {
                _stepTriggerList.Select(index);
                break;
            }
    }

    private void RemoveStepTrigger()
    {
        if (_stepTriggerOriginalId is not { } id) return;
        _stepTriggerDraft = _stepTriggerDraft.Where(trigger => trigger.Id != id).ToArray();
        _stepTriggerOriginalId = null;
        RefreshStepTriggerList(null);
        BeginStepTrigger();
    }

    private void ApplyStepTriggerDraft()
    {
        bool uncommittedNew = _stepTriggerOriginalId is null &&
            (_stepTriggerVariable.Text.Trim().Length > 0 || _stepTriggerId.Text.Trim() != NextStepTriggerId() ||
                _stepTriggerX.Value != (_inspected?.X ?? 0) || _stepTriggerY.Value != (_inspected?.Y ?? 0) ||
                _stepTriggerEvent.Selected > 0 || _stepTriggerValue.Value != 0);
        if ((_stepTriggerOriginalId is not null || uncommittedNew) && !SaveStepTriggerToDraft()) return;
        if (_source is not { } source || ActiveMap is not { } map) return;
        try
        {
            NativeProject draft = ForgeWorkspace.Apply(source.Project, map.Id,
                new ForgeChanges(StepTriggers: _stepTriggerDraft));
            var diagnostics = ForgeWorkspace.Validate(source with { Project = draft });
            if (diagnostics.Count > 0)
            {
                var before = ForgeWorkspace.Validate(source);
                var introduced = diagnostics.Where(issue => !before.Contains(issue) ||
                    issue.Location.StartsWith($"maps/{map.Id}/stepTriggers/", StringComparison.Ordinal)).ToArray();
                if (introduced.Length > 0) throw new NativeContentException(introduced);
            }
            Commit(draft);
            _stepTriggerDialog.Hide();
            SelectCurrentEvent();
        }
        catch (Exception error) when (IsWorkspaceError(error))
        {
            _stepTriggerNotice.Text = error is NativeContentException content
                ? content.Diagnostics[0].Message : error.Message;
        }
    }
}
