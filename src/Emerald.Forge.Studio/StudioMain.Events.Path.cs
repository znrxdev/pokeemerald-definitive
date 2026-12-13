using Emerald.Content;
using Godot;

namespace Emerald.Forge.Studio;

public sealed partial class StudioMain
{
    private void BuildPathEditor(int index, MoveActorAction move, Action<MoveActorAction> changed,
        HashSet<string>? reserved = null)
    {
        var map = ActiveMap!;
        var columns = Row(12);
        _eventProperties.AddChild(columns);
        var controls = Column(6);
        controls.CustomMinimumSize = new Vector2(294, 0);
        columns.AddChild(controls);

        var actor = new OptionButton { Name = "RouteActor", FitToLongestItem = false, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        actor.AddItem("PLAYER");
        foreach (var npc in map.Actors)
            actor.AddItem(npc.Id);
        actor.Select(Array.FindIndex(map.Actors, npc => npc.Id == move.Actor) + 1);
        for (int i = 0; i < actor.ItemCount; i++)
            actor.SetItemDisabled(i, reserved?.Contains(actor.GetItemText(i)) == true);
        AddField(controls, "Actor", actor);

        var segments = move.Segments.ToList();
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
        bool dynamicStart = _eventOriginal?.Story is not null;
        SpinBox? startX = null, startY = null;
        var note = TextLabel("", 12, StudioTheme.Muted);
        if (dynamicStart)
        {
            // Un guion de entrada puede colocar al actor en otra casilla. La estimación nunca modifica el proyecto.
            var coordinates = Row(4);
            preview.AddChild(coordinates);
            coordinates.AddChild(RouteLabel("Preview start"));
            startX = Axis("X", start.X, map.Width);
            startY = Axis("Y", start.Y, map.Height);
            coordinates.AddChild(startX);
            coordinates.AddChild(startY);
            note.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            coordinates.AddChild(note);
        }
        else
        {
            note.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            note.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
            note.CustomMinimumSize = new Vector2(0, 34);
            preview.AddChild(note);
        }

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
        if (reserved is null && CurrentEventActions().ElementAtOrDefault(index + 1) is MoveActorAction)
            Command(timing, "Group next move", () => GroupAdjacentMoves(index),
                "Start both routes together and wait for both actors to finish.");

        // El proyecto sigue intacto hasta aplicar el evento. La lista de segmentos pertenece al borrador.
        var path = new ScriptedPathPreview();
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
        if (startX is not null && startY is not null)
        {
            startX.ValueChanged += _ => Preview();
            startY.ValueChanged += _ => Preview();
        }
        RefreshList();

        NativePoint EstimateStart() => ScriptedPathPreview.Start(map, actor.Text, CurrentEventActions().Take(index));

        SpinBox Axis(string axis, int position, int size) => new()
        {
            Name = "Preview" + axis, Prefix = axis, MaxValue = size - 1, Value = position,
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
            selected = i;
            list.Select(i);
            list.EnsureCurrentIsVisible();
            direction.Select(direction.GetItemIndex((int)segments[i].Direction));
            tiles.MaxValue = MoveActorAction.MaxSteps;
            tiles.SetValueNoSignal(segments[i].Tiles);
            up.Disabled = i == 0;
            down.Disabled = i == segments.Count - 1;
            remove.Disabled = segments.Count == 1;
            Preview();
        }

        void Preview()
        {
            int distance = segments.Sum(segment => segment.Tiles);
            add.Disabled = distance >= MoveActorAction.MaxSteps;
            tiles.MaxValue = MoveActorAction.MaxSteps - distance + segments[selected].Tiles;
            total.Text = Tr("Route · {0} / {1} tiles · {2}").FormatWith(distance, MoveActorAction.MaxSteps, TickDuration(move.DurationTicks));
            speed.TooltipText = Tr("{0} ticks per tile").FormatWith(move.TicksPerTile);
            if (startX is not null && startY is not null)
                start = new((int)startX.Value, (int)startY.Value);
            path.Project(map, start, segments);
            note.TooltipText = path.Warning is { } warning ? Tr(warning) : actor.Text == "PLAYER"
                ? Tr("Estimate from spawn. The player's actual starting tile depends on the trigger.")
                : Tr("Estimated from placement and earlier moves. Test collisions with Build & Play.");
            note.Text = dynamicStart ? path.Warning is null ? Tr("Estimate") : Tr("Check terrain") : note.TooltipText;
            note.AddThemeColorOverride("font_color", path.Warning is null ? StudioTheme.Muted : StudioTheme.Error);
            route.QueueRedraw();
        }

        void UpdateDraft()
        {
            move = MoveActorAction.FromPath(actor.Text, segments.ToArray()) with
            {
                Speed = (NativeWalkSpeed)speed.GetSelectedId(),
                StartDelayTicks = (int)delay.Value,
                FinishFacing = finish.Selected == 0 ? null : (NativeFacing)(finish.GetSelectedId() - 1)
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
            segments.Add(new(segments[selected].Direction, 1));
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
