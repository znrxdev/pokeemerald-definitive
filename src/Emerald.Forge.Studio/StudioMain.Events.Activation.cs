using Emerald.Content;
using Godot;

namespace Emerald.Forge.Studio;

public sealed partial class StudioMain
{
    private HBoxContainer _activationRow = null!;
    private OptionButton _activationPhase = null!;
    private LineEdit _activationVariable = null!;
    private SpinBox _activationValue = null!;

    private void BuildActivationControls(VBoxContainer editor)
    {
        _activationRow = Row(6);
        editor.AddChild(_activationRow);
        _activationRow.AddChild(TextLabel("Activation", 13, StudioTheme.Muted));
        _activationPhase = new OptionButton { Name = "ActivationPhase" };
        _activationPhase.AddItem(Tr("Manual"));
        _activationPhase.AddItem(Tr("On warp"));
        _activationPhase.AddItem(Tr("On frame"));
        _activationRow.AddChild(_activationPhase);
        _activationVariable = new LineEdit { Name = "ActivationVariable", PlaceholderText = "VAR_...",
            SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _activationRow.AddChild(_activationVariable);
        _activationValue = new SpinBox { Name = "ActivationValue", MinValue = 0, MaxValue = ushort.MaxValue,
            Step = 1, Prefix = "=" };
        _activationRow.AddChild(_activationValue);
        _activationPhase.ItemSelected += _ =>
        {
            _activationVariable.Visible = _activationValue.Visible = _activationPhase.Selected != 0;
            _eventDraftChanged = true;
        };
        _activationVariable.TextChanged += _ => _eventDraftChanged = true;
        _activationValue.ValueChanged += _ => _eventDraftChanged = true;
    }

    private void ResetActivationControls(NativeEvent? entry)
    {
        var activation = entry?.Story?.Activation;
        _activationRow.Visible = ActiveMap?.CampaignBase is not null && (entry is null || activation is not null ||
            entry is { Story: null, CampaignScript: null, CampaignDialogue: null, PokemonCenter: null,
                ConditionalDialogue: null, Scene: null });
        _activationPhase.Select(activation is null ? 0 : activation.Phase == ActivationPhase.Warp ? 1 : 2);
        _activationPhase.SetItemDisabled(0, activation is not null);
        _activationVariable.Text = activation?.Variable ?? "";
        _activationValue.SetValueNoSignal(activation?.Value ?? 0);
        _activationVariable.Visible = _activationValue.Visible = activation is not null;
    }

    private NativeEvent ApplyActivation(NativeEvent entry)
    {
        if (!_activationRow.Visible || _activationPhase.Selected == 0) return entry;
        var phase = _activationPhase.Selected == 1 ? ActivationPhase.Warp : ActivationPhase.Frame;
        string variable = _activationVariable.Text.Trim();
        var bindings = entry.Story ?? new StoryBindings([]);
        return entry with
        {
            Story = bindings with
            {
                Activation = new(phase, variable, checked((ushort)_activationValue.Value)),
                Variables = (bindings.Variables ?? []).Append(variable).Distinct(StringComparer.Ordinal).ToArray()
            }
        };
    }
}
