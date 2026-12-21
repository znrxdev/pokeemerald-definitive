using Emerald.Content;
using Godot;

namespace Emerald.Forge.Studio;

public sealed partial class StudioMain
{
    private enum Workspace { Maps, Actors, Events, Battles, Services }

    // Solo cambia la vista. El proyecto, el historial y la selección pertenecen al documento.
    private Workspace _workspace;
    private CanvasTool _mapTool = CanvasTool.Brush;
    private readonly Dictionary<Workspace, Button> _workspaceButtons = [];
    private HBoxContainer _workspaceBar = null!;
    private VBoxContainer _linkSection = null!, _cellCommands = null!;
    private VBoxContainer _actorCommands = null!, _eventCommands = null!, _battleCommands = null!;
    private PanelContainer _toolsPanel = null!, _selectionPanel = null!;
    private VSeparator _paintSeparator = null!;
    private Label _inspectorHeading = null!, _selectionHeading = null!, _validationTitle = null!;
    private ItemList _selectionList = null!;
    private string? _selectedEvent;
    private Button _locateIssue = null!;
    private IReadOnlyList<ContentDiagnostic> _issues = [];
    private int _issueIndex;

    private void BuildWorkspaces(VBoxContainer center)
    {
        _workspaceBar = Row(4);
        center.AddChild(_workspaceBar);
        var group = new ButtonGroup();
        Add(Workspace.Maps, "Maps", "Paint, inspect terrain, connect maps and assign music.");
        Add(Workspace.Actors, "Actors", "Place an NPC, edit its properties or inspect movement.");
        Add(Workspace.Events, "Events", "Inspect scripts, actions and coordinate triggers.");
        Add(Workspace.Battles, "Battles", "Edit trainers and wild encounters.");
        Add(Workspace.Services, "Services", "Edit this map's inventory, healing or story replies.");

        void Add(Workspace mode, string label, string hint)
        {
            var button = Toggle(_workspaceBar, label, mode == _workspace, hint, group);
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            button.Pressed += () => SelectWorkspace(mode);
            _workspaceButtons.Add(mode, button);
        }
    }

    private void BuildWorkspaceCommands(VBoxContainer content, VBoxContainer side)
    {
        _actorCommands = Column(5);
        content.AddChild(_actorCommands);
        _editActor = Command(_actorCommands, "NPC at selected cell…", ShowActor, "Place or edit an NPC at this cell.");
        _eventCommands = Column(5);
        content.AddChild(_eventCommands);
        _editEvents = Command(_eventCommands, "Edit events…", () => ShowEvent(_selectedEvent),
            "Edit this event, create another or configure step triggers.");
        _mapEntryButton = Command(_eventCommands, "Map entry…", ShowMapEntry,
            "Edit the campaign rules applied on entry, separate from save restoration.");
        _battleCommands = Column(5);
        content.AddChild(_battleCommands);
        BuildCombatContentCommands(_battleCommands, _battleCommands);
        _servicesButton = Command(content, "Map services…", ShowServices, "Edit shop stock, the nurse's question or story replies.");

        var section = Column(7);
        _selectionHeading = TextLabel("", 15);
        section.AddChild(_selectionHeading);
        _selectionList = new ItemList { SizeFlagsVertical = SizeFlags.ExpandFill };
        _selectionList.ItemSelected += index => SelectInspectorEntry((int)index);
        section.AddChild(_selectionList);
        _selectionPanel = Panel(section, StudioTheme.Panel, 11, 10);
        _selectionPanel.SizeFlagsVertical = SizeFlags.ExpandFill;
        side.AddChild(_selectionPanel);
    }

    private static bool HasServices(NativeMap? map) => map is not null && (map.Shop is not null ||
        map.Events.Any(entry => entry.PokemonCenter is not null || entry.ConditionalDialogue is not null || entry.Scene is not null));

    private void SelectWorkspace(Workspace next)
    {
        if (_workspace == next || ActiveMap is null || (next == Workspace.Services && !HasServices(ActiveMap)))
            return;

        if (_workspace == Workspace.Maps)
        {
            _mapTool = _canvas.Tool;
            _moveInstance = null;
        }
        _workspace = next;
        SelectTool(next == Workspace.Maps ? _mapTool : CanvasTool.Inspect);
        UpdateCommands();
        RefreshInspector();
        RefreshActorOverlays();
    }

    private void RefreshWorkspaceControls(bool native, bool map)
    {
        bool maps = _workspace == Workspace.Maps;
        bool actors = _workspace == Workspace.Actors;
        bool events = _workspace == Workspace.Events;
        bool battles = _workspace == Workspace.Battles;
        _workspaceBar.Visible = native;
        _workspaceButtons[Workspace.Services].Visible = HasServices(ActiveMap);
        foreach (var (mode, button) in _workspaceButtons)
            button.SetPressedNoSignal(mode == _workspace);
        _toolsPanel.Visible = map;
        _brush.Visible = _rectangle.Visible = _paintSeparator.Visible = maps;
        _trainerSightOverlay.Visible = actors || battles;
        _actorMovementOverlay.Visible = actors;
        _newMap.Visible = maps && _source is not null;
        _linkSection.Visible = _materialPanel.Visible = _layerPanel.Visible = map && maps;
        _cellCommands.Visible = maps;
        _actorCommands.Visible = actors;
        _eventCommands.Visible = events;
        _mapEntryButton.Visible = ActiveMap?.CampaignBase is not null;
        _battleCommands.Visible = battles;
        _servicesButton.Visible = _workspace == Workspace.Services;
        _selectionPanel.Visible = actors || events;
        _inspector.CustomMinimumSize = new Vector2(0, maps ? 106 : actors || events ? 210 : 346);
    }

    private void SelectInspectorEntry(int index)
    {
        if (ActiveMap is not { } map) return;
        string id = _selectionList.GetItemMetadata(index).AsString();
        _selectedEvent = _workspace == Workspace.Events ? id : null;
        _inspected = _workspace == Workspace.Actors
            ? map.Actors.First(actor => actor.Id == id).At
            : map.Actors.FirstOrDefault(actor => actor.Event == id)?.At ??
              map.StepTriggers?.FirstOrDefault(trigger => trigger.Event == id)?.At;
        _canvas.SelectCell(_inspected);
        RefreshInspector();
    }

    private void InspectWorkspace(NativeMap map)
    {
        var lines = new List<string>();
        var actor = map.Actors.FirstOrDefault(item => item.At == _inspected);
        switch (_workspace)
        {
            case Workspace.Actors:
                _inspectorHeading.Text = Tr("Actor inspector");
                ListEntries("Actors", map.Actors.Select(item => item.Id), actor?.Id);
                if (_inspected is { } point)
                    lines.Add(Tr("Cell {0}, {1}").FormatWith(point.X, point.Y));
                if (actor is null)
                {
                    lines.Add(Tr("Select an actor from the list or click an empty cell to place an NPC."));
                    break;
                }
                lines.Add(actor.Id);
                lines.Add(actor.Sprite ?? actor.CampaignGraphics ?? actor.Tile ?? "");
                lines.Add(Tr("Facing · {0}").FormatWith(Tr(actor.Facing.ToString())));
                lines.Add(actor.Movement is { } move ? MovementName(move.Kind) : Tr("Stationary"));
                if (actor.VisibleWhen is { } condition)
                    lines.Add($"{condition.Flag} = {condition.Value}");
                if (actor.TrainerSight is { } trainer)
                    lines.Add(Tr("Trainer · {0} · Range {1}").FormatWith(trainer.Trainer, trainer.Range));
                lines.Add(Tr("Event · {0}").FormatWith(actor.Event));
                break;
            case Workspace.Events:
                _inspectorHeading.Text = Tr("Event inspector");
                string? candidate = _selectedEvent ?? map.StepTriggers?.FirstOrDefault(trigger => trigger.At == _inspected)?.Event ?? actor?.Event;
                var entry = map.Events.FirstOrDefault(item => item.Id == candidate);
                _selectedEvent = entry?.Id;
                ListEntries("Events", map.Events.Select(item => item.Id), _selectedEvent);
                if (entry is null)
                {
                    lines.Add(Tr("Select an event, actor or step trigger. Open Edit events to create a new sequence."));
                    break;
                }
                lines.Add(entry.Id);
                if (entry.Story is { } story)
                    lines.AddRange(story.Flags.Select(flag => Tr("Story flag · {0}").FormatWith(flag)));
                foreach (var trigger in (map.StepTriggers ?? []).Where(item => item.Event == entry.Id))
                    lines.Add($"({trigger.At.X}, {trigger.At.Y}) · {trigger.Variable} = {trigger.Value}");
                if (entry.PokemonCenter is not null || entry.ConditionalDialogue is not null || entry.Scene is not null)
                    lines.Add(Tr("Open Services to edit this interaction."));
                else if (entry.CampaignScript is not null && entry.Actions.Length == 0)
                    lines.Add(Tr("Linked campaign script · Read only"));
                lines.AddRange(entry.Actions.Select((action, index) => $"{index} · {EventActionSummary(action)}"));
                break;
            case Workspace.Battles:
                _inspectorHeading.Text = Tr("Trainers and encounters");
                if (actor?.TrainerSight is { } sight)
                    lines.Add($"{actor.Id} → {sight.Trainer}");
                foreach (var table in map.Encounters ?? [])
                    lines.Add(Tr("{0} · Rate {1} · {2} slots").FormatWith(Tr(table.Method.ToString()), table.Rate, table.Slots.Length));
                if (map.Encounters is not { Length: > 0 })
                    lines.Add(Tr("No native encounter tables on this map."));
                lines.Add("\n" + Tr("Project trainers"));
                var trainers = _source!.Project.Trainers ?? [];
                lines.AddRange(trainers.Select(item => $"{item.Name} · {item.Party.Length}").DefaultIfEmpty(Tr("No trainers yet.")));
                break;
            case Workspace.Services:
                _inspectorHeading.Text = Tr("Map services");
                foreach (var row in map.Shop?.Stock ?? [])
                    lines.Add((row.RequiredFlag ?? Tr("Default inventory")) + "\n" + string.Join(", ", row.Items.Select(id => id[5..])) + "\n");
                foreach (var service in map.Events)
                {
                    if (service.PokemonCenter is { } center)
                        lines.Add(Tr("Nurse") + "\n" + center.Prompt.Replace(@"\p", "\n").Replace(@"\n", " "));
                    if (service.ConditionalDialogue is { } branch)
                        lines.Add("\n" + Tr("Story replies") + "\n" + branch.Flag);
                    if (service.Scene is not null)
                        lines.Add("\n" + Tr("Scene") + "\n" + service.Id);
                }
                break;
        }
        _inspector.Text = string.Join("\n", lines);
    }

    private void ListEntries(string label, IEnumerable<string> ids, string? selected)
    {
        int index = 0;
        _selectionList.DeselectAll();
        foreach (string id in ids)
        {
            if (index == _selectionList.ItemCount || _selectionList.GetItemText(index) != id)
            {
                _selectionList.ItemCount = index;
                _selectionList.AddItem(id);
                _selectionList.SetItemMetadata(index, id);
                _selectionList.SetItemTooltip(index, id);
            }
            if (id == selected)
                _selectionList.Select(index);
            index++;
        }
        if (_selectionList.ItemCount > index) _selectionList.ItemCount = index;
        _selectionHeading.Text = $"{Tr(label)} · {_selectionList.ItemCount}";
        if (selected is not null)
            _selectionList.EnsureCurrentIsVisible();
    }

    private void LocateIssue()
    {
        for (int i = 0; i < _issues.Count; i++)
        {
            var issue = _issues[_issueIndex];
            _issueIndex = (_issueIndex + 1) % _issues.Count;
            var path = issue.Location.Split('/');
            if (path.Length < 2 || path[0] != "maps" || _source?.Project.Maps.Any(map => map.Id == path[1]) != true)
                continue;
            OpenMap(path[1]);
            var mode = path.ElementAtOrDefault(2) switch
            {
                "actors" => Workspace.Actors,
                "events" or "stepTriggers" => Workspace.Events,
                "encounters" => Workspace.Battles,
                "shop" => Workspace.Services,
                _ => Workspace.Maps
            };
            SelectWorkspace(mode);
            if (path.Length >= 4 && path[2] is "actors" or "events")
            {
                for (int index = 0; index < _selectionList.ItemCount; index++)
                    if (_selectionList.GetItemText(index) == path[3])
                        SelectInspectorEntry(index);
            }
            Report($"{issue.Location} · {issue.Message}", error: true);
            return;
        }
    }
}
