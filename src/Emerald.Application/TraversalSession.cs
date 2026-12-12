using Emerald.World;
using Emerald.Core;
using MapPosition = Emerald.World.MapPosition;

namespace Emerald.Application;

public sealed record TraversalSnapshot(long Tick, string Map, int X, int Y, Facing Facing, byte Elevation, string Phase, int RemainingTicks,
    long StepId, int CompletedSteps, int Transitions, string LastOutcome, MapPosition From, MapPosition To, int DurationTicks);
public sealed record TraversalSignal(long Tick, long StepId, string Kind, string Map, int X, int Y, string Detail);
public sealed record ReplayInput(int Tick, string? Direction);
public sealed record TraversalReplay(int TotalTicks, ReplayInput[] Inputs, string Description);

/// <summary>Fixed 60 Hz application coordinator. WorldState alone commits cells; presentation consumes immutable values.</summary>
public sealed partial class TraversalSession : IEventWarpService
{
    private readonly Func<WorldMap, WarpResourceStatus>? _warpResources;
    private string _warpPhase = "Idle", _warpResult = "Ready";
    private int _warpTicks;
    private long _warpSequence;
    private bool _warpNeutral;
    private ResolvedWorldWarp? _pendingWarp;
    private MapPosition _warpRollback;
    private string? _warpDoorOwner;
    public WarpTransitionSnapshot WarpSnapshot => new(_warpPhase, _warpTicks > 0, _warpNeutral, _warpSequence, _warpResult, _pendingWarp);
    public const int WalkTicks = 16, TurnTicks = 4, LedgeJumpTicks = 32, RunTicks002 = 8;
    private readonly WorldState _world;
    private readonly NativeObjectRegistry _objects = new();
    private int _remaining, _duration, _completed;
    private long _tick, _step;
    private string _phase = "Idle", _outcome = "Ready";
    private MapPosition _from, _to, _fromBeforeStep;
    private readonly List<TraversalSignal> _signals = [];
    private readonly List<TraversalSnapshot> _checkpoints = [];
    public TraversalSnapshot Snapshot => new(_tick, _world.CurrentMap, _world.Position.X, _world.Position.Y, _world.Facing, _world.Elevation, _phase, _remaining, _step, _completed, _world.WarpCount, _outcome, _from, _to, _duration);
    public bool IsRunningStep002 => !IsSurfing002 && _duration == RunTicks002 && _phase is "Walking" or "Transition";
    public IReadOnlyList<TraversalSignal> Signals => _signals.AsReadOnly();
    public IReadOnlyList<TraversalSnapshot> Checkpoints => _checkpoints.AsReadOnly();
    public IReadOnlyList<DynamicObjectSnapshot> Occupants => _world.DynamicObjects;
    public WorldMapCatalogue Catalogue
    {
        get;
    }
    public WorldEventSession? Events
    {
        get;
    }
    public ApplicationGameState GameState
    {
        get;
    }
    public PartyState Party => GameState.Party;
    public Emerald.World.WorldStateSnapshot WorldSnapshot => _world.Snapshot();
    public string PlayerName => _world.PlayerName;
    public string SourceMapMusic005 => IsSurfing002 || SurfOwnsInput002 ? "MUS_SURF" : _world.DefaultMusic;
    public int PlayerGender => _world.PlayerGender;
    public bool IsPlayerHidden => _world.IsPlayerHidden;
    public MapPosition? DynamicWarp => _world.DynamicWarp;
    public string? Respawn => _world.Respawn;
    public IReadOnlyDictionary<string, string> SourceGraphics => _world.SourceGraphics;
    public string ResolveSourceGraphics(string graphicsId) => _world.ResolveSourceGraphics(graphicsId);
    public string? SourceLocationName008()
    {
        if (_world.HasFlag("FLAG_HIDE_MAP_NAME_POPUP"))
            return null;
        var map = Catalogue.Find(_world.CurrentMap)!;
        if (map.AuthoredPackageId is not null)
            return map.Name;
        using var header = System.Text.Json.JsonDocument.Parse(map.OriginalHeaderJson);
        var fields = header.RootElement;
        return fields.TryGetProperty("show_map_name", out var show) && show.GetBoolean()
            ? DisplayLocationName(fields) : null;
    }
    public string SaveLocationName013(string mapId)
    {
        if (Catalogue.Find(mapId) is not { } map)
            return mapId;
        using var header = System.Text.Json.JsonDocument.Parse(map.OriginalHeaderJson);
        return DisplayLocationName(header.RootElement) ?? map.Name;
    }
    private static string? DisplayLocationName(System.Text.Json.JsonElement header)
    {
        if (header.TryGetProperty("display_name", out var name))
            return name.GetString();
        return header.TryGetProperty("region_map_section", out var section) && section.GetString() is { } id
            ? FieldRegionMapSession008.NameOf(id) : null;
    }
    public IReadOnlyList<SourceMetatileChange> MetatileChanges => _world.MetatileChanges;
    public WorldCell? EffectiveCell(int x, int y) => _world.EffectiveCell(_world.CurrentMap, x, y);
    public MapLifecycleSnapshot? Lifecycle => _lifecycle?.Snapshot;
    public TruckSequence? Truck
    {
        get; private set;
    }
    private readonly IReadOnlyList<SourceMapScriptDefinition>? _mapScripts;
    private readonly SourceDoorCatalog? _doors;
    private GameOptions? _options;
    public GameOptions EffectiveOptions008 => _options ?? new();
    public void ApplyFieldOptions008(GameOptions options)
    {
        options.Validate();
        if (SaveBlockedReason is not null)
            throw new InvalidOperationException("Options require a settled campaign boundary.");
        Events?.ApplyFieldOptions008(options);
        _options = options;
    }
    private MapLifecycleSession? _lifecycle;
    private string? _scriptWarpOwner, _scriptWarpCompleted, _scriptWarpFailure;
    public IReadOnlyList<ActorSnapshot> Actors => Array.AsReadOnly(_objects.ActiveObjects.Select(o => new ActorSnapshot(o.Definition.Map, o.Definition.LocalId, o.X, o.Y, o.Facing, o.IsInvisible)).ToArray());
    public TraversalSession(WorldMapCatalogue catalogue, string map = "MAP_LITTLEROOT_TOWN", ushort x = 10, ushort y = 10, Facing facing = Facing.Down, IReadOnlyDictionary<string, int>? diagnosticVariables = null, EventContentCatalog? eventContent = null, Func<WorldMap, WarpResourceStatus>? warpResources = null, InteriorStartupState? startup = null, ApplicationGameState? gameState = null, TrainerCampaignConfiguration098? trainers = null, NewGameInitialization? newGame = null, IReadOnlyList<SourceMapScriptDefinition>? mapScripts = null, SourceDoorCatalog? doors = null, GameOptions? options = null, bool deferLifecycle = false, WorldClock? clockState = null)
    {
        _mapScripts = mapScripts;
        _doors = doors;
        _options = options;
        _persistentContent = eventContent;
        _persistentTrainers = trainers ?? new(_ => throw new NotSupportedException("No explicit source trainer identity input is available; no team or seed is invented."));
        Catalogue = catalogue;
        _warpResources = warpResources;
        GameState = gameState ?? ApplicationGameState.Empty(BitConverter.ToUInt32(System.Security.Cryptography.RandomNumberGenerator.GetBytes(4)));
        if (catalogue.Find(map)?.Cell(x, y) is not { } cell || cell.Collision != 0)
            throw new InvalidDataException("Invalid traversal start.");
        _world = new(map, x, y, facing, catalogue)
        {
            EnableInteriorWarps = warpResources is not null
        };
        _from = _to = _world.Position;
        if (diagnosticVariables is not null)
        foreach (var pair in diagnosticVariables)
            _world.SetVar(pair.Key, pair.Value);
        if (startup is not null)
        {
            // Perfil diagnóstico de visibilidad derivado de fuente; no reconstruye la historia ni una partida.
            _world.SetPlayerIdentity("PLAYER", startup.PlayerGender);
            foreach (string flag in startup.Flags)
                _world.SetFlag(flag);
        }
        if (newGame is not null)
        {
            if (startup is not null || diagnosticVariables is not null)
                throw new InvalidOperationException("New game cannot mix diagnostic state.");
            if (map != "MAP_INSIDE_OF_TRUCK" || x != catalogue.Find(map)!.Width / 2 || y != catalogue.Find(map)!.Height / 2)
                throw new InvalidOperationException("Original NewGame must start at truck layout center.");
            if (GameState.PlayerIdentity is null || Party.Count != 0 || GameState.Wallet.Money != 3000 || GameState.Inventory.Snapshot().Count != 0)
                throw new InvalidOperationException("NewGame requires the initialized Application owner and source empty party/bag/economy.");
            Truck = new();
            _world.SetPlayerIdentity(newGame.Profile.Name, (int)newGame.Profile.Avatar);
            _world.MarkFreshNewGame();
            var reset = DataDrivenEventProgramCodec.ToCompiled(newGame.ResetMapFlags);
            if (reset.Label != "EventScript_ResetAllMapFlags" || reset.Operations.Any(op => op.Code is not (EventOpCode.SetFlag or EventOpCode.SetVar or EventOpCode.Call or EventOpCode.Return or EventOpCode.InitializeBerryTree or EventOpCode.End)))
                throw new InvalidDataException("Unsupported reset contract.");
            var executor = new EventScriptExecutor(reset.Operations, "new-game-reset");
            executor.RunUntilSuspendedOrComplete(() => null, _world);
            if (executor.Context.Phase != WorldEventPhase.Completed)
                throw new InvalidDataException("Map initialization did not complete.");
        }
        // Diagnostic traversal starts with clear flags/zero vars; it is not a NewGame/save/story reconstruction.
        EnterMap();
        if (eventContent is not null)
            Events = new(_world, _objects, eventContent, GameState, _persistentTrainers, doors, eventContent.SceneServicesEnabled ? this : null, options, clockState);
        Events?.BindBerryVisuals002(IsBerrySparkling002, MarkBerryPicked002);
        Events?.BindSurf002(StartSurf002, () => SourceSurfEligibility002.Inspect(_world, Party));
        if (mapScripts is not null)
        {
            _lifecycle = new(_world, Events ?? throw new InvalidOperationException("Callbacks require event content."), mapScripts, eventContent?.SceneServicesEnabled == true);
            if (!deferLifecycle)
                _lifecycle.EnterMap();
        }
        _checkpoints.Add(Snapshot);
    }
    private SourceObjectEvent[] ObjectDefinitions002(WorldMap map) => map.Objects.Select(o => new SourceObjectEvent(map.Id, o.LocalId, o.GraphicsId, o.X, o.Y,
        o.AuthoredFacing ?? SourceNpcFacing002.InitialFacing(o.MovementType,
            o.MovementType.EndsWith("_UP", StringComparison.Ordinal) ? Facing.Up : o.MovementType.EndsWith("_LEFT", StringComparison.Ordinal) ? Facing.Left : o.MovementType.EndsWith("_RIGHT", StringComparison.Ordinal) ? Facing.Right : Facing.Down),
        o.MovementType, ScriptFor(o), "", map.AuthoredPackageId is { } package
            ? $"forge://{package}/{map.Id}/actors/{o.LocalId}" : $"data/maps/{map.Name}/map.json",
        o.Flag, o.MovementRangeX, o.MovementRangeY)
    {
        IsAuthored = map.AuthoredPackageId is not null,
        AuthoredVisibility = o.AuthoredVisibility
    }).ToArray();
    private void EnterMap(bool restoreStable = false, bool preserveSourceMovement002 = false)
    {
        // LoadMap/LoadMapFromCameraTransition clear savedMusic before running
        // MAP_SCRIPT_ON_TRANSITION. A restored stable save keeps its explicit
        // value; merely refreshing an actor pose never changes music state.
        if (!restoreStable && _persistentContent?.SceneServicesEnabled == true)
            _world.SaveMusic("MUS_DUMMY");
        if (!preserveSourceMovement002)
        {
            if (!restoreStable && _persistentContent?.SceneServicesEnabled == true)
                _world.ClearTemporaryFieldEventData008();
            _world.ResetTransientActorFlags008();
        }
        ResetWildOnMapEntry();
        _ambientWalks008.Clear();
        _ambientFacingInView002.Clear();
        _ambientEntry008 = _tick;
        _authoredAmbientTick = 0;
        _world.ResetMapMetatiles(_world.CurrentMap);
        var map = Catalogue.Find(_world.CurrentMap)!;
        var definitions = ObjectDefinitions002(map);
        if (preserveSourceMovement002)
            _objects.EnterConnectedMap002(map.Id, _world, definitions, Events!.ReferencedMovementActors002);
        else
            _objects.EnterMap(map.Id, _world, definitions);
        if (!restoreStable && _world.IsFreshNewGame && map.Id == "MAP_LITTLEROOT_TOWN"
            && _world.HasFlag("FLAG_RESCUED_BIRCH") && _objects.Find("LOCALID_LITTLEROOT_TWIN") is { } twin)
        {
            // After the rescue the guide returns to her ordinary town placement.
            _objects.SetObjectPermanentPosition(_world, twin.Definition.LocalId, twin.Definition.X, twin.Definition.Y);
            _objects.SetObjectMovementType(_world, twin.Definition.LocalId, twin.Definition.MovementType);
        }
        if (!restoreStable)
            ProcessBerryTime002();
        _lifecycle?.EnterMap();
    }
    public bool TryCommand(Facing direction, bool runHeld = false)
    {
        if (FieldInputBlocked() || !Enum.IsDefined(direction) || Events is { IsActive: true } or { RequiresNeutralInput: true })
            return false;
        _from = _world.Position;
        _to = _from;
        _fromBeforeStep = _from;
        if (direction != _world.Facing)
        {
            _world.Face(direction);
            _phase = "Turning";
            _remaining = _duration = TurnTicks;
            _outcome = "TurnOnly";
            _signals.Add(new(_tick, _step, "Turn", _world.CurrentMap, _world.Position.X, _world.Position.Y, direction.ToString()));
            return true;
        }
        if (_warpResources is not null && WorldWarpResolver.ArrowDirection(Catalogue.Find(_world.CurrentMap)!.Cell(_world.Position.X, _world.Position.Y)!.Behavior) == direction)
        {
            if (HasCoordinateCandidate())
            {
                WarpSignal("WarpBlockedByCoordinateEvent", "Source step script has priority");
                return false;
            }
            _warpRollback = _world.Position;
            BeginWarp();
            return true;
        }
        bool surfing = IsSurfing002;
        bool running = !surfing && runHeld && _world.HasFlag("FLAG_SYS_B_DASH") &&
            _world.EffectiveCell(_world.CurrentMap, _from.X, _from.Y) is { } current &&
            TerrainRules.AllowsRunning002(current.Behavior, _world.Elevation);
        var result = _world.Move(direction, surfing ? WorldTravelMode002.Surfing : WorldTravelMode002.Walking);
        _outcome = result == WorldMovementResult.BlockedByBoundary ? _world.LastMovementBlockReason.ToString() : result.ToString();
        if (result == WorldMovementResult.BlockedByBoundary)
        {
            _phase = "Blocked";
            _remaining = _duration = TurnTicks;
            _signals.Add(new(_tick, _step, "Blocked", _world.CurrentMap, _world.Position.X, _world.Position.Y, _outcome));
            int nx = _world.Position.X + (direction == Facing.Left ? -1 : direction == Facing.Right ? 1 : 0), ny = _world.Position.Y + (direction == Facing.Up ? -1 : direction == Facing.Down ? 1 : 0);
            foreach (var warp in Catalogue.Find(_world.CurrentMap)!.Warps.Where(w => w.X == nx && w.Y == ny))
                _signals.Add(new(_tick, _step, "WarpRecognized", _world.CurrentMap, nx, ny, $"{warp.DestinationMap}:{warp.DestinationWarpId}; interior lifecycle NOT_RUN"));
            return true;
        }
        _to = _world.Position;
        _step++;
        _phase = result switch
        {
            WorldMovementResult.Warped => "Transition",
            WorldMovementResult.JumpedLedge => "LedgeJump",
            _ => "Walking"
        };
        if (surfing && !IsSurfing002)
        {
            _phase = "SurfDismount";
            _world.SaveMusic("MUS_DUMMY");
            Events?.Sounds?.Music("surf-dismount-" + _step, _world.DefaultMusic, "BGM_FADE_TO_DEFAULT");
        }
        _remaining = _duration = _phase == "SurfDismount" ? SourceSurfRules002.JumpTicks :
            result == WorldMovementResult.JumpedLedge ? LedgeJumpTicks : surfing ? SourceSurfRules002.StepTicks : running ? RunTicks002 : WalkTicks;
        if (_followerPersonality.HasValue)
            StartFollowerStep();
        if (result == WorldMovementResult.JumpedLedge)
            Events?.Sounds?.Play("ledge-" + _step, "SE_LEDGE");
        _signals.Add(new(_tick, _step, "StepStarted", _to.Map, _to.X, _to.Y, _outcome));
        if (result == WorldMovementResult.Warped)
            EnterMap();
        return true;
    }
    public TraversalSnapshot Tick(Facing? held, bool runHeld = false)
    {
        _tick++;
        ReleaseSettledAmbientOrigins();
        if (_followerPersonality.HasValue && FollowerMember is null)
            SetFollower(null);
        if (EvolutionOwnsInput105)
            return Snapshot;
        if (Events?.TrainerBattles is { Phase: TrainerCampaignPhase098.Evolving105, Evolutions105: { } evolution })
        {
            if (!QueueEvolution105(evolution, Events.CompleteTrainerEvolution105, fromBattle: true))
                Events.CompleteTrainerEvolution105();
            return Snapshot;
        }
        if (_wildNeutral && held is null)
            _wildNeutral = false;
        if (WildOwnsInput)
            return Snapshot;
        bool scriptedOwner = Events?.IsActive == true;
        if (Truck?.Snapshot is { InputLocked: true } truck)
        {
            Truck.Tick();
            int phase = Truck.Snapshot.Phase;
            if (phase != truck.Phase)
            {
                string? cue = phase switch
                {
                    1 => "SE_TRUCK_MOVE",
                    3 => "SE_TRUCK_STOP",
                    5 => "SE_TRUCK_UNLOAD",
                    6 => "SE_TRUCK_DOOR",
                    _ => null
                };
                if (cue is not null)
                    Events?.Sounds?.Play("opening-truck", cue);
            }
            return Snapshot;
        }
        Events?.Tick(_tick, held);
        _lifecycle?.Tick();
        if (AdvanceSurf002())
            return Snapshot;
        TickBerryTime002();
        TickBerryVisuals002();
        if (IsCampaign && !RecoveryOwnsInput && Events is { IsActive: true, TrainerBattles.Phase: TrainerCampaignPhase098.Lost })
        {
            try
            {
                ReturnFromTrainerLoss098(Events.Snapshot.ExecutionId!);
            }
            catch (NotSupportedException ex) { WildFailure = ex.Message; }
        }
        AdvanceWhiteout();
        if (_warpNeutral && held is null)
            _warpNeutral = false;
        if (_warpTicks > 0)
        {
            AdvanceWarp();
            return Snapshot;
        }
        if (scriptedOwner && _remaining == 0)
        {
            _from = _to = _world.Position;
            return Snapshot;
        }
        if (RecoveryOwnsInput)
            return Snapshot;
        AdvanceAmbientActors();
        if (_remaining == 0 && TryTrainerSight002())
            return Snapshot;
        if (_remaining == 0 && held.HasValue)
            TryCommand(held.Value, runHeld);
        if (_remaining > 0 && --_remaining == 0)
        {
            if (_phase is "Walking" or "Transition" or "LedgeJump" or "SurfMount" or "SurfDismount")
            {
                _completed++;
                if (_followerPersonality.HasValue)
                    FinishFollowerStep();
                RecordTelevisionStep002();
                _signals.Add(new(_tick, _step, "PositionEntered", _to.Map, _to.X, _to.Y, "Completed logical step"));
                if (_phase == "Transition")
                    _signals.Add(new(_tick, _step, "MapTransitioned", _to.Map, _to.X, _to.Y, "Imported edge connection; once per completed step"));
                foreach (var e in Catalogue.Find(_to.Map)!.CoordEvents.Where(e => e.X == _to.X && e.Y == _to.Y && (e.Elevation == 0 || e.Elevation == _world.Elevation) && _world.GetVar(e.Variable) == e.Value))
                    _signals.Add(new(_tick, _step, "CoordTriggerRecognized", _to.Map, _to.X, _to.Y, $"{e.Index}:{e.Script}; {e.Variable}={e.Value}; executor NOT_RUN"));
            }
            bool entered = _phase is "Walking" or "Transition" or "LedgeJump" or "SurfMount" or "SurfDismount";
            bool surfTransfer = _phase is "SurfMount" or "SurfDismount";
            if (_phase == "SurfMount")
            {
                _signals.Add(new(_tick, _step, "SurfFieldEffectCompleted", _world.CurrentMap, _world.Position.X, _world.Position.Y, _surfAction002!.Owner));
                _surfAction002 = null;
            }
            _phase = "Idle";
            _from = _to = _world.Position;
            _checkpoints.Add(Snapshot);
            if (entered)
            {
                if (TryTrainerSight002())
                    return Snapshot;
                Events?.PositionEntered(_step);
                // La fuente prueba primero el evento por coordenadas; un candidato bloqueado no permite saltarlo con un warp.
                bool coordinateCandidate = Catalogue.Find(_world.CurrentMap)!.CoordEvents.Any(e => e.X == _world.Position.X && e.Y == _world.Position.Y
                    && (e.Elevation == 0 || e.Elevation == _world.Elevation) && _world.GetVar(e.Variable) == e.Value);
                var cell = Catalogue.Find(_world.CurrentMap)!.Cell(_world.Position.X, _world.Position.Y)!;
                if (_warpResources is not null && !coordinateCandidate && cell.Behavior is 0x60 or 0x61 or 0x69
                    && WorldWarpResolver.Find(Catalogue.Find(_world.CurrentMap)!, _world.Position.X, _world.Position.Y, _world.Elevation) >= 0)
                {
                    _warpRollback = _fromBeforeStep;
                    BeginWarp();
                }
                if (AdvanceRepelOnCompletedStep002(coordinateCandidate))
                    return Snapshot;
                // Surf uses held field-effect movement for its shore jumps.
                if (!surfTransfer)
                    TryWildOnCompletedStep(coordinateCandidate);
            }
        }
        return Snapshot;
    }
    private bool FieldInputBlocked() => EvolutionOwnsInput105 || SurfOwnsInput002 || RecoveryOwnsInput || WildOwnsInput || _wildNeutral || _remaining > 0 ||
        _warpTicks > 0 || _warpNeutral || _lifecycle?.Snapshot.InputLocked == true || Truck?.Snapshot.InputLocked == true ||
        Events?.Menus001?.IsOpen == true;
    private bool TryTrainerSight002() => IsCampaign && !FieldInputBlocked() && Events?.TryTrainerSight002(IsAmbientActorWalking) == true;
    public EventCommandResult Interact()
    {
        if (TryTrainerSight002())
            return new(true, "TrainerSight");
        bool blocked = FieldInputBlocked();
        var result = Events?.Interact(blocked, IsAmbientActorWalking) ?? new(false, "NarrativeDisabledRegressionProfile");
        if (!blocked && (Events is null || result.Reason == "NoEventInFront") && TryReactWithFollower())
            return new(true, "FollowerReacted");
        return result;
    }
    public EventCommandResult UseRegisteredKeyItem002() => TryTrainerSight002() ? new(true, "TrainerSight")
        : Events?.UseRegisteredKeyItem002(FieldInputBlocked()) ?? new(false, "NarrativeDisabledRegressionProfile");
    private bool HasCoordinateCandidate() => Catalogue.Find(_world.CurrentMap)!.CoordEvents.Any(e => e.X == _world.Position.X && e.Y == _world.Position.Y
        && (e.Elevation == 0 || e.Elevation == _world.Elevation) && _world.GetVar(e.Variable) == e.Value);
    private void WarpSignal(string kind, string detail) => _signals.Add(new(_tick, _step, kind, _world.CurrentMap, _world.Position.X, _world.Position.Y, detail));
    private void BeginWarp()
    {
        if (_warpTicks > 0 || Events?.IsActive == true)
            return;
        var resolution = _world.ResolveWarp();
        if (resolution.BlockedByProgression)
            return;
        ClearFollowerTrail();
        _pendingWarp = resolution.Warp;
        _warpSequence++;
        _warpPhase = "Preparing";
        _warpResult = resolution.Reason;
        _warpTicks = 6;
        if (resolution.Accepted && AnimatedWarpDoor102(_world.Position) is { } definition)
        {
            _warpDoorOwner = "warp-door-" + _warpSequence;
            Events!.Doors!.Start(_warpDoorOwner, _world.Position.X, _world.Position.Y, true);
            Events.Sounds?.Play(_warpDoorOwner, definition.Sound);
            _warpPhase = "OpeningDoor";
            _warpTicks = 20;
            WarpSignal("DoorOpening", _warpDoorOwner);
        }
        else if (resolution.Accepted)
            Events?.Sounds?.Play("warp-" + _warpSequence, "SE_EXIT");
        WarpSignal("WarpPreparing", resolution.Reason);
    }
    private bool CanAnimateWarpDoor(MapPosition p)
        => AnimatedWarpDoor102(p) is not null;
    private SourceDoorDefinition? AnimatedWarpDoor102(MapPosition p)
    {
        var map = Catalogue.Find(p.Map);
        var cell = map?.Cell(p.X, p.Y);
        return Events?.Doors is not null && _doors is not null && cell?.Behavior == 0x69
            ? _doors.Definitions.SingleOrDefault(d => d.MetatileId == cell.MetatileId && map!.OriginalLayoutJson.Contains(d.Tileset, StringComparison.Ordinal))
            : null;
    }
    private void AdvanceWarp()
    {
        if (_warpPhase is "OpeningDoor" or "ClosingDoor")
        {
            Events!.Doors!.AdvanceClock(_warpDoorOwner!, _tick);
            if (--_warpTicks > 0)
                return;
            if (_warpPhase == "OpeningDoor")
            {
                _warpPhase = "Preparing";
                _warpTicks = 6;
                return;
            }
        }
        else
            if (--_warpTicks > 0)
                return;
        if (_warpPhase == "Preparing")
        {
            string reason = _warpResult;
            bool ready = false;
            try
            {
                if (_pendingWarp is { } warp)
                {
                    _lifecycle?.ValidateEntry(warp.DestinationMap);
                    var resources = _warpResources!(Catalogue.Find(warp.DestinationMap)!);
                    if (resources.Ready)
                    {
                        var target = Catalogue.Find(warp.DestinationMap)!;
                        NativeObjectRegistry.ValidateDefinitions(target.Objects.Select(o => new SourceObjectEvent(target.Id, o.LocalId, o.GraphicsId, o.X, o.Y, Facing.Down, o.MovementType, ScriptFor(o), "", "", o.Flag)));
                    }
                    reason = resources.Reason;
                    ready = resources.Ready && _world.TryCommitWarp(warp, out reason);
                }
            }
            catch (Exception ex) { reason = "ResourceLoadFailed:" + ex.GetType().Name + ":" + ex.Message; }
            if (ready)
            {
                if (_warpDoorOwner is { } oldDoor)
                {
                    Events?.Doors?.ClearExecution(oldDoor);
                    _warpDoorOwner = null;
                }
                _world.SetPlayerHidden(false);
                EnterMap();
                _from = _to = _world.Position;
                _warpResult = "Committed";
                _warpPhase = "Revealing";
                WarpSignal("WarpCommitted", System.Text.Json.JsonSerializer.Serialize(_pendingWarp));
                if ((_scriptWarpOwner is null || _pendingWarp!.SpawnPolicy == "OriginalScriptDoorForcedStepDown") && CanAnimateWarpDoor(_pendingWarp!.WarpPosition))
                {
                    var door = _pendingWarp.WarpPosition;
                    _warpDoorOwner = "warp-door-" + _warpSequence;
                    Events!.Doors!.Start(_warpDoorOwner, door.X, door.Y, false);
                    _warpPhase = "RevealingDoor";
                }
            }
            else
            {
                _world.SetPosition(_warpRollback.Map, _warpRollback.X, _warpRollback.Y);
                _from = _to = _world.Position;
                _warpResult = reason;
                _warpPhase = "Recovering";
                WarpSignal("WarpRejected", reason);
            }
            _warpTicks = 6;
        }
        else
        {
            if (_warpPhase == "RevealingDoor")
            {
                _warpPhase = "ClosingDoor";
                _warpTicks = 20;
                WarpSignal("DoorClosing", _warpDoorOwner!);
                return;
            }
            if (_warpDoorOwner is { } doorOwner)
            {
                Events?.Doors?.ClearExecution(doorOwner);
                _warpDoorOwner = null;
            }
            // La entrada retenida no puede producir otra transición ni consumir el paso dos veces.
            _warpPhase = "Idle";
            _warpNeutral = true;
            _phase = "Idle";
            if (_scriptWarpOwner is { } owner)
            {
                if (_warpResult == "Committed")
                    _scriptWarpCompleted = owner;
                else
                    _scriptWarpFailure = _warpResult;
                _scriptWarpOwner = null;
            }
            WarpSignal("WarpControlReleased", _warpResult);
            _checkpoints.Add(Snapshot);
        }
    }
    public void Request(string execution, string destination, ushort x, ushort y, bool silent)
    {
        if (_warpTicks > 0 || _scriptWarpOwner is not null || _scriptWarpCompleted is not null || _scriptWarpFailure is not null)
            throw new InvalidOperationException("Warp request already owned.");
        if (Events?.Snapshot.ExecutionId != execution || !Events.IsActive || Events.MovementPoses.Any(p => p.ElapsedTicks < p.DurationTicks))
            throw new InvalidOperationException("Stale or moving event warp owner.");
        var resolution = WorldWarpResolver.ResolveScripted(Catalogue, _world.Position, destination, x, y, allowDoorExit: !silent);
        if (!resolution.Accepted)
            throw new InvalidOperationException(resolution.Reason);
        ClearFollowerTrail();
        _scriptWarpOwner = execution;
        _pendingWarp = resolution.Warp;
        _warpRollback = _world.Position;
        _warpSequence++;
        _warpPhase = "Preparing";
        _warpResult = resolution.Reason;
        _warpTicks = 6;
        WarpSignal("ScriptWarpRequested", $"{execution}; silent={silent}; {destination}({x},{y})");
    }
    public bool Complete(string execution)
    {
        if (_scriptWarpFailure is { } failure)
        {
            _scriptWarpFailure = null;
            throw new InvalidOperationException("Script warp rejected: " + failure);
        }
        if (_scriptWarpCompleted == execution)
        {
            _scriptWarpCompleted = null;
            return true;
        }
        if (_scriptWarpOwner == execution)
            return false;
        throw new InvalidOperationException("No matching warp continuation.");
    }
    public void Cancel(string execution)
    {
        if (_scriptWarpOwner == execution)
        {
            _scriptWarpOwner = null;
            _warpTicks = 0;
            _pendingWarp = null;
            _warpPhase = "Idle";
        }
        if (_scriptWarpCompleted == execution)
            _scriptWarpCompleted = null;
        _scriptWarpFailure = null;
    }
    internal static string ScriptFor(WorldObject source)
    {
        if (source.AuthoredScript is { } authored)
            return authored;
        using var json = System.Text.Json.JsonDocument.Parse(source.RawJson);
        return json.RootElement.GetProperty("script").GetString()!;
    }
}
