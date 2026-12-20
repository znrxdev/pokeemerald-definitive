using Emerald.Content;
using Emerald.Forge.Core;
using Godot;

namespace Emerald.Forge.Studio;

public sealed partial class StudioMain : Control
{
    private Button _editLinks = null!;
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
    private CheckButton _allowRunningCrossing = null!;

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
        _allowRunningCrossing = new CheckButton { Text = Tr("Allow running across the floor") };
        _doorFields.AddChild(_allowRunningCrossing);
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

    private void UpdateLinkCommands() => _editLinks.Visible = ActiveMap is not null;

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
        _allowRunningCrossing.ButtonPressed = drop?.AllowRunningCrossing == true;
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
        _allowRunningCrossing.Visible = LinkDrop;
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
            var drop = new NativeFloorDrop(new((int)_fromX.Value, (int)_fromY.Value), target.Id,
                new((int)_toX.Value, (int)_toY.Value), _allowRunningCrossing.ButtonPressed);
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
