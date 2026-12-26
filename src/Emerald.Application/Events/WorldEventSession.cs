using Emerald.Battle;
using Emerald.World;

namespace Emerald.Application;

public sealed record DialogueSnapshot(string ExecutionId, long Revision, string MessageId, string Speaker,
    string Text, int Page, int PageCount, string RawText, string SourcePath, string? VisibleText = null,
    bool TextComplete = true);
public sealed record EventCommandResult(bool Accepted, string Reason);
public sealed record WorldVariableSnapshot(string Id, int Value);
public sealed record EventSessionSnapshot(bool Active, string Phase, string? ExecutionId, string? EventId,
    bool InputLocked, DialogueSnapshot? Dialogue, string LastResult, int LockCount, int ReleaseCount,
    IReadOnlyList<string> Flags, IReadOnlyList<WorldVariableSnapshot> Variables, IReadOnlyList<EventTrace> Trace);
public sealed record EventLifecycleSignal(long Tick, string Kind, string EventId, string ExecutionId, string Detail);
public sealed record ActorSnapshot(string Map, string LocalId, ushort X, ushort Y, Facing Facing, bool IsInvisible = false);
public sealed record SourceChoiceSnapshot(string ExecutionId, long Revision, string Prompt, bool Yes);

public sealed partial class WorldEventSession
{
    private readonly WorldState _world;
    private readonly NativeObjectRegistry _objects;
    private readonly EventContentCatalog _content;
    private readonly RecordingEventHostService _host = new();
    private readonly EventDialogueService _dialogue;
    private readonly NativeEventServices _services;
    private readonly NativeMovementScheduler _movement;
    private readonly CinematicCameraSession _camera;
    private readonly SourceSceneSpecials? _specials;
    private readonly EventPokemonNicknameSession? _pokemonNaming;
    private readonly SourceFieldEffectSession _effects;
    private readonly List<EventLifecycleSignal> _signals = [];

    private EventScriptExecutor? _executor;
    private Func<SurfEligibility>? _surfCheck;
    private long _sequence;
    private long _tick;
    private long _lastEntry = -1;
    private string? _eventId;
    private string _lastResult = "Ready";

    public bool IsActive { get; private set; }
    public bool RequiresNeutralInput { get; private set; }
    public int ProgramCounter => _executor?.ProgramCounter ?? 0;
    // Una pausa puede dejar el contador apuntando a la siguiente orden. La traza conserva la ejecutada.
    public string? LastActionSource => _executor?.Context.Trace is { Count: > 0 } trace && _content.IsAuthoredProgram(_eventId)
        ? _content.PrepareScript(_eventId!).ActionSource(trace[^1].Pc) : null;
    public IReadOnlyList<EventLifecycleSignal> Signals => _signals.AsReadOnly();
    public EventSessionSnapshot Snapshot => new(
        IsActive, _executor?.Context.Phase.ToString() ?? "Idle", _executor?.ExecutionId, _eventId,
        IsActive || _host.InputLocked, _dialogue.Snapshot, _lastResult, _host.LockCount, _host.ReleaseCount,
        Array.AsReadOnly(_world.Flags.Order(StringComparer.Ordinal).ToArray()),
        Array.AsReadOnly(_world.Vars.OrderBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair => new WorldVariableSnapshot(pair.Key, pair.Value)).ToArray()),
        Array.AsReadOnly(_executor?.Context.Trace.ToArray() ?? []));

    public SourceDoorService? Doors { get; }
    public SourceSoundService? Sounds { get; }
    public SourceFanfareService? Fanfare { get; }
    public WorldClock ClockState { get; }
    public WallClockSession Clock { get; }
    public StarterRescueSession? StarterBattle { get; }
    public PokemonCenterHealSnapshot? PokemonCenterHeal => _specials?.HealingSnapshot;
    public NicknameRequest? Nickname => _specials?.Nickname ?? _pokemonNaming?.Request;
    public CampaignMenuSession? Menus => _specials?.Menus;
    public WallyTutorialSession? WallyTutorial => _specials?.WallyTutorial;
    public bool BerryWateringActive => _specials?.BerryWateringActive == true;
    public IReadOnlyList<SourceEmotePose> Emotes => _effects.Poses;
    public float SceneDarkness => _specials?.Darkness ?? 0;
    internal void HoldWhiteoutBlack() => _specials!.HoldWhiteoutBlack();
    private FieldRegionMapSession? ActiveRegionMap => _specials?.RegionMap ?? Menus?.PokenavMap;
    public FieldRegionMapSnapshot? FieldRegionMap => ActiveRegionMap?.Snapshot;
    public bool CloseFieldRegionMap() => ActiveRegionMap?.Close() == true;
    public void SetRegionMapHeld(Facing facing, bool held) => ActiveRegionMap?.SetHeld(facing, held);
    public IReadOnlyList<TimedMovementPose> MovementPoses => _movement.Poses;
    public CinematicCameraPoint? CameraPoint(float interpolation = 0) =>
        IsActive ? _camera.Sample(Math.Clamp(interpolation, 0, 1)) : null;
    internal IReadOnlyList<string> ReferencedMovementActors => _executor?.Context.MovementActors ?? [];
    public IReadOnlyCollection<string> RetainedConnectedActors => _objects.RetainedConnectedActors;
    internal void BindDailyTime(Action update)
    {
        if (_specials is not null) _specials.UpdateDailyTime = update;
    }

    public IReadOnlyList<ScheduledMovementSignal> MovementSignals => _movement.Signals;

    public WorldEventSession(WorldState world, NativeObjectRegistry objects, EventContentCatalog content,
        ApplicationGameState? state = null, TrainerCampaignConfiguration? trainers = null,
        SourceDoorCatalog? doors = null, IEventWarpService? warps = null, GameOptions? options = null,
        WorldClock? clockState = null, IEventWildBattles? wildBattles = null)
    {
        options ??= new();
        _world = world;
        _objects = objects;
        _effects = new(world, objects);
        _content = content;
        _dialogue = new(content, world, options, state);
        _movement = new(world, objects);
        _camera = new(world, objects, _movement);
        _movement.SourceExitInputLocked = () => _host.InputLocked;
        _movement.ConnectedMapOwner = warps;

        if (state is not null && (trainers is not null || content.HasAuthoredTrainers))
            TrainerBattles = new(state, world, _dialogue,
                trainers ?? TrainerCampaignConfiguration.SemanticV1(), content.AuthoredTrainer);

        Doors = doors is null ? null : new(world, doors);
        _movement.Doors = Doors;
        Sounds = content.SceneServicesEnabled ? new() : null;
        ClockState = clockState ?? new();
        Clock = new(ClockState);
        if (state is not null)
            _pokemonNaming = new(state.Party);
        if (content.SceneServicesEnabled || content.HasAuthoredPrograms)
            Fanfare = new();
        if (content.SceneServicesEnabled)
        {
            StarterBattle = new(world, state ?? throw new InvalidOperationException("Campaign requires the Application owner."))
            {
                Selection = _pokemonSelection
            };
            _specials = new(world, Clock, ClockState, StarterBattle, state, Sounds!, Fanfare!, options, _movement, _dialogue,
                _pokemonNaming);
            _specials.Menus.MatchCallTrainers = content.MatchCallTrainers.ToArray();
        }

        _services = new(_dialogue, _host, _movement, new SourceWorldStateService(world), objects,
            TrainerBattles, Doors, Sounds, warps, _specials, Fanfare)
        {
            Content = content,
            Emotes = _effects,
            Camera = _camera,
            WildBattles = wildBattles,
            PokemonSelection = _pokemonSelection,
            DayCare = state is null ? null : new DayCareEvent(state),
            Authored = content.HasAuthoredPrograms ? new AuthoredPartyEvents(state ??
                throw new InvalidOperationException("Authored events require an Application state owner."), world, _pokemonNaming!) : null
        };
        BindKeyItemUse(state);
    }

    internal void BindSurf(Action<string, int> start, Func<SurfEligibility> inspect)
    {
        _surfCheck = inspect;
        if (_specials is null)
            return;

        _specials.SurfRequested = start;
        _specials.Menus.SurfPermission = _ => inspect();
        _specials.Menus.SurfRequest = slot => start("party-surf-" + (++_sequence), slot);
    }

    internal void BindBerryVisuals(Func<int, bool> sparkling, Action<int> picked)
    {
        if (_specials is null)
            return;
        _specials.BerryIsSparkling = sparkling;
        _specials.BerryJustPicked = picked;
    }

    internal void ApplyFieldOptions(GameOptions options)
    {
        options.Validate();
        if (IsActive || _dialogue.IsOpen)
            throw new InvalidOperationException("Options cannot replace an active script's presentation.");
        _dialogue.ApplyOptions(options);
        if (_specials is not null)
            _specials.Menus.SourceOptions = options;
    }

    public void Tick(long tick, Facing? held)
    {
        if (tick <= _tick)
            return;

        _tick = tick;
        ObserveFieldTarget();
        _camera.ObserveTick(tick);
        _movement.ObserveTick(tick);
        _dialogue.Tick();
        Clock.Tick(held);
        Fanfare?.Tick(tick);
        try
        {
            _specials?.Tick(tick);
        }
        catch (Exception ex)
        {
            Recover(ex);
            return;
        }

        _effects.Tick(tick, _movement.Signals);
        if (Menus is { EventOwned: true } eventMenu)
            eventMenu.TickSourceUi();
        if (!IsActive)
        {
            if (held is null)
                RequiresNeutralInput = false;
            return;
        }

        if (UsesEventClock(_eventId))
            AdvanceEventClock(_executor!, tick);
    }

    private void AdvanceEventClock(EventScriptExecutor executor, long tick)
    {
        try
        {
            _movement.AdvanceClock(executor.ExecutionId, tick);
            // Movement can emit emotes in this tick after the first pass over effects.
            _effects.Tick(tick, _movement.Signals);
            if (Doors?.OwnedBy(executor.ExecutionId) == true)
                Doors.AdvanceClock(executor.ExecutionId, tick);

            if (WaitsForClock(executor.Context.Phase))
                Resume(acknowledged: false);
            _camera.DiscardUnavailableTarget();
        }
        catch (Exception ex)
        {
            Recover(ex);
        }
    }

    private bool UsesEventClock(string? id) => _content.MovementEnabled || _content.IsAuthoredProgram(id) || id == ItemfinderEvent;

    private static bool WaitsForClock(WorldEventPhase phase) => phase is
        WorldEventPhase.SuspendedForMovement or
        WorldEventPhase.SuspendedForDelay or
        WorldEventPhase.SuspendedForDoor or
        WorldEventPhase.SuspendedForWarp or
        WorldEventPhase.SuspendedForSpecial or
        WorldEventPhase.SuspendedForFanfare or
        WorldEventPhase.SuspendedForText or
        WorldEventPhase.SuspendedForEmote or
        WorldEventPhase.SuspendedForCamera or
        WorldEventPhase.SuspendedForWildBattle or
        WorldEventPhase.SuspendedForSound;

    public void TickFieldMenuFrame()
    {
        if (Menus is not { IsOpen: true, EventOwned: false } menu)
            return;
        Fanfare?.AdvanceFrame();
        menu.TickSourceUi();
    }

    public void PositionEntered(long stepId)
    {
        // A tile can trigger again on a later step, once per logical arrival.
        if (_lastEntry == stepId)
            return;
        _lastEntry = stepId;
        if (IsActive)
            return;
        if (NativeSourceMapTriggerRouter.Resolve(_world) is not { } match)
            return;
        _signals.Add(new(_tick, "CoordinateCandidate", match.Script, "",
            $"{match.Map}({match.X},{match.Y}) {match.Variable}={match.ExpectedValue}"));
        _ = BeginFieldCallback(match.Script, "Coordinate event");
    }

    public bool SubmitNickname(string owner, string? name) =>
        _specials?.SubmitNickname(owner, name) ?? _pokemonNaming?.Submit(owner, name) == true;
    internal bool HasFieldProgram(string id) => _content.HasFieldProgram(id);

    public void ValidateProgram(string id) => _content.GetExecutable(id, _world);
    public EventCommandResult RunMapCallback(string map, string id)
        => RunMapCallback(map, id, null);

    internal EventCommandResult RunMapCallback(string map, string id, string? healer)
    {
        if (map != _world.CurrentMap)
            return Result(false, "StaleMapCallback");
        if (healer is not null && _objects.Find(healer) is null)
            return Result(false, "SourceHealerUnavailable");
        return BeginFieldCallback(id, "Map callback", healer);
    }

    private EventCommandResult BeginFieldCallback(string id, string speaker, string? healer = null)
    {
        bool priorNeutral = RequiresNeutralInput;
        bool priorLocked = _host.InputLocked;
        var result = Begin(id, null, speaker, healer);
        // Synchronous housekeeping callbacks do not take player control. A
        // dialogue, movement, battle, error or outstanding lock retains its gate.
        if (result.Accepted && !IsActive && _lastResult == "EventCompleted" && _host.InputLocked == priorLocked)
            RequiresNeutralInput = priorNeutral;
        return result;
    }

    public bool SubmitStarterCommand(string owner, long revision, CampaignBattleCommand command)
    {
        if (!IsActive || _executor?.ExecutionId != owner || StarterBattle?.Submit(owner, revision, command) != true)
            return false;
        if (StarterBattle.Snapshot?.Phase == "Returning")
            Resume(acknowledged: false);
        return true;
    }

    private EventCommandResult Begin(string id, SourceObjectEvent? selected, string speaker,
        string? healer = null, IReadOnlyList<EventOperation>? prelude = null, UnifiedSourceProgram? fieldProgram = null)
    {
        if (IsActive)
            return Result(false, "EventAlreadyActive");

        try
        {
            var program = fieldProgram ?? _content.GetExecutable(id, _world);
            if (program.Label == SourceQuestionnaireLowering.Entry &&
                program.SourcePath == SourceQuestionnaireLowering.PathInSource)
            {
                var specials = _specials ?? throw new InvalidOperationException("Questionnaire services unavailable.");
                specials.BindQuestionnaire(_objects);
            }
            if (selected?.GraphicsId == "OBJ_EVENT_GFX_NURSE" &&
                program.Operations.Any(op => op is { Code: EventOpCode.Special, Argument: "StartPokemonCenterHeal" }))
                _specials?.ValidateOpeningNurse();

            // Appending the approach preserves the original jump targets.
            var operations = prelude is null ? program.Operations : program.Operations.Concat(prelude).ToArray();
            _eventId = id;
            _executor = new(operations, $"event-{++_sequence:D4}", externalMovementClock: UsesEventClock(id),
                entryPoint: prelude is null ? 0 : program.Operations.Count);
            BindEventContext(_executor, program, selected, healer);
            _dialogue.Bind(_executor.ExecutionId, ResolveSpeaker(program, speaker));

            IsActive = true;
            RequiresNeutralInput = true;
            _signals.Add(new(_tick, "EventStarted", id, _executor.ExecutionId, program.SourcePath + ":" + program.SourceLine));
            Resume(acknowledged: false);
            return AcceptedContinuation();
        }
        catch (NotSupportedException ex)
        {
            _signals.Add(new(_tick, "EventBlocked", id, "", ex.Message));
            return Result(false, "UnsupportedEvent: " + Recover(ex));
        }
        catch (Exception ex)
        {
            return Result(false, "EventFailed: " + Recover(ex));
        }
    }

    private void BindEventContext(EventScriptExecutor executor, UnifiedSourceProgram program,
        SourceObjectEvent? selected, string? healer)
    {
        if (program.Label == SourceItemBallLowering.Entry && program.SourcePath == SourceItemBallLowering.PathInSource)
        {
            var specials = _specials ?? throw new InvalidOperationException("Source item-ball service unavailable.");
            var itemBall = selected ?? throw new InvalidOperationException("No selected source item ball.");
            specials.BindItemBall(executor.ExecutionId, itemBall, _objects);
        }
        if (program.SourcePath == "data/scripts/berry_tree.inc")
        {
            var specials = _specials ?? throw new InvalidOperationException("Berry plot service unavailable.");
            var plot = selected ?? throw new InvalidOperationException("No selected source berry plot.");
            specials.BindBerryPlot(executor.ExecutionId, plot);
        }

        var context = executor.Context;
        if (selected is { } actor)
            context.SelectObject(actor);
        // Los disparadores de casilla no seleccionan un NPC. Conserva la dirección de
        // entrada durante todo el evento aunque después se mueva al jugador.
        if ((selected is not null || program.Backend == "forge-native-v1") && program.Operations.Any(op =>
            (op.Code == EventOpCode.CopyVar && op.Target == "VAR_FACING") || op.Argument == "VAR_FACING"))
            _world.SetVar("VAR_FACING", SourceSceneRules.FacingValue(_world.Facing));

        foreach (var pair in _world.Vars)
            context.Vars[pair.Key] = pair.Value;
        if (healer is not null)
        {
            // SetWhiteoutRespawnWarpAndHealerNPC binds both native scratch variables.
            context.ObjectVars["VAR_LAST_TALKED"] = healer;
            context.ObjectVars["VAR_0x800B"] = healer;
        }
        foreach (string flag in _world.Flags)
            context.Flags.Add(flag);
    }

    private string ResolveSpeaker(UnifiedSourceProgram program, string speaker)
    {
        var trainer = program.Operations.FirstOrDefault(op => op.Code == EventOpCode.StartTrainerBattle);
        if (trainer.Code != EventOpCode.StartTrainerBattle)
            return speaker;
        return _content.AuthoredTrainer(trainer.Argument)?.Definition.Name ?? TrainerCatalog.Get(trainer.Argument).Name;
    }

    private EventCommandResult Result(bool accepted, string reason)
    {
        _lastResult = reason;
        return new(accepted, reason);
    }

    private EventCommandResult AcceptedContinuation()
    {
        if (!IsActive)
            return Result(true, "EventCompleted");

        var phase = _executor!.Context.Phase;
        return Result(true, phase == WorldEventPhase.SuspendedForChoice ? "DialogueSuspended" : phase.ToString());
    }

    public EventCommandResult DiagnosticAbort(string executionId)
    {
        if (!IsActive || _executor?.ExecutionId != executionId)
            return Result(false, "StaleExecution");
        try
        {
            _executor.Cancel("Explicit diagnostic session abort", _services);
        }
        finally
        {
            Finish("DiagnosticAbort");
        }
        return Result(true, "DiagnosticAborted");
    }

    internal void ReleaseTrainerForWhiteout(string executionId)
    {
        if (!IsActive || _executor?.ExecutionId != executionId ||
            TrainerBattles is not { Phase: TrainerCampaignPhase.Lost, Request: { } request } || request.ExecutionId != executionId)
            throw new InvalidOperationException("No lost trainer event owns recovery.");
        _executor.Cancel("Confirmed trainer loss transfers to original whiteout", _services);
        Finish("TrainerWhiteout");
    }

    private void Resume(bool acknowledged)
    {
        var executor = _executor!;
        executor.RunUntilSuspendedOrComplete(
            starterProvider: () => null,
            world: _world,
            services: _services,
            confirmationProvider: () => acknowledged,
            choiceProvider: ConsumeChoice);

        var phase = executor.Context.Phase;
        if (phase == WorldEventPhase.Completed)
        {
            Finish("EventCompleted");
            return;
        }

        // A pending yes/no prompt or battle owns its next command.
        if (executor.Context.PendingChoiceVariable is not null || executor.Context.PendingChoiceMenu is not null)
            return;
        if (phase == WorldEventPhase.SuspendedForBattle && TrainerBattles is not null)
            return;
        if (phase == WorldEventPhase.SuspendedForPokemonSelection)
            return;

        if (UsesEventClock(_eventId) && WaitsForClock(phase))
        {
            _signals.Add(new(_tick, phase.ToString(), _eventId!, executor.ExecutionId, "pc=" + executor.ProgramCounter));
            return;
        }

        if (phase != WorldEventPhase.SuspendedForChoice || _dialogue.Snapshot is not { } dialogue)
            throw new NotSupportedException("Unavailable continuation: " + phase);
        _signals.Add(new(_tick, "DialogueSuspended", _eventId!, executor.ExecutionId, dialogue.MessageId));
    }

    private string Recover(Exception ex)
    {
        string detail = ex.Message;
        if (_executor is not null && IsActive)
        {
            if (LastActionSource is { } origin)
                detail = $"{origin} · {detail}";
            _executor.Fail("Application recovery: " + ex.GetType().Name, _services);
            Finish("EventFailed: " + ex.GetType().Name);
        }
        _lastResult = "EventFailed: " + detail;
        return detail;
    }

    private void Finish(string result)
    {
        if (!IsActive)
            return;

        _lastResult = result;
        _choiceAnswer = null;
        _dialogue.SelectedCutUser = null;
        _authoredChoiceSelection = 0;
        _choiceYes = true;
        _choiceRevision++;
        // Keep the last execution available for diagnostics after releasing its locks.
        if (_dialogue.IsOpen)
            _dialogue.Close();
        if (_host.InputLocked)
            _host.ReleaseAll();

        if (_executor!.Context.Phase == WorldEventPhase.Completed)
            _movement.FinishExecution(_executor.ExecutionId);
        else
            _movement.CancelExecution(_executor.ExecutionId);
        Doors?.ClearExecution(_executor.ExecutionId);
        _specials?.ReleaseBerryPlot(_executor.ExecutionId);
        _specials?.ReleaseItemBall(_executor.ExecutionId);
        _specials?.ReleaseSurfMember(_executor.ExecutionId);
        if (_executor.Context.Phase != WorldEventPhase.Completed)
            _effects.Cancel(_executor.ExecutionId);

        _executor.Context.ClearSelectedObject();
        IsActive = false;
        RequiresNeutralInput = true;
        _signals.Add(new(_tick, result, _eventId!, _executor.ExecutionId, "Control returned once; callbacks invalidated"));
    }
}
