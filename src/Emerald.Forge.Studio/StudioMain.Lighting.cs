using Emerald.Content;
using Emerald.Forge.Core;
using Godot;

namespace Emerald.Forge.Studio;

public sealed partial class StudioMain
{
    private Button _lightingButton = null!;
    private ConfirmationDialog? _lightingDialog;

    private void EditLighting()
    {
        if (ActiveMap is not { } map || _source is null) return;
        _lightingDialog?.QueueFree();
        var dialog = new ConfirmationDialog { Title = Tr("Field lighting"), OkButtonText = Tr("Apply") };
        _lightingDialog = dialog;
        AddChild(dialog);
        var form = new VBoxContainer();
        dialog.AddChild(form);
        var enabled = new CheckButton { Text = Tr("Darken map"), ButtonPressed = map.Lighting != null };
        var flash = new CheckButton { Text = Tr("Allow Flash with the Knuckle Badge"), ButtonPressed = map.Lighting?.AllowFlash ?? true };
        var radius = new SpinBox { MinValue = 8, MaxValue = 112, Value = map.Lighting?.Radius ?? 32 };
        var growth = new SpinBox { MinValue = 0, MaxValue = 64, Value = map.Lighting?.PixelsPerVictory ?? 0 };
        var badge = new SpinBox { MinValue = 0, MaxValue = 8, Value = map.Lighting?.ClearOnBadge ?? 0 };
        form.AddChild(enabled);
        form.AddChild(flash);
        form.AddChild(new Label { Text = Tr("Visible radius in pixels") });
        form.AddChild(radius);
        form.AddChild(new Label { Text = Tr("Extra pixels per defeated sight trainer") });
        form.AddChild(growth);
        form.AddChild(new Label { Text = Tr("Clear darkness after badge (0 = never)") });
        form.AddChild(badge);
        void EnableControls(bool on)
        {
            flash.Disabled = !on;
            radius.Editable = growth.Editable = badge.Editable = on;
        }
        enabled.Toggled += EnableControls;
        EnableControls(enabled.ButtonPressed);
        dialog.Confirmed += () => TryWork(() => CommitObject(ForgeWorkspace.SetLighting(
            _source.Project, map.Id, enabled.ButtonPressed
                ? new NativeLighting((int)radius.Value, flash.ButtonPressed, (int)growth.Value,
                    badge.Value == 0 ? null : (int)badge.Value) : null)));
        dialog.PopupCentered(new Vector2I(420, 350));
    }
}
