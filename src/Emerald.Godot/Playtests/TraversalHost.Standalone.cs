using System.Text.Json;
using Emerald.Application;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    // Los recorridos históricos arrancan directamente en el campo, sin crear una campaña.
    private void StartStandaloneSession(WorldMapCatalogue maps, TrainerDevelopmentStart? trainer, string[] args)
    {
        var (content, visibility) = LoadStandaloneEvents();
        var start = _movementReplay?.Start;
        var previous = _overworldOwner?.Session;
        var state = PrepareBreakthroughIdentity(previous?.GameState ?? trainer?.CreateState(), args);
        var validateWarps = _replay is null && _eventReplay is null ? CaptureWarpResourceValidator(_maps) : null;
        _session = new TraversalSession(maps,
            start?.Map ?? trainer?.Map ?? "MAP_LITTLEROOT_TOWN",
            start?.X ?? trainer?.X ?? 10,
            start?.Y ?? trainer?.Y ?? 10,
            start?.Facing ?? trainer?.Facing ?? Facing.Down,
            eventContent: content, warpResources: validateWarps, startup: visibility,
            gameState: state, trainers: BreakthroughTrainerConfiguration(args, trainer));

        ApplyGameSaveStartup();
        if (_replay is not null)
            return;

        _overworldOwner ??= OverworldSessionOwner.ForTree(GetTree());
        _overworldOwner.InitializeDeveloperAccess(args.Contains("--developer-mode", StringComparer.Ordinal));
        bool returningFromViewer = trainer is null && _requestedLoad is null
            && _movementReplay is null && _interiorReplay is null && _eventReplay is null;
        if (returningFromViewer && previous is not null)
            _session = previous;

        BindActiveSession(_overworldOwner);
    }

    private (EventContentCatalog? Events, InteriorStartupState? Visibility) LoadStandaloneEvents()
    {
        if (_replay is not null)
            return (null, null);

        var source = ReadEventBundle("source-events.json");
        if (_eventReplay is not null)
            return (new EventContentCatalog(source), null);

        var visibility = JsonSerializer.Deserialize<InteriorStartupState>(
            Godot.FileAccess.GetFileAsString("res://InteriorVisibility.json"));
        var interiors = ReadEventBundle("interior-events-054.json");
        var events = source.Events.Concat(interiors.Events);
        var dialogues = source.Dialogues.Concat(interiors.Dialogues);
        bool includeMovement = _interiorReplay is null;
        if (includeMovement)
        {
            var movement = ReadEventBundle("movement-events-057.json");
            var replaced = movement.Events.Select(entry => entry.Id).ToHashSet();
            events = events.Where(entry => !replaced.Contains(entry.Id)).Concat(movement.Events);
            dialogues = dialogues.Concat(movement.Dialogues);
        }

        // Los recorridos de prueba conservan la primera definición de cada diálogo.
        var bundle = new SourceEventBundle(1, events.ToArray(),
            dialogues.DistinctBy(dialogue => dialogue.Id).ToArray(), source.MacroSourceSha256);
        var content = new EventContentCatalog(bundle, movementEnabled: includeMovement,
            trainerBattlesEnabled: includeMovement);
        return (content, visibility);
    }
}
