using Emerald.Content;
using Godot;

namespace Emerald.Forge.Studio;

public sealed partial class StudioMain
{
    private void BuildPathEditor(int index, MoveActorAction move)
    {
        var map = ActiveMap!;
        var columns = Row(12);
        _eventProperties.AddChild(columns);
        var controls = Column(6);
        controls.CustomMinimumSize = new Vector2(294, 0);
        columns.AddChild(controls);

        var actor = new OptionButton { FitToLongestItem = false, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        actor.AddItem("PLAYER");
        foreach (var npc in map.Actors)
            actor.AddItem(npc.Id);
        actor.Select(Array.FindIndex(map.Actors, npc => npc.Id == move.Actor) + 1);
        AddField(controls, "Actor", actor);

        var segments = move.Segments.ToList();
        var list = new ItemList { CustomMinimumSize = new Vector2(0, 87), SizeFlagsVertical = SizeFlags.ExpandFill };
        controls.AddChild(list);
        var values = Row(6);
        controls.AddChild(values);
        var direction = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        foreach (var facing in Enum.GetValues<NativeFacing>())
            direction.AddItem(Tr(facing.ToString()), (int)facing);
        values.AddChild(direction);
        var tiles = new SpinBox { MinValue = 1, MaxValue = MoveActorAction.MaxSteps, Step = 1,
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
            SizeFlagsVertical = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 132)
        };
        preview.AddChild(route);
        var note = TextLabel("", 12, StudioTheme.Muted);
        note.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        preview.AddChild(note);

        // El proyecto sigue intacto hasta aplicar el evento. La lista de segmentos pertenece al borrador.
        var path = new ScriptedPathPreview();
        add.Pressed += AppendSegment;
        up.Pressed += () => Shift(-1);
        down.Pressed += () => Shift(1);
        remove.Pressed += RemoveSegment;
        route.Draw += () => path.Draw(route, _canvas.PreviewTexture, selected);
        list.ItemSelected += item => SelectSegment((int)item);
        actor.ItemSelected += _ => UpdateDraft();
        direction.ItemSelected += _ => EditSegment();
        tiles.ValueChanged += _ => EditSegment();
        RefreshList();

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
            total.Text = Tr("Route preview · {0} / {1} tiles").FormatWith(distance, MoveActorAction.MaxSteps);
            path.Project(map, actor.Text, segments, CurrentEventActions().Take(index));
            note.Text = path.Warning is { } warning ? Tr(warning) :
                Tr("Estimated from placement and prior moves in this branch. Use Build & Play to test collisions.");
            route.QueueRedraw();
        }

        void UpdateDraft()
        {
            UpdateEventAction<MoveActorAction>(index, _ => MoveActorAction.FromPath(actor.Text, segments.ToArray()));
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
