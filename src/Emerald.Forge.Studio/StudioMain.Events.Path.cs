using Emerald.Content;
using Godot;

namespace Emerald.Forge.Studio;

public sealed partial class StudioMain
{
    private (string Id, string Name)[] EventActorChoices(bool includePlayer)
    {
        var ids = EventMap.EventActorIds();
        if (includePlayer)
            ids = ids.Prepend("PLAYER");
        return ids.Select(id => (id, IsInheritedEventActor(id) ? Tr("{0} (inherited)").FormatWith(id) : id)).ToArray();
    }

    private bool IsInheritedEventActor(string id) => EventMap.InheritedActors?.Any(actor => actor.Id == id) == true;

    private OptionButton EventActorPicker(string selected, string name, HashSet<string>? reserved = null)
    {
        var picker = new OptionButton { Name = name, FitToLongestItem = false, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        picker.AddItem("PLAYER");
        foreach (string id in EventMap.EventActorIds())
        {
            picker.AddItem(id);
            if (IsInheritedEventActor(id))
                picker.GetPopup().SetItemTooltip(picker.ItemCount - 1, Tr("Inherited campaign actor"));
        }
        picker.Select(-1);
        for (int i = 0; i < picker.ItemCount; i++)
        {
            string id = picker.GetItemText(i);
            if (id == selected) picker.Select(i);
            if (reserved?.Contains(id) == true) picker.SetItemDisabled(i, true);
        }
        return picker;
    }

    private void BuildPathEditor(int index, MoveActorAction move, Action<MoveActorAction> changed,
        HashSet<string>? reserved = null)
    {
        var map = EventMap;
        var columns = Row(12);
        _eventProperties.AddChild(columns);
        var controls = Column(6);
        controls.CustomMinimumSize = new Vector2(294, 0);
        columns.AddChild(controls);

        var actor = EventActorPicker(move.Actor, "RouteActor", reserved);
        AddField(controls, "Actor", actor);

        var segments = move.Segments.ToList();
        string? neighbor = move.ConnectedMap;
        var list = new ItemList { CustomMinimumSize = new Vector2(0, 69), SizeFlagsVertical = SizeFlags.ExpandFill };
        controls.AddChild(list);
        var values = Row(6);
        controls.AddChild(values);
        var direction = new OptionButton { Name = "RouteDirection", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        foreach (var facing in Enum.GetValues<NativeFacing>())
            direction.AddItem(Tr(facing.ToString()), (int)facing);
        values.AddChild(direction);
        var tiles = new SpinBox { Name = "RouteTiles", MinValue = 1, MaxValue = MoveActorAction.MaxSteps, Step = 1,
            CustomMinimumSize = new Vector2(116, 0), Suffix = Tr("tiles") };
        values.AddChild(tiles);

        var buttons = Row(4);
        controls.AddChild(buttons);
        int selected = 0;
        Button SegmentButton(string caption, string hint)
        {
            var button = new Button { Text = Tr(caption), TooltipText = Tr(hint) };
            buttons.AddChild(button);
            return button;
        }
        var add = SegmentButton("Add segment", "Append one tile, then edit its direction and length.");
        var up = SegmentButton("↑", "Move this segment earlier.");
        var down = SegmentButton("↓", "Move this segment later.");
        var remove = SegmentButton("Remove", "Remove the selected segment.");

        var preview = Column(5);
        preview.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        columns.AddChild(preview);
        var total = TextLabel("", 14, StudioTheme.Accent);
        preview.AddChild(total);
        var route = new Control
        {
            TextureFilter = TextureFilterEnum.Nearest, ClipContents = true,
            SizeFlagsVertical = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 116)
        };
        preview.AddChild(route);
        var start = EstimateStart();
        bool storyStart = _eventOriginal?.Story is not null;
        HBoxContainer? coordinates = null;
        SpinBox? startX = null, startY = null;
        var note = TextLabel("", 12, StudioTheme.Muted);
        if (storyStart || map.InheritedActors is { Length: > 0 })
        {
            // Un guion de entrada puede colocar al actor en otra casilla. La estimación nunca modifica el proyecto.
            coordinates = Row(4);
            preview.AddChild(coordinates);
            coordinates.AddChild(RouteLabel("Preview start"));
            startX = Axis("X", start.X, map.Width);
            startY = Axis("Y", start.Y, map.Height);
            coordinates.AddChild(startX);
            coordinates.AddChild(startY);
        }
        note.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        note.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
        note.CustomMinimumSize = new Vector2(0, 34);
        preview.AddChild(note);

        var timing = Row(7);
        _eventProperties.AddChild(timing);
        timing.AddChild(RouteLabel("Pace"));
        var speed = new OptionButton { Name = "RouteSpeed", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        foreach (var pace in Enum.GetValues<NativeWalkSpeed>())
            speed.AddItem(Tr(pace.ToString()), (int)pace);
        speed.Select(speed.GetItemIndex((int)move.Speed));
        timing.AddChild(speed);
        timing.AddChild(RouteLabel("Delay"));
        var delay = TickInput(move.StartDelayTicks, 0);
        delay.Name = "RouteDelay";
        timing.AddChild(delay);
        timing.AddChild(RouteLabel("End facing"));
        var finish = new OptionButton { Name = "RouteFacing", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        finish.AddItem(Tr("Last step"));
        foreach (var facing in Enum.GetValues<NativeFacing>())
            finish.AddItem(Tr(facing.ToString()), (int)facing + 1);
        finish.Select(move.FinishFacing is { } last ? finish.GetItemIndex((int)last + 1) : 0);
        timing.AddChild(finish);

        var turn = Row(7);
        _eventProperties.AddChild(turn);
        turn.AddChild(RouteLabel("Turn in place"));
        var turnSpeed = new OptionButton { Name = "RouteFinishSpeed", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        foreach (var pace in new[] { NativeWalkSpeed.Faster, NativeWalkSpeed.Fast })
        {
            var turnOnly = new MoveActorAction(move.Actor) { Path = [], FinishFacing = NativeFacing.Down, FinishSpeed = pace };
            turnSpeed.AddItem($"{Tr(pace.ToString())} · {TickDuration(turnOnly.DurationTicks)}", (int)pace);
        }
        turnSpeed.Select(turnSpeed.GetItemIndex((int)(move.FinishSpeed ?? NativeWalkSpeed.Faster)));
        turn.AddChild(turnSpeed);
        turn.AddChild(RouteLabel("Repetitions"));
        var count = new SpinBox { Name = "RouteFinishCount", MinValue = 1, MaxValue = MoveActorAction.MaxSteps,
            Value = move.FinishCount ?? 1 };
        turn.AddChild(count);

        if (reserved is null && CurrentEventActions().ElementAtOrDefault(index + 1) is MoveActorAction)
            Command(timing, "Group next move", () => GroupAdjacentMoves(index),
                "Start both routes together and wait for both actors to finish.");

        // El proyecto sigue intacto hasta aplicar el evento. La lista de segmentos pertenece al borrador.
        var path = new ScriptedPathPreview();
        var edge = Row(7);
        _eventProperties.AddChild(edge);
        edge.AddChild(RouteLabel("Connected map"));
        var edgeState = RouteLabel("");
        var connections = map.Connections;
        if (connections.Length > 0)
        {
            var target = new OptionButton { Name = "RouteConnection", SizeFlagsHorizontal = SizeFlags.ExpandFill, FitToLongestItem = false };
            target.AddItem(Tr("This map only"));
            foreach (var connection in connections)
                target.AddItem(Tr("{0} · {1} · offset {2}").FormatWith(Tr(connection.Direction.ToString()), connection.Map, connection.Offset));
            int match = Array.FindIndex(connections, connection => connection.Map == neighbor);
            if (neighbor is not null && match < 0)
            {
                target.AddItem(Tr("Missing · {0}").FormatWith(neighbor));
                target.SetItemDisabled(target.ItemCount - 1, true);
                target.Select(target.ItemCount - 1);
            }
            else target.Select(match + 1);
            target.ItemSelected += choice =>
            {
                neighbor = choice == 0 ? null : connections[(int)choice - 1].Map;
                UpdateDraft();
            };
            edge.AddChild(target);
        }
        else if (map.CampaignBase is not null || neighbor is not null)
        {
            var target = new LineEdit
            {
                Name = "RouteConnectionId", Text = neighbor ?? "", ClearButtonEnabled = true,
                PlaceholderText = Tr("Optional campaign map ID"), SizeFlagsHorizontal = SizeFlags.ExpandFill,
                TooltipText = Tr("Campaign links load at runtime. Use an existing neighbor ID and verify the crossing in Build & Play.")
            };
            target.TextChanged += text =>
            {
                neighbor = string.IsNullOrWhiteSpace(text) ? null : text.Trim();
                UpdateDraft();
            };
            edge.AddChild(target);
        }
        edge.AddChild(edgeState);
        add.Pressed += AppendSegment;
        up.Pressed += () => Shift(-1);
        down.Pressed += () => Shift(1);
        remove.Pressed += RemoveSegment;
        route.Draw += () => path.Draw(route, _canvas.PreviewTexture, selected);
        list.ItemSelected += item => SelectSegment((int)item);
        actor.ItemSelected += _ =>
        {
            start = EstimateStart();
            startX?.SetValueNoSignal(start.X);
            startY?.SetValueNoSignal(start.Y);
            UpdateDraft();
        };
        direction.ItemSelected += _ => EditSegment();
        tiles.ValueChanged += _ => EditSegment();
        speed.ItemSelected += _ => UpdateDraft();
        delay.ValueChanged += _ => UpdateDraft();
        finish.ItemSelected += _ => UpdateDraft();
        count.ValueChanged += _ => UpdateDraft();
        turnSpeed.ItemSelected += _ => UpdateDraft();
        if (startX is not null && startY is not null)
        {
            startX.ValueChanged += _ => Preview();
            startY.ValueChanged += _ => Preview();
        }
        RefreshList();

        NativePoint EstimateStart() => ScriptedPathPreview.Start(map, actor.Text, CurrentEventActions().Take(index));

        SpinBox Axis(string axis, int position, int size) => new()
        {
            Name = "Preview" + axis, Prefix = axis,
            MinValue = -SetActorPositionAction.MaxConnectedDepth,
            MaxValue = size + SetActorPositionAction.MaxConnectedDepth - 1, Value = position,
            CustomMinimumSize = new Vector2(82, 0),
            TooltipText = Tr("Preview only. A map event may change the actual starting tile.")
        };

        void RefreshList()
        {
            list.Clear();
            for (int i = 0; i < segments.Count; i++)
                list.AddItem(Caption(i));
            SelectSegment(selected);
        }

        string Caption(int i) => $"{i + 1:00}    {Tr(segments[i].Direction.ToString())}  ×  {segments[i].Tiles}";

        void SelectSegment(int i)
        {
            bool turnOnly = segments.Count == 0;
            direction.Disabled = turnOnly;
            tiles.Editable = !turnOnly;
            speed.Disabled = turnOnly;
            finish.SetItemDisabled(0, turnOnly);
            if (turnOnly)
            {
                selected = -1;
                up.Disabled = down.Disabled = remove.Disabled = true;
                Preview();
                return;
            }
            selected = i;
            list.Select(i);
            list.EnsureCurrentIsVisible();
            direction.Select(direction.GetItemIndex((int)segments[i].Direction));
            tiles.MaxValue = MoveActorAction.MaxSteps;
            tiles.SetValueNoSignal(segments[i].Tiles);
            up.Disabled = i == 0;
            down.Disabled = i == segments.Count - 1;
            Preview();
        }

        void Preview()
        {
            int distance = segments.Sum(segment => segment.Tiles);
            add.Disabled = distance >= MoveActorAction.MaxSteps;
            if (selected >= 0)
                tiles.MaxValue = MoveActorAction.MaxSteps - distance + segments[selected].Tiles;
            remove.Disabled = segments.Count == 0 || segments.Count == 1 && (finish.Selected == 0 || move.ConnectedMap is not null);
            remove.TooltipText = Tr("Set an end facing and clear the connected map to remove the last tile and turn in place.");
            edge.Visible = edge.GetChildCount() > 2 && actor.Text != "PLAYER" && distance > 0;
            turn.Visible = finish.Selected != 0;
            _eventPropertiesScroll.CustomMinimumSize = new Vector2(0,
                (reserved is null ? 252 : 294) + (edge.Visible ? 38 : 0) + (turn.Visible ? 38 : 0));
            total.Text = Tr("Route · {0} / {1} tiles · {2}").FormatWith(distance, MoveActorAction.MaxSteps, TickDuration(move.DurationTicks));
            speed.TooltipText = Tr("{0} ticks per tile").FormatWith(move.TicksPerTile);
            bool dynamicStart = storyStart || IsInheritedEventActor(actor.Text);
            if (coordinates is not null)
                coordinates.Visible = dynamicStart;
            if (dynamicStart && startX is not null && startY is not null)
                start = new((int)startX.Value, (int)startY.Value);
            path.Project(map, start, segments, move.ConnectedMap);
            edgeState.Text = path.CrossesEdge ? Tr("Crosses edge · verify in game")
                : path.AtBoundary ? Tr("Reaches boundary") : Tr("Inside map");
            note.TooltipText = path.Warning is { } warning ? Tr(warning) : actor.Text == "PLAYER"
                ? Tr("Estimate from spawn. The player's actual starting tile depends on the trigger.")
                : IsInheritedEventActor(actor.Text)
                    ? Tr("Inherited actors may start at a different position. Set a preview start or use an earlier placement action.")
                    : Tr("Estimated from placement and earlier moves. Test collisions with Build & Play.");
            note.Text = dynamicStart ? path.Warning is null ? Tr("Estimate") : Tr("Check terrain") : note.TooltipText;
            note.AddThemeColorOverride("font_color", path.Warning is null ? StudioTheme.Muted : StudioTheme.Error);
            route.QueueRedraw();
        }

        if (map.CampaignBase is not null)
        {
            var doorway = new CheckBox { Text = Tr("End at an open doorway"), ButtonPressed = move.EnterDoor };
            _eventProperties.AddChild(doorway);
            doorway.Toggled += entered =>
            {
                move = move with { EnterDoor = entered };
                UpdateDraft();
            };
        }

        void UpdateDraft()
        {
            move = MoveActorAction.FromPath(actor.Text, segments.ToArray()) with
            {
                Speed = (NativeWalkSpeed)speed.GetSelectedId(),
                StartDelayTicks = (int)delay.Value,
                EnterDoor = move.EnterDoor && segments.Count > 0 && neighbor is null,
                ConnectedMap = actor.Text == "PLAYER" || segments.Count == 0 ? null : neighbor,
                FinishFacing = finish.Selected == 0 ? null : (NativeFacing)(finish.GetSelectedId() - 1),
                FinishCount = finish.Selected == 0 || count.Value == 1 ? null : (int)count.Value,
                FinishSpeed = finish.Selected != 0 && turnSpeed.GetSelectedId() == (int)NativeWalkSpeed.Fast
                    ? NativeWalkSpeed.Fast : null
            };
            changed(move);
            Preview();
        }

        void EditSegment()
        {
            segments[selected] = new((NativeFacing)direction.GetSelectedId(), (int)tiles.Value);
            list.SetItemText(selected, Caption(selected));
            UpdateDraft();
        }

        void AppendSegment()
        {
            segments.Add(new(selected < 0 ? move.FinishFacing ?? NativeFacing.Down : segments[selected].Direction, 1));
            selected = segments.Count - 1;
            RefreshList();
            UpdateDraft();
        }

        void RemoveSegment()
        {
            segments.RemoveAt(selected);
            selected = Math.Min(selected, segments.Count - 1);
            RefreshList();
            UpdateDraft();
        }

        void Shift(int offset)
        {
            int next = selected + offset;
            (segments[selected], segments[next]) = (segments[next], segments[selected]);
            selected = next;
            RefreshList();
            UpdateDraft();
        }
    }
}
