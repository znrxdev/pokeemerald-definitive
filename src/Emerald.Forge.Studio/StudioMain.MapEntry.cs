using Emerald.Content;
using Emerald.Forge.Core;
using Godot;

namespace Emerald.Forge.Studio;

public sealed partial class StudioMain
{
    private Button _mapEntryButton = null!;
    private ConfirmationDialog? _mapEntryDialog;

    private void ShowMapEntry()
    {
        if (_source is not { } source || ActiveMap is not { CampaignBase: not null } map) return;
        var dialog = new ConfirmationDialog
        {
            Title = Tr("Map entry") + " · " + map.Name,
            OkButtonText = Tr("Apply entry"), DialogHideOnOk = false
        };
        _mapEntryDialog = dialog;
        AddChild(dialog);
        dialog.VisibilityChanged += () =>
        {
            if (!dialog.Visible)
            {
                _mapEntryDialog = null;
                dialog.QueueFree();
            }
        };
        var body = Column(9);
        dialog.AddChild(body);
        body.AddChild(TextLabel("Runs on normal entry. Continue restores saved positions without running these rules.", 14));
        var enabled = new CheckButton { Text = Tr("Use native entry rules"), ButtonPressed = map.OnTransition != null };
        body.AddChild(enabled);
        var tabs = new TabContainer { SizeFlagsVertical = SizeFlags.ExpandFill, Visible = enabled.ButtonPressed };
        body.AddChild(tabs);
        enabled.Toggled += show => tabs.Visible = show;
        var notice = TextLabel("", 13, StudioTheme.Muted);
        notice.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        body.AddChild(notice);
        var entry = map.OnTransition ?? new NativeMapEntry(null, [], []);
        var visited = EventIdInput(entry.VisitedFlag ?? "");
        visited.Name = "EntryVisited";
        visited.PlaceholderText = Tr("Optional FLAG_…");
        var visit = Tab("Visit");
        visit.AddChild(TextLabel("Set this campaign flag each time the player enters the map.", 14));
        AddField(visit, "Visited flag", visited);

        var placements = entry.Placements.ToList();
        var positions = Tab("Positions");
        var variables = entry.Variables.ToList();
        var progress = Tab("Variables");
        var avatar = entry.AvatarGraphics;
        var graphics = Tab("Protagonist");
        BuildPositions();
        BuildVariables();
        BuildGraphics();

        dialog.Confirmed += () =>
        {
            try
            {
                var flag = visited.Text.Trim();
                NativeMapEntry? changed = enabled.ButtonPressed
                    ? new(flag.Length == 0 ? null : flag, placements.ToArray(), variables.ToArray(), avatar) : null;
                var updated = ForgeWorkspace.SetMapEntry(source.Project, map.Id, changed);
                var errors = ForgeWorkspace.Validate(source with { Project = updated });
                if (errors.Count > 0)
                {
                    notice.Text = $"{errors[0].Location} · {errors[0].Message}";
                    return;
                }
                Commit(updated);
                dialog.Hide();
            }
            catch (Exception error) when (IsWorkspaceError(error)) { notice.Text = error.Message; }
        };
        dialog.PopupCentered(new Vector2I(720, 520));

        VBoxContainer Tab(string label)
        {
            var scroll = new ScrollContainer { Name = Tr(label), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
            tabs.AddChild(scroll);
            var form = Column(8);
            form.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            scroll.AddChild(form);
            return form;
        }

        void BuildPositions()
        {
            ReplaceChildren(positions);
            positions.AddChild(TextLabel("Place each actor until its flag is set. Later visits leave that actor alone.", 14));
            var available = map.Actors.FirstOrDefault(a => placements.All(p => p.Actor != a.Id));
            Command(positions, "Add placement", () =>
            {
                if (available is null) return;
                placements.Add(new(available.Id, available.At, available.Facing, ""));
                BuildPositions();
            }, "Add an actor and its stopping condition.").Disabled = available is null;
            for (int i = 0; i < placements.Count; i++)
            {
                int n = i;
                var row = Row(6);
                positions.AddChild(new HSeparator());
                positions.AddChild(row);
                var here = placements[n];
                row.AddChild(Choice(map.Actors.Select(a => a.Id).ToArray(), here.Actor,
                    actor => placements[n] = placements[n] with { Actor = actor }));
                Command(row, "Remove", () => { placements.RemoveAt(n); BuildPositions(); }, "Remove this placement.");
                var tile = Row(6);
                tile.AddChild(TextLabel("X", 13));
                tile.AddChild(Number(here.At.X, map.Width - 1,
                    x => placements[n] = placements[n] with { At = placements[n].At with { X = x } }));
                tile.AddChild(TextLabel("Y", 13));
                tile.AddChild(Number(here.At.Y, map.Height - 1,
                    y => placements[n] = placements[n] with { At = placements[n].At with { Y = y } }));
                tile.AddChild(Choice(Enum.GetNames<NativeFacing>(), here.Facing.ToString(),
                    facing => placements[n] = placements[n] with { Facing = Enum.Parse<NativeFacing>(facing) }));
                AddField(positions, "Position / facing", tile);
                AddField(positions, "Until flag", Input(here.UntilFlag, flag => placements[n] = placements[n] with { UntilFlag = flag }));
            }
        }

        void BuildVariables()
        {
            ReplaceChildren(progress);
            progress.AddChild(TextLabel("Set the campaign variable only when its flag is set. Rules run in list order.", 14));
            Command(progress, "Add assignment", () => { variables.Add(new("", 0, "")); BuildVariables(); },
                "Add a campaign variable assignment.");
            for (int i = 0; i < variables.Count; i++)
            {
                int n = i;
                var rule = variables[n];
                progress.AddChild(new HSeparator());
                var row = Row(6);
                row.AddChild(Input(rule.Variable, id => variables[n] = variables[n] with { Variable = id }));
                row.AddChild(Number(rule.Value, ushort.MaxValue, value => variables[n] = variables[n] with { Value = (ushort)value }));
                Command(row, "Remove", () => { variables.RemoveAt(n); BuildVariables(); }, "Remove this assignment.");
                AddField(progress, "Variable / value", row);
                AddField(progress, "When flag", Input(rule.WhenFlag, flag => variables[n] = variables[n] with { WhenFlag = flag }));
            }
        }

        void BuildGraphics()
        {
            ReplaceChildren(graphics);
            var ids = map.Actors.Where(a => a.CampaignGraphics?.StartsWith("OBJ_EVENT_GFX_VAR_", StringComparison.Ordinal) == true)
                .Select(a => a.Id).ToArray();
            if (ids.Length == 0)
            {
                graphics.AddChild(TextLabel("This map has no actor with a variable graphics slot.", 14));
                return;
            }
            if (avatar is null)
            {
                Command(graphics, "Choose graphics by protagonist", () =>
                {
                    avatar = new(ids[0], new(0, ""), new(0, ""));
                    BuildGraphics();
                }, "Set the actor graphics slot according to the player avatar.");
                return;
            }
            graphics.AddChild(TextLabel("Use the graphics ID and OBJ_EVENT_GFX_ symbol for each protagonist.", 14));
            AddField(graphics, "Actor", Choice(ids, avatar.Actor, id => avatar = avatar! with { Actor = id }));
            Graphic("Brendan", () => avatar!.ForBrendan, value => avatar = avatar! with { ForBrendan = value });
            Graphic("May", () => avatar!.ForMay, value => avatar = avatar! with { ForMay = value });
            Command(graphics, "Remove graphics rule", () => { avatar = null; BuildGraphics(); }, "Restore ordinary graphics.");

            void Graphic(string name, Func<NativeEntryGraphic> current, Action<NativeEntryGraphic> set)
            {
                var row = Row(5);
                row.AddChild(Number(current().Id, ushort.MaxValue, v => set(current() with { Id = (ushort)v })));
                row.AddChild(Input(current().Symbol, id => set(current() with { Symbol = id })));
                AddField(graphics, name, row);
            }
        }

        static OptionButton Choice(string[] options, string selected, Action<string> change)
        {
            var field = new OptionButton { FitToLongestItem = false, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            foreach (string option in options) field.AddItem(option);
            field.Select(Array.IndexOf(options, selected));
            field.ItemSelected += index => change(options[index]);
            return field;
        }

        static SpinBox Number(int value, int maximum, Action<int> change)
        {
            var field = new SpinBox { MinValue = 0, MaxValue = maximum, Step = 1, Value = value };
            field.ValueChanged += n => change((int)n);
            return field;
        }

        static LineEdit Input(string value, Action<string> change)
        {
            var field = EventIdInput(value);
            field.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            field.TextChanged += text => change(text.Trim());
            return field;
        }
    }
}
