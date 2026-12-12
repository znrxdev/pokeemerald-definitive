using Emerald.World;
using Emerald.Battle;
using Emerald.Core;
using System.Text.Json;

namespace Emerald.Application;

public sealed record DialogueSnapshot(string ExecutionId, long Revision, string MessageId, string Speaker, string Text, int Page, int PageCount, string RawText, string SourcePath, string? VisibleText = null, bool TextComplete = true);
public sealed record EventCommandResult(bool Accepted, string Reason);
public sealed record WorldVariableSnapshot(string Id, int Value);
public sealed record EventSessionSnapshot(bool Active, string Phase, string? ExecutionId, string? EventId, bool InputLocked, DialogueSnapshot? Dialogue,
    string LastResult, int LockCount, int ReleaseCount, IReadOnlyList<string> Flags, IReadOnlyList<WorldVariableSnapshot> Variables, IReadOnlyList<EventTrace> Trace);
public sealed record EventLifecycleSignal(long Tick, string Kind, string EventId, string ExecutionId, string Detail);
public sealed record ActorSnapshot(string Map, string LocalId, ushort X, ushort Y, Facing Facing, bool IsInvisible = false);

public sealed record SourceChoiceSnapshot(string ExecutionId, long Revision, string Prompt, bool Yes);
public sealed partial class WorldEventSession
{
    private readonly WorldState _world;
    private readonly NativeObjectRegistry _objects;
    private readonly EventContentCatalog _content;
    private readonly NativeSourceMapTriggerRouter _triggers = new();
    private readonly RecordingEventHostService _host = new();
    private readonly EventDialogueService _dialogue;
    private readonly NativeEventServices _services;
    private readonly NativeMovementScheduler _movement;
    public SourceDoorService? Doors
    {
        get;
    }
    public SourceSoundService? Sounds
    {
        get;
    }
    public SourceFanfareService067? Fanfare
    {
        get;
    }
    public PokemonCenterHealSnapshot005? PokemonCenterHeal005 => _specials?.HealingSnapshot005;
    private int? _choiceAnswer; private long _choiceRevision; private bool _choiceYes = true;
    public SourceChoiceSnapshot? Choice => !IsActive || _executor?.Context.PendingChoiceVariable is null ? null : new(_executor.ExecutionId, _choiceRevision, _dialogue.LastText, _choiceYes);
    public NicknameRequest? Nickname => _specials?.Nickname;
    public CampaignMenuSession001? Menus001 => _specials?.Menus001;
    public WorldClock ClockState
    {
        get;
    }
    public WallClockSession Clock
    {
        get;
    }
    public StarterRescueSession? StarterBattle
    {
        get;
    }
    public WallyTutorialSession002? WallyTutorial002 => _specials?.WallyTutorial002;
    public bool BerryWateringActive002 => _specials?.BerryWateringActive002 == true;
    private Func<SurfEligibility002>? _surfCheck002;
    internal void BindSurf002(Action<string, int> start, Func<SurfEligibility002> inspect)
    {
        if (_specials is not null)
            _specials.SurfRequested002 = start;
        _surfCheck002 = inspect;
        if (_specials is not null)
        {
            _specials.Menus001.SurfPermission002 = _ => inspect();
            _specials.Menus001.SurfRequest002 = slot => start("party-surf-" + (++_sequence), slot);
        }
    }
    internal void BindBerryVisuals002(Func<int, bool> sparkling, Action<int> picked)
    {
        if (_specials is null)
            return;
        _specials.BerryIsSparkling002 = sparkling;
        _specials.BerryJustPicked002 = picked;
    }
    private readonly SourceSceneSpecials? _specials;
    private readonly SourceFieldEffectSession _effects = new();
    public IReadOnlyList<SourceEmotePose> Emotes => _effects.Poses.ToArray();
    public float SceneDarkness => _specials?.Darkness ?? 0;
    internal void HoldWhiteoutBlack() => _specials!.HoldWhiteoutBlack();
    public FieldRegionMapSnapshot008? FieldRegionMap008 => _specials?.RegionMap008?.Snapshot;
    public bool CloseFieldRegionMap008() => _specials?.RegionMap008?.Close() == true;
    public void SetRegionMapHeld008(Facing facing, bool held) => _specials?.RegionMap008?.SetHeld(facing, held);
    public IReadOnlyList<TimedMovementPose> MovementPoses => _movement.Poses;
    internal IReadOnlyList<string> ReferencedMovementActors002 => _executor?.Context.MovementActors002 ?? [];
    public IReadOnlyCollection<string> RetainedConnectedActors002 => _objects.RetainedConnectedActors002;
    public IReadOnlyList<ScheduledMovementSignal> MovementSignals => _movement.Signals;
    public int ProgramCounter => _executor?.ProgramCounter ?? 0;
    private EventScriptExecutor? _executor;
    private readonly List<EventLifecycleSignal> _signals = [];
    private long _sequence, _tick, _lastEntry = -1;
    private string? _eventId;
    private string _lastResult = "Ready";
    public bool IsActive
    {
        get; private set;
    }
    public bool RequiresNeutralInput
    {
        get; private set;
    }
    public bool CanConfirmDialogue => IsActive && _dialogue.Snapshot is not null && !_dialogue.AutoPrinting002 &&
        (_executor?.Context.Phase is WorldEventPhase.SuspendedForChoice or WorldEventPhase.SuspendedForText ||
         TrainerBattles?.Phase is TrainerCampaignPhase098.Intro or TrainerCampaignPhase098.DefeatText);
    internal void ApplyFieldOptions008(GameOptions options)
    {
        options.Validate();
        if (IsActive || _dialogue.IsOpen)
            throw new InvalidOperationException("Options cannot replace an active script's presentation.");
        _dialogue.ApplyOptions008(options);
        if (_specials is not null)
            _specials.Menus001.SourceOptions005 = options;
    }
    public IReadOnlyList<EventLifecycleSignal> Signals => _signals.AsReadOnly();
    public EventSessionSnapshot Snapshot => new(IsActive, _executor?.Context.Phase.ToString() ?? "Idle", _executor?.ExecutionId, _eventId, IsActive || _host.InputLocked,
        _dialogue.Snapshot, _lastResult, _host.LockCount, _host.ReleaseCount, Array.AsReadOnly(_world.Flags.Order(StringComparer.Ordinal).ToArray()),
        Array.AsReadOnly(_world.Vars.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => new WorldVariableSnapshot(p.Key, p.Value)).ToArray()),
        Array.AsReadOnly(_executor?.Context.Trace.ToArray() ?? []));
    public WorldEventSession(WorldState world, NativeObjectRegistry objects, EventContentCatalog content, ApplicationGameState? state = null, TrainerCampaignConfiguration098? trainers = null, SourceDoorCatalog? doors = null, IEventWarpService? warps = null, GameOptions? options = null, WorldClock? clockState = null)
    {
        options ??= new();
        _world = world;
        _objects = objects;
        _content = content;
        _dialogue = new(content, world, options);
        _movement = new(world, objects);
        _movement.SourceExitInputLocked002 = () => _host.InputLocked;
        _movement.ConnectedMapOwner002 = warps;
        if (state is not null && (trainers is not null || content.HasAuthoredTrainers))
            TrainerBattles = new(state, world, _dialogue, trainers ?? TrainerCampaignConfiguration098.SemanticV1(), content.AuthoredTrainer);
        Doors = doors is null ? null : new(world, doors);
        _movement.Doors = Doors;
        Sounds = content.SceneServicesEnabled ? new() : null;
        ClockState = clockState ?? new();
        Clock = new(ClockState);
        if (content.SceneServicesEnabled)
        {
            StarterBattle = new(world, state ?? throw new InvalidOperationException("Campaign requires the Application owner."));
            Fanfare = new();
            _specials = new(world, Clock, ClockState, StarterBattle, state, Sounds!, Fanfare, options, _movement, _dialogue);
        }
        _services = new(_dialogue, _host, _movement, new SourceWorldStateService(world), objects, TrainerBattles, Doors, Sounds, warps, _specials, Fanfare)
        {
            Authored = content.HasAuthoredPrograms ? new AuthoredPartyEvents(state ??
                throw new InvalidOperationException("Authored events require an Application state owner.")) : null
        };
        BindKeyItemUse002(state);
    }
    public void Tick(long tick, Facing? held)
    {
        if (tick <= _tick)
            return;
        _tick = tick;
        _movement.ObserveTick(tick);
        _dialogue.Tick();
        Clock.Tick(held);
        Fanfare?.Tick(tick);
        try
        {
            _specials?.Tick(tick);
        }
        catch (Exception ex) { Recover(ex); return; }
        _effects.Tick(tick, _world.CurrentMap, _objects, _movement.Signals);
        if (Menus001 is { EventOwned: true } eventMenu)
            eventMenu.TickSourceUi005();
        if (!IsActive && held is null)
            RequiresNeutralInput = false;
        if (!IsActive || !UsesEventClock(_eventId))
            return;
        try
        {
            _movement.AdvanceClock(_executor!.ExecutionId, tick);
            _effects.Tick(tick, _world.CurrentMap, _objects, _movement.Signals);
            if (Doors?.OwnedBy102(_executor.ExecutionId) == true)
                Doors.AdvanceClock(_executor.ExecutionId, tick);
            if (_executor.Context.Phase is WorldEventPhase.SuspendedForMovement or WorldEventPhase.SuspendedForDelay or WorldEventPhase.SuspendedForDoor or WorldEventPhase.SuspendedForWarp or WorldEventPhase.SuspendedForSpecial or WorldEventPhase.SuspendedForFanfare or WorldEventPhase.SuspendedForText or WorldEventPhase.SuspendedForSound)
                Resume(false);
        }
        catch (Exception ex) { Recover(ex); }
    }
    public void TickFieldMenuFrame005()
    {
        if (Menus001 is not { IsOpen: true, EventOwned: false } menu)
            return;
        Fanfare?.AdvanceFrame();
        menu.TickSourceUi005();
    }
    private EventCommandResult Result(bool accepted, string reason)
    {
        _lastResult = reason;
        return new(accepted, reason);
    }
    public EventCommandResult Interact(bool avatarBusy, Predicate<string>? ambientActorWalking = null)
    {
        if (IsActive)
            return Result(false, "EventAlreadyActive");
        if (avatarBusy)
            return Result(false, "AvatarBusy");
        int x = _world.Position.X + (_world.Facing == Facing.Left ? -1 : _world.Facing == Facing.Right ? 1 : 0);
        int y = _world.Position.Y + (_world.Facing == Facing.Up ? -1 : _world.Facing == Facing.Down ? 1 : 0);
        int objectX = x, objectY = y;
        // field_control_avatar.c reaches one additional tile across MB_COUNTER.
        if (_world.EffectiveCell(_world.CurrentMap, x, y)?.Behavior == 0x80)
        {
            objectX += _world.Facing == Facing.Left ? -1 : _world.Facing == Facing.Right ? 1 : 0;
            objectY += _world.Facing == Facing.Up ? -1 : _world.Facing == Facing.Down ? 1 : 0;
        }
        var npc = _objects.ActiveObjects.FirstOrDefault(o => o.X == objectX && o.Y == objectY);
        if (npc is not null)
        {
            if (npc.Definition.IsAuthored && ambientActorWalking?.Invoke(npc.Definition.LocalId) == true)
                return Result(false, "ObjectMoving");
            var definition = _world.Maps.Find(_world.CurrentMap)!.Objects.Single(o => o.LocalId == npc.Definition.LocalId);
            if (!TerrainRules.ElevationsMeet(_world.Elevation, definition.Elevation))
                return Result(false, "ObjectElevationMismatch");
            return Begin(npc.Definition.ScriptSymbol, npc.Definition, npc.Definition.LocalId);
        }
        var map = _world.Maps.Find(_world.CurrentMap)!;
        if (map.AuthoredPackageId is not null)
            return _content.SceneServicesEnabled && _surfCheck002?.Invoke().Allowed == true
                ? Begin("EventScript_UseSurf", null, "Water")
                : Result(false, "NoEventInFront");
        using var json = JsonDocument.Parse(map.OriginalHeaderJson);
        string? rejectedBackground = null;
        foreach (var bg in json.RootElement.GetProperty("bg_events").EnumerateArray())
        {
            if (bg.GetProperty("x").GetInt32() != x || bg.GetProperty("y").GetInt32() != y || bg.GetProperty("type").GetString() != "sign")
                continue;
            if (!TerrainRules.ElevationsMeet(_world.Elevation, checked((byte)bg.GetProperty("elevation").GetInt32())))
            {
                rejectedBackground = "BackgroundElevationMismatch";
                continue;
            }
            string facing = bg.GetProperty("player_facing_dir").GetString()!;
            bool faces = facing switch
            {
                "BG_EVENT_PLAYER_FACING_ANY" => true,
                "BG_EVENT_PLAYER_FACING_NORTH" => _world.Facing == Facing.Up,
                "BG_EVENT_PLAYER_FACING_SOUTH" => _world.Facing == Facing.Down,
                "BG_EVENT_PLAYER_FACING_WEST" => _world.Facing == Facing.Left,
                "BG_EVENT_PLAYER_FACING_EAST" => _world.Facing == Facing.Right,
                _ => false
            };
            if (!faces)
            {
                rejectedBackground = "BackgroundFacingMismatch";
                continue;
            }
            return Begin(bg.GetProperty("script").GetString()!, null, "Sign");
        }
        if (_content.SceneServicesEnabled && _world.EffectiveCell(_world.CurrentMap, x, y) is { } metatile)
        {
            // field_control_avatar.c:GetInteractionScript resolves object and
            // explicit background scripts before behavior-based interactions.
            string? script = metatile.Behavior switch
            {
                var behavior when behavior == SourcePcUi005.PcBehavior => "EventScript_PC",
                0x86 when _world.Facing == Facing.Up => "EventScript_TV", // MB_TELEVISION
                0x8F => "EventScript_Questionnaire", // MB_QUESTIONNAIRE
                0xE0 => "EventScript_PictureBookShelf", // MB_PICTURE_BOOK_SHELF
                0xE1 => "EventScript_BookShelf", // MB_BOOKSHELF
                0xE2 => "EventScript_PokemonCenterBookShelf", // MB_POKEMON_CENTER_BOOKSHELF
                0xE5 => "EventScript_ShopShelf", // MB_SHOP_SHELF
                0x85 => "EventScript_RegionMap", // MB_REGION_MAP
                _ => _surfCheck002?.Invoke().Allowed == true ? "EventScript_UseSurf" : null
            };
            if (script is not null)
                return Begin(script, null, metatile.Behavior == SourcePcUi005.PcBehavior ? "PC" : "Sign");
        }
        return Result(false, rejectedBackground ?? "NoEventInFront");
    }
    public void PositionEntered(long stepId)
    {
        // La identidad del paso evita repetir por frame; no consume permanentemente un trigger ordinario.
        if (_lastEntry == stepId)
            return;
        _lastEntry = stepId;
        if (IsActive)
            return;
        if (_triggers.Resolve(_world) is not { } match)
            return;
        _signals.Add(new(_tick, "CoordinateCandidate", match.Script, "", $"{match.Map}({match.X},{match.Y}) {match.Variable}={match.ExpectedValue}"));
        _ = BeginFieldCallback102(match.Script, "Coordinate event");
    }
    public void NavigateChoice()
    {
        if (Choice is not null)
        {
            _choiceYes = !_choiceYes;
            _choiceRevision++;
        }
    }
    public EventCommandResult SelectChoice(string owner, long revision, bool? yes = null)
    {
        if (Choice is not { } choice || choice.ExecutionId != owner || choice.Revision != revision)
            return Result(false, "StaleSourceChoice");
        _choiceAnswer = (yes ?? _choiceYes) ? 1 : 0;
        _choiceYes = true;
        _choiceRevision++;
        try
        {
            Resume(true);
            return Result(true, "SourceChoiceCommitted");
        }
        catch (Exception ex) { _choiceAnswer = null; Recover(ex); return Result(false, "EventFailed: " + ex.Message); }
    }
    public bool SubmitNickname(string owner, string? name) => _specials?.SubmitNickname(owner, name) == true;
    public void ValidateProgram(string id) => _content.GetExecutable(id, _world);
    public EventCommandResult RunMapCallback(string map, string id)
        => RunMapCallback(map, id, null);

    internal EventCommandResult RunMapCallback(string map, string id, string? healer)
    {
        if (map != _world.CurrentMap)
            return Result(false, "StaleMapCallback");
        if (healer is not null && _objects.Find(healer) is null)
            return Result(false, "SourceHealerUnavailable");
        return BeginFieldCallback102(id, "Map callback", healer);
    }
    private EventCommandResult BeginFieldCallback102(string id, string speaker, string? healer = null)
    {
        bool priorNeutral = RequiresNeutralInput, priorLocked = _host.InputLocked;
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
            Resume(false);
        return true;
    }
    private EventCommandResult Begin(string id, SourceObjectEvent? selected, string speaker, string? healer = null,
        IReadOnlyList<EventOperation>? prelude = null)
    {
        if (IsActive)
            return Result(false, "EventAlreadyActive");
        try
        {
            var program = _content.GetExecutable(id, _world);
            if (program.Label == SourceQuestionnaireLowering002.Entry && program.SourcePath == SourceQuestionnaireLowering002.PathInSource)
                (_specials ?? throw new InvalidOperationException("Questionnaire services unavailable.")).BindQuestionnaire002(_objects);
            if (selected?.GraphicsId == "OBJ_EVENT_GFX_NURSE" &&
                program.Operations.Any(operation => operation is { Code: EventOpCode.Special, Argument: "StartPokemonCenterHeal" }))
                _specials?.ValidateOpeningNurse();
            // Append the approach and enter there so source jump targets keep
            // their original program counters.
            var operations = prelude is null ? program.Operations : program.Operations.Concat(prelude).ToArray();
            _eventId = id;
            _executor = new(operations, $"event-{++_sequence:D4}", externalMovementClock: UsesEventClock(id),
                entryPoint: prelude is null ? 0 : program.Operations.Count);
            if (program.Label == SourceItemBallLowering002.Entry && program.SourcePath == SourceItemBallLowering002.PathInSource)
                (_specials ?? throw new InvalidOperationException("Source item-ball service unavailable."))
                    .BindItemBall002(_executor.ExecutionId, selected ?? throw new InvalidOperationException("No selected source item ball."), _objects);
            if (program.SourcePath == "data/scripts/berry_tree.inc")
                (_specials ?? throw new InvalidOperationException("Berry plot service unavailable."))
                    .BindBerryPlot002(_executor.ExecutionId, selected ?? throw new InvalidOperationException("No selected source berry plot."));
            if (selected.HasValue)
            {
                _executor.Context.SelectObject(selected.Value);
                if (program.Operations.Any(o => o.Code == EventOpCode.CopyVar && o.Target == "VAR_FACING" || o.Argument == "VAR_FACING"))
                    _world.SetVar("VAR_FACING", _world.Facing switch
                    {
                        Facing.Down => 1,
                        Facing.Up => 2,
                        Facing.Left => 3,
                        _ => 4
                    });
            }
            foreach (var pair in _world.Vars)
                _executor.Context.Vars[pair.Key] = pair.Value;
            if (healer is not null)
            {
                // SetWhiteoutRespawnWarpAndHealerNPC binds both native scratch variables.
                _executor.Context.ObjectVars["VAR_LAST_TALKED"] = healer;
                _executor.Context.ObjectVars["VAR_0x800B"] = healer;
            }
            foreach (string flag in _world.Flags)
                _executor.Context.Flags.Add(flag);
            var trainerEntry = program.Operations.FirstOrDefault(op => op.Code == EventOpCode.StartTrainerBattle);
            string displaySpeaker = trainerEntry.Code == EventOpCode.StartTrainerBattle
                ? _content.AuthoredTrainer(trainerEntry.Argument)?.Definition.Name ?? TrainerCatalog.Get(trainerEntry.Argument).Name
                : speaker;
            _dialogue.Bind(_executor.ExecutionId, displaySpeaker);
            IsActive = true;
            RequiresNeutralInput = true;
            _signals.Add(new(_tick, "EventStarted", id, _executor.ExecutionId, program.SourcePath + ":" + program.SourceLine));
            Resume(false);
            return Result(true, IsActive ? (_executor.Context.Phase == WorldEventPhase.SuspendedForChoice ? "DialogueSuspended" : _executor.Context.Phase.ToString()) : "EventCompleted");
        }
        catch (NotSupportedException ex)
        {
            _signals.Add(new(_tick, "EventBlocked", id, "", ex.Message));
            if (IsActive)
                Recover(ex);
            return Result(false, "UnsupportedEvent: " + ex.Message);
        }
        catch (Exception ex) { Recover(ex); return Result(false, "EventFailed: " + ex.Message); }
    }
    public EventCommandResult Confirm(string executionId, long revision)
    {
        if (!IsActive || _executor?.ExecutionId != executionId || _dialogue.Snapshot?.Revision != revision)
            return Result(false, "StaleDialogueAcknowledgement");
        if (_dialogue.AutoPrinting002)
            return Result(false, "SourceAutoPrintingOwnsInput");
        if (_executor.Context.Phase == WorldEventPhase.SuspendedForSound)
            return Result(false, "SoundWaitOwnsInput");
        if (_executor.Context.Phase is not (WorldEventPhase.SuspendedForChoice or WorldEventPhase.SuspendedForText) &&
            TrainerBattles?.Phase is not (TrainerCampaignPhase098.Intro or TrainerCampaignPhase098.DefeatText))
            return Result(false, "SourceWaitOwnsInput");
        try
        {
            if (_dialogue.Reveal())
                return Result(true, "TextRevealed");
            if (_executor.Context.Phase == WorldEventPhase.SuspendedForText)
            {
                if (!_dialogue.IsFullyPrinted)
                {
                    Sounds?.Play(executionId, "SE_SELECT");
                    _dialogue.Advance();
                }
                return Result(true, "SourceMessagePrinting");
            }
            if (!_dialogue.Advance())
            {
                Sounds?.Play(executionId, "SE_SELECT");
                return Result(true, "PageAdvanced");
            }
            if (TrainerBattles is { Phase: TrainerCampaignPhase098.Intro or TrainerCampaignPhase098.DefeatText })
            {
                TrainerBattles.ConfirmDialogue(executionId);
                if (TrainerBattles.Phase == TrainerCampaignPhase098.Active)
                    return Result(true, "TrainerBattleActive");
                if (TrainerBattles.Phase == TrainerCampaignPhase098.Evolving105)
                    return Result(true, "TrainerEvolutionPending");
                Resume(false);
            }
            else
                Resume(true);
            return Result(true, IsActive ? (_executor!.Context.Phase == WorldEventPhase.SuspendedForChoice ? "DialogueSuspended" : _executor.Context.Phase.ToString()) : "EventCompleted");
        }
        catch (Exception ex) { Recover(ex); return Result(false, "EventFailed: " + ex.Message); }
    }
    public EventCommandResult CancelDialogue() => Result(false, IsActive ? "CancellationNotAllowedByMessageScript" : "NoActiveEvent");
    public EventCommandResult DiagnosticAbort(string executionId)
    {
        if (!IsActive || _executor?.ExecutionId != executionId)
            return Result(false, "StaleExecution");
        try
        {
            _executor.Cancel("Explicit diagnostic session abort", _services);
        }
        finally { Finish("DiagnosticAbort"); }
        return Result(true, "DiagnosticAborted");
    }
    internal void ReleaseTrainerForWhiteout098(string executionId)
    {
        if (!IsActive || _executor?.ExecutionId != executionId ||
            TrainerBattles is not { Phase: TrainerCampaignPhase098.Lost, Request: { } request } || request.ExecutionId != executionId)
            throw new InvalidOperationException("No lost trainer event owns recovery.");
        _executor.Cancel("Confirmed trainer loss transfers to original whiteout", _services);
        Finish("TrainerWhiteout");
    }
    private void Resume(bool acknowledged)
    {
        _executor!.RunUntilSuspendedOrComplete(() => null, world: _world, services: _services, confirmationProvider: () => acknowledged, choiceProvider: _ => { var answer = _choiceAnswer; _choiceAnswer = null; return answer; });
        if (_executor.Context.Phase == WorldEventPhase.Completed)
        {
            Finish("EventCompleted");
            return;
        }
        if (_executor.Context.PendingChoiceVariable is not null)
            return;
        if (_executor.Context.Phase == WorldEventPhase.SuspendedForBattle && TrainerBattles is not null)
            return;
        if (UsesEventClock(_eventId) && _executor.Context.Phase is WorldEventPhase.SuspendedForMovement or WorldEventPhase.SuspendedForDelay or WorldEventPhase.SuspendedForDoor or WorldEventPhase.SuspendedForWarp or WorldEventPhase.SuspendedForSpecial or WorldEventPhase.SuspendedForFanfare or WorldEventPhase.SuspendedForText or WorldEventPhase.SuspendedForSound)
        {
            _signals.Add(new(_tick, _executor.Context.Phase.ToString(), _eventId!, _executor.ExecutionId, "pc=" + _executor.ProgramCounter));
            return;
        }
        if (_executor.Context.Phase != WorldEventPhase.SuspendedForChoice || _dialogue.Snapshot is null)
            throw new NotSupportedException("Unavailable continuation: " + _executor.Context.Phase);
        _signals.Add(new(_tick, "DialogueSuspended", _eventId!, _executor.ExecutionId, _dialogue.Snapshot.MessageId));
    }

    private bool UsesEventClock(string? id) => _content.MovementEnabled || _content.IsAuthoredProgram(id);
    private void Recover(Exception ex)
    {
        if (_executor is not null && IsActive)
        {
            _executor.Fail("Application recovery: " + ex.GetType().Name, _services);
            Finish("EventFailed: " + ex.GetType().Name);
        }
        _lastResult = "EventFailed: " + ex.Message;
    }
    private void Finish(string result)
    {
        if (!IsActive)
            return;
        _lastResult = result;
        // La limpieza de resiliencia no ejecuta el resto del script ni concede efectos narrativos.
        if (_dialogue.IsOpen)
            _dialogue.Close();
        if (_host.InputLocked)
            _host.ReleaseAll();
        if (_executor!.Context.Phase == WorldEventPhase.Completed)
            _movement.FinishExecution(_executor.ExecutionId);
        else
            _movement.CancelExecution(_executor.ExecutionId);
        Doors?.ClearExecution(_executor.ExecutionId);
        _specials?.ReleaseBerryPlot002(_executor.ExecutionId);
        _specials?.ReleaseItemBall002(_executor.ExecutionId);
        _specials?.ReleaseSurfMember002(_executor.ExecutionId);
        if (_executor.Context.Phase != WorldEventPhase.Completed)
            _effects.Cancel(_executor.ExecutionId);
        _executor.Context.ClearSelectedObject();
        IsActive = false;
        RequiresNeutralInput = true;
        _signals.Add(new(_tick, result, _eventId!, _executor.ExecutionId, "Control returned once; callbacks invalidated"));
    }
}

internal sealed class EventDialogueService(EventContentCatalog content, WorldState world, GameOptions options) : IDialogueService
{
    internal void ApplyOptions008(GameOptions value)
    {
        value.Validate();
        options = value;
    }
    private readonly List<string> _history = [];
    private string _executionId = "", _speaker = "";
    private SourceDialogueEntry? _entry;
    private string[] _pages = [];
    private int _page;
    private long _revision;
    private readonly SourceTextPlayback _playback = new();
    public string LastText { get; private set; } = "";
    public bool IsOpen => _entry is not null;
    public bool AutoPrinting002
    {
        get; private set;
    }
    public bool IsFullyPrinted => !IsOpen || _page + 1 == _pages.Length && (!content.SceneServicesEnabled || _playback.Complete);
    public string? CurrentMessage => _entry?.Id;
    public IReadOnlyList<string> History => _history.AsReadOnly();
    public DialogueSnapshot? Snapshot => _entry is null ? null : new(_executionId, _revision, _entry.Id, _speaker, _pages[_page], _page + 1, _pages.Length, _entry.RawText, _entry.SourcePath, content.SceneServicesEnabled ? _playback.Text[.._playback.VisibleCharacters] : null, !content.SceneServicesEnabled || _playback.Complete);
    public void Tick()
    {
        if (IsOpen && content.SceneServicesEnabled)
            _playback.Tick(options);
    }
    public bool Reveal()
    {
        if (!content.SceneServicesEnabled || _playback.Complete)
            return false;
        _playback.RevealToNextPause();
        return true;
    }
    public void Bind(string executionId, string speaker)
    {
        _executionId = executionId;
        _speaker = speaker;
    }
    public void Show(string id)
        => Begin(content.Dialogue(id), autoPrint: false);

    internal void ShowAutomatically002(SourceDialogueEntry entry)
    {
        if (!content.SceneServicesEnabled)
            throw new InvalidOperationException("Source scene text is unavailable.");
        if (IsOpen)
            Close();
        Begin(entry, autoPrint: true);
    }

    private void Begin(SourceDialogueEntry entry, bool autoPrint)
    {
        if (IsOpen)
            throw new InvalidOperationException("Dialogue already open.");
        _entry = entry;
        AutoPrinting002 = autoPrint;
        string text = content.SceneServicesEnabled && !autoPrint && !content.IsAuthoredDialogue(entry.Id)
            ? SourceTextVariables.Expand(entry.DisplayText, world.TextVariables) : entry.DisplayText;
        LastText = text;
        _pages = content.SceneServicesEnabled ? SourcePages(text) : text.Split('\f').Select(p => p.Replace('\u001b', '\n')).ToArray();
        _page = 0;
        _revision++;
        _history.Add(entry.Id);
        if (content.SceneServicesEnabled)
            _playback.Load(_pages[_page]);
    }
    public bool Advance()
    {
        if (!IsOpen)
            throw new InvalidOperationException("No dialogue.");
        _revision++;
        if (_page + 1 < _pages.Length)
        {
            _page++;
            if (content.SceneServicesEnabled)
                _playback.Load(_pages[_page]);
            return false;
        }
        return true;
    }
    public void Close()
    {
        _entry = null;
        _pages = [];
        AutoPrinting002 = false;
        _revision++;
    }
    private static string[] SourcePages(string text)
    {
        var pages = new List<string>();
        foreach (string paragraph in text.Split('\f'))
        {
            string? prior = null;
            foreach (string step in paragraph.Split('\u001b'))
            {
                string view = prior is null ? step : prior.Split('\n').Last() + "\n" + step;
                pages.Add(view);
                prior = view;
            }
        }
        return pages.ToArray();
    }
}
