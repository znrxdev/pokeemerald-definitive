using Emerald.Content;
using Emerald.Forge.Core;
using Godot;

namespace Emerald.Forge.Studio;

public sealed partial class StudioMain : Control
{
    private Button _editLinks = null!;
    private Button _editCycling = null!;
    private ConfirmationDialog _linkDialog = null!;
    private OptionButton _linkKind = null!;
    private OptionButton _linkTarget = null!;
    private OptionButton _linkDirection = null!;
    private SpinBox _linkOffset = null!;
    private VBoxContainer _edgeFields = null!;
    private VBoxContainer _doorFields = null!;
    private LineEdit _fromWarp = null!;
    private LineEdit _toWarp = null!;
    private SpinBox _fromX = null!;
    private SpinBox _fromY = null!;
    private SpinBox _toX = null!;
    private SpinBox _toY = null!;
    private Label _edgePreview = null!;
    private Label _linkError = null!;
    private string[] _linkTargets = [];
    private bool LinksDialogOpen => _linkDialog.Visible;
    private bool LinkDoor => _linkKind.Selected == 1;
    private bool LinkDrop => _linkKind.Selected == 2;
    private OptionButton _crossingMode = null!;
    private OptionButton _crossingBike = null!;
    private SpinBox _crossingSpeed = null!;
    private CheckButton _crossingContinuous = null!;
    private VBoxContainer _crossingFields = null!;

    private void BuildLinksDialog()
    {
        _linkDialog = new ConfirmationDialog { Title = Tr("Map links"), OkButtonText = Tr("Apply"), DialogHideOnOk = false };
        AddChild(_linkDialog);
        var form = Column(8);
        _linkDialog.AddChild(form);
        _linkKind = new OptionButton();
        _linkKind.AddItem(Tr("Reciprocal map connection"));
        _linkKind.AddItem(Tr("Paired doors"));
        _linkKind.AddItem(Tr("Fragile floor drop"));
        _linkKind.ItemSelected += _ => UpdateLinkPreview();
        AddField(form, "Type", _linkKind);
        _linkTarget = new OptionButton();
        _linkTarget.ItemSelected += _ => { UpdateTargetBounds(); UpdateLinkPreview(); };
        AddField(form, "Destination map", _linkTarget);

        _edgeFields = Column(5);
        form.AddChild(_edgeFields);
        _linkDirection = FacingOptions();
        _linkDirection.ItemSelected += _ => UpdateLinkPreview();
        AddField(_edgeFields, "Source edge", _linkDirection);
        _linkOffset = new SpinBox { MinValue = -255, MaxValue = 255, Step = 1 };
        _linkOffset.ValueChanged += _ => UpdateLinkPreview();
        AddField(_edgeFields, "Offset in cells", _linkOffset);
        _edgePreview = new Label { TooltipText = Tr("Matching positions are vertically aligned. A dot is walkable and a hash mark is blocked.") };
        _edgePreview.AddThemeFontOverride("font", new SystemFont { FontNames = ["Consolas", "monospace"] });
        var preview = new ScrollContainer
        {
            CustomMinimumSize = new Vector2(0, 120), VerticalScrollMode = ScrollContainer.ScrollMode.Disabled,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Auto
        };
        preview.AddChild(_edgePreview);
        _edgeFields.AddChild(preview);

        _doorFields = Column(5);
        form.AddChild(_doorFields);
        _fromWarp = new LineEdit { Text = "source-door" };
        _toWarp = new LineEdit { Text = "return-door" };
        AddField(_doorFields, "Door ID", _fromWarp);
        AddField(_doorFields, "Return door ID", _toWarp);
        _fromX = Coordinate();
        _fromY = Coordinate();
        _toX = Coordinate();
        _toY = Coordinate();
        AddField(_doorFields, "Source cell (X, Y)", Pair(_fromX, _fromY));
        AddField(_doorFields, "Arrival cell (X, Y)", Pair(_toX, _toY));
        _crossingFields = Column(5);
        _doorFields.AddChild(_crossingFields);
        _crossingMode = new OptionButton();
        foreach (var mode in new[] { "Fall on every entry", "Walking", "Running", "Cycling" })
            _crossingMode.AddItem(Tr(mode));
        AddField(_crossingFields, "Cross without falling", _crossingMode);
        _crossingBike = new OptionButton();
        foreach (var kind in new[] { "Any bicycle", "Mach Bike", "Acro Bike" })
            _crossingBike.AddItem(Tr(kind));
        AddField(_crossingFields, "Required bicycle", _crossingBike);
        _crossingSpeed = new SpinBox { MinValue = 1, MaxValue = 3, Value = 3, Step = 1 };
        AddField(_crossingFields, "Minimum cycling speed", _crossingSpeed);
        _crossingContinuous = new CheckButton { Text = Tr("Keep moving without stopping or turning"), ButtonPressed = true };
        _crossingFields.AddChild(_crossingContinuous);
        _crossingMode.ItemSelected += _ => UpdateLinkPreview();
        _crossingBike.ItemSelected += _ => UpdateLinkPreview();
        _linkError = FormError(form);
        _linkDialog.GetOkButton().Pressed += () => ApplyObjectForm(_linkDialog, _linkError, SaveLink);
        _linkDialog.AddButton(Tr("Remove link"), true, "remove");
        _linkDialog.CustomAction += action =>
        {
            if (action == "remove") ApplyObjectForm(_linkDialog, _linkError, RemoveLink);
        };
    }

    private static HBoxContainer Pair(Control left, Control right)
    {
        var row = Row(7);
        row.AddChild(left);
        row.AddChild(right);
        return row;
    }

    private void UpdateLinkCommands()
    {
        _editLinks.Visible = ActiveMap is not null;
        _editCycling.Visible = ActiveMap is not null;
    }

    private void EditCellVariants()
    {
        if (ActiveMap is not { } map) return;
        var dialog = new ConfirmationDialog { Name = "CellVariantsDialog", Title = Tr("Flag-driven cell variants") };
        var content = new VBoxContainer();
        content.AddChild(TextLabel("Set one tile per visual layer. Use null to erase a layer tile.", 12));
        var editor = new TextEdit
        {
            Name = "CellVariantsEditor",
            CustomMinimumSize = new Vector2(540, 270),
            Text = System.Text.Json.JsonSerializer.Serialize(map.CellVariants ?? [], NativeContentJson.Options)
        };
        content.AddChild(editor);
        var error = new Label();
        content.AddChild(error);
        dialog.AddChild(content);
        dialog.GetOkButton().Text = Tr("Apply");
        dialog.DialogHideOnOk = false;
        AddChild(dialog);
        dialog.Confirmed += () =>
        {
            try
            {
                var variants = NativeContentFiles.Parse<NativeCellVariant[]>(System.Text.Encoding.UTF8.GetBytes(editor.Text));
                var edited = ForgeWorkspace.SetCellVariants(_source!.Project, map.Id, variants.Length == 0 ? null : variants);
                var diagnostics = ForgeWorkspace.Validate(_source with { Project = edited });
                if (diagnostics.Count > 0)
                {
                    error.Text = diagnostics[0].Message;
                    return;
                }
                CommitObject(edited);
                dialog.QueueFree();
            }
            catch (Exception exception) when (exception is System.Text.Json.JsonException or InvalidDataException)
            {
                error.Text = exception.Message;
            }
        };
        dialog.Canceled += dialog.QueueFree;
        dialog.PopupCentered(new Vector2I(600, 380));
    }

    private void EditCycling()
    {
        if (ActiveMap is not { } map) return;
        var dialog = new ConfirmationDialog { Title = Tr("Cycling permission") };
        AddChild(dialog);
        var options = new OptionButton();
        foreach (var description in new[] { "Inherit map permission", "Allow bicycles", "Forbid bicycles" })
            options.AddItem(Tr(description));
        options.Select(map.AllowCycling is null ? 0 : map.AllowCycling.Value ? 1 : 2);
        dialog.AddChild(options);
        dialog.Confirmed += () =>
        {
            TryWork(() => CommitObject(ForgeWorkspace.SetCycling(_source!.Project, map.Id, options.Selected switch
            {
                1 => true,
                2 => false,
                _ => null
            })));
            dialog.QueueFree();
        };
        dialog.Canceled += dialog.QueueFree;
        dialog.PopupCentered(new Vector2I(325, 110));
    }

    private void ShowLinks()
    {
        if (_source is not { } source || ActiveMap is not { } map) return;
        var targets = source.Project.Maps.Where(item => item.Id != map.Id).OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase).ToArray();
        _linkTargets = targets.Select(item => item.Id).ToArray();
        _linkTarget.Clear();
        foreach (var target in targets) _linkTarget.AddItem($"{target.Name} ({target.Id})");
        if (targets.Length > 0) _linkTarget.Select(0);
        var from = _inspected ?? map.Spawn;
        var instance = InstanceAt(from);
        if (instance is not null)
        {
            var prefab = ForgeWorkspace.Prefab(source.Project, instance.Prefab);
            if (prefab.Attachments.FirstOrDefault(item => item.Kind == NativeAttachmentKind.Door) is { } attachment)
                from = ForgeWorkspace.AttachmentAt(prefab, instance, attachment.Id);
        }
        var existing = map.Warps.FirstOrDefault(warp => warp.At == from);
        _fromWarp.Text = existing?.Id ?? "source-door";
        _toWarp.Text = existing?.Destination ?? "return-door";
        _fromX.MaxValue = map.Width - 1;
        _fromY.MaxValue = map.Height - 1;
        _fromX.Value = from.X;
        _fromY.Value = from.Y;
        var drop = (map.FloorDrops ?? []).FirstOrDefault(item => item.At == from);
        _linkKind.Select(drop is not null ? 2 : existing is not null || instance is not null ? 1 : 0);
        var crossing = drop?.EffectiveCrossing;
        _crossingMode.Select(crossing is null ? 0 : (int)crossing.Mode + 1);
        _crossingBike.Select(crossing?.Bike is { } kind ? (int)kind + 1 : 0);
        _crossingSpeed.MaxValue = crossing?.Bike == NativeBikeKind.Acro ? 1 : 3;
        _crossingSpeed.Value = crossing?.Mode == NativeCrossingMode.Cycling ? crossing.MinimumSpeed : 3;
        _crossingContinuous.ButtonPressed = crossing?.Continuous ?? true;
        _linkDirection.Select(_linkDirection.GetItemIndex((int)NativeFacing.Right));
        _linkOffset.SetValueNoSignal(0);
        if (existing is not null && Array.IndexOf(_linkTargets, existing.Map) is >= 0 and var index) _linkTarget.Select(index);
        UpdateTargetBounds();
        if (existing is not null && LinkedTarget() is { } oldTarget && oldTarget.Warps.FirstOrDefault(item => item.Id == existing.Destination) is { } exit)
        {
            _toX.Value = exit.At.X;
            _toY.Value = exit.At.Y;
        }
        if (drop is not null && Array.IndexOf(_linkTargets, drop.Map) is >= 0 and var dropIndex)
        {
            _linkTarget.Select(dropIndex);
            UpdateTargetBounds();
            _toX.Value = drop.Arrival.X;
            _toY.Value = drop.Arrival.Y;
        }
        _linkError.Text = targets.Length == 0 ? Tr("Create a second map to author a paired link.") : "";
        _linkDialog.GetOkButton().Disabled = targets.Length == 0;
        UpdateLinkPreview();
        _linkDialog.PopupCentered(new Vector2I(605, 365));
    }

    private NativeMap? LinkedTarget() => _linkTarget.Selected >= 0 && _linkTarget.Selected < _linkTargets.Length && _source is { } current
        ? ForgeWorkspace.MaterializeMap(current.Project, _linkTargets[_linkTarget.Selected]) : null;

    private void UpdateTargetBounds()
    {
        if (LinkedTarget() is not { } map) return;
        _toX.MaxValue = map.Width - 1;
        _toY.MaxValue = map.Height - 1;
        var adjacent = new NativePoint(map.Spawn.X, Math.Min(map.Spawn.Y + 1, map.Height - 1));
        _toX.Value = adjacent.X;
        _toY.Value = adjacent.Y;
    }

    private void UpdateLinkPreview()
    {
        _edgeFields.Visible = !LinkDoor && !LinkDrop;
        _doorFields.Visible = LinkDoor || LinkDrop;
        _fromWarp.GetParent<Control>().Visible = LinkDoor;
        _toWarp.GetParent<Control>().Visible = LinkDoor;
        _crossingFields.Visible = LinkDrop;
        bool cycling = LinkDrop && _crossingMode.Selected == (int)NativeCrossingMode.Cycling + 1;
        _crossingBike.GetParent<Control>().Visible = cycling;
        _crossingSpeed.GetParent<Control>().Visible = cycling;
        _crossingSpeed.MaxValue = _crossingBike.Selected == (int)NativeBikeKind.Acro + 1 ? 1 : 3;
        _crossingContinuous.Visible = LinkDrop && _crossingMode.Selected > 0;
        if (LinkDoor || LinkDrop || _composedMap is not { } map || LinkedTarget() is not { } target) return;
        var direction = (NativeFacing)_linkDirection.GetSelectedId();
        int offset = (int)_linkOffset.Value;
        var connection = new NativeConnection(direction, target.Id, offset);
        bool safe = NativeContentValidation.EdgesMeet(map, target, connection);
        string a = EdgeText(map, direction);
        string b = EdgeText(target, NativeLayout.Opposite(direction));
        if (offset < 0) a = new string(' ', -offset) + a;
        if (offset > 0) b = new string(' ', offset) + b;
        _edgePreview.Text = $"{map.Name}\n{a}\n{b}\n{target.Name}\n" +
            (safe ? Tr("A walkable crossing is aligned.") : Tr("No compatible walkable cells overlap."));
    }

    private static string EdgeText(NativeMap map, NativeFacing side)
    {
        bool horizontal = side is NativeFacing.Left or NativeFacing.Right;
        int border = side is NativeFacing.Left or NativeFacing.Up ? 0 : (horizontal ? map.Width : map.Height) - 1;
        return new string(Enumerable.Range(0, horizontal ? map.Height : map.Width).Select(along =>
        {
            var at = horizontal ? new NativePoint(border, along) : new(along, border);
            return NativeContentValidation.IsWalkable(map, at) && !map.Actors.Any(actor => actor.At == at) ? '.' : '#';
        }).ToArray());
    }

    private void SaveLink()
    {
        if (_source is not { } source || ActiveMap is not { } map || LinkedTarget() is not { } target) return;
        if (LinkDrop)
        {
            NativeFloorCrossing? crossing = null;
            if (_crossingMode.Selected > 0)
            {
                var mode = (NativeCrossingMode)(_crossingMode.Selected - 1);
                bool cycling = mode == NativeCrossingMode.Cycling;
                NativeBikeKind? bike = cycling && _crossingBike.Selected > 0
                    ? (NativeBikeKind)(_crossingBike.Selected - 1) : null;
                crossing = new(mode, bike, cycling ? (int)_crossingSpeed.Value : 0, _crossingContinuous.ButtonPressed);
            }
            var drop = new NativeFloorDrop(new((int)_fromX.Value, (int)_fromY.Value), target.Id,
                new((int)_toX.Value, (int)_toY.Value)) { Crossing = crossing };
            CommitObject(ForgeWorkspace.SetFloorDrop(source.Project, map.Id, drop));
            return;
        }
        var next = LinkDoor
            ? ForgeWorkspace.LinkWarps(source.Project, map.Id, _fromWarp.Text.Trim(), new((int)_fromX.Value, (int)_fromY.Value),
                target.Id, _toWarp.Text.Trim(), new((int)_toX.Value, (int)_toY.Value))
            : ForgeWorkspace.ConnectMaps(source.Project, map.Id, target.Id, (NativeFacing)_linkDirection.GetSelectedId(), (int)_linkOffset.Value);
        CommitObject(next);
    }

    private void RemoveLink()
    {
        if (_source is not { } source || ActiveMap is not { } map) return;
        if (LinkDrop)
        {
            CommitObject(ForgeWorkspace.RemoveFloorDrop(source.Project, map.Id, new((int)_fromX.Value, (int)_fromY.Value)));
            return;
        }
        CommitObject(LinkDoor
            ? ForgeWorkspace.UnlinkWarps(source.Project, map.Id, _fromWarp.Text.Trim())
            : ForgeWorkspace.DisconnectMaps(source.Project, map.Id, (NativeFacing)_linkDirection.GetSelectedId()));
    }
}
