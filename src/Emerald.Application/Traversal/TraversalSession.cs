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
    private readonly WorldState _world;
    private readonly NativeObjectRegistry _objects = new();
    private long _tick;

    private readonly List<TraversalSignal> _signals = [];
    private readonly List<TraversalSnapshot> _checkpoints = [];
    public TraversalSnapshot Snapshot => new(_tick, _world.CurrentMap, _world.Position.X, _world.Position.Y,
        _world.Facing, _world.Elevation, _movementPhase.ToString(), _remaining, _step, _completed,
        _world.WarpCount, _outcome, _from, _to, _duration);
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
    public int AuthoredCellVariantIndex(string map, int x, int y) => _world.AuthoredCellVariantIndex(map, x, y);

    public Emerald.World.WorldStateSnapshot WorldSnapshot => _world.Snapshot();
    public string PlayerName => _world.PlayerName;
    public string SourceMapMusic => IsSurfing || SurfOwnsInput ? "MUS_SURF" : _world.DefaultMusic;
    public int PlayerGender => _world.PlayerGender;
    public bool IsPlayerHidden => _world.IsPlayerHidden;
    public MapPosition? DynamicWarp => _world.DynamicWarp;
    public string? Respawn => _world.Respawn;
    public IReadOnlyDictionary<string, string> SourceGraphics => _world.SourceGraphics;
    public string ResolveSourceGraphics(string graphicsId) => _world.ResolveSourceGraphics(graphicsId);
    public string? SourceLocationName()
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
    public string SaveLocationName(string mapId)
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
            ? FieldRegionMapSession.NameOf(id) : null;
    }
    public IReadOnlyList<SourceMetatileChange> MetatileChanges => _world.MetatileChanges;
    public WorldCell? EffectiveCell(int x, int y) => _world.EffectiveCell(_world.CurrentMap, x, y);
    public MapLifecycleSnapshot? Lifecycle => _lifecycle?.Snapshot;
    public TruckSequence? Truck
    {
        get; private set;
    }
    private readonly IReadOnlyList<SourceMapScriptDefinition>? _mapScripts;
    private GameOptions? _options;
    public GameOptions EffectiveOptions => _options ?? new();
    public void ApplyFieldOptions(GameOptions options)
    {
        options.Validate();
        if (SaveBlockedReason is not null)
            throw new InvalidOperationException("Options require a settled campaign boundary.");
        Events?.ApplyFieldOptions(options);
        _options = options;
    }
    private MapLifecycleSession? _lifecycle;
    public IReadOnlyList<ActorSnapshot> Actors => Array.AsReadOnly(_objects.ActiveObjects.Select(o => new ActorSnapshot(o.Definition.Map, o.Definition.LocalId, o.X, o.Y, o.Facing, o.IsInvisible)).ToArray());
    public TraversalSession(WorldMapCatalogue catalogue, string map = "MAP_LITTLEROOT_TOWN", ushort x = 10, ushort y = 10, Facing facing = Facing.Down, IReadOnlyDictionary<string, int>? diagnosticVariables = null, EventContentCatalog? eventContent = null, Func<WorldMap, WarpResourceStatus>? warpResources = null, InteriorStartupState? startup = null, ApplicationGameState? gameState = null, TrainerCampaignConfiguration? trainers = null, NewGameInitialization? newGame = null, IReadOnlyList<SourceMapScriptDefinition>? mapScripts = null, SourceDoorCatalog? doors = null, GameOptions? options = null, bool deferLifecycle = false, WorldClock? clockState = null)
    {
        _mapScripts = mapScripts;
        mapScripts = MapLifecycleSession.Bind(catalogue, mapScripts);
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
            Events = new(_world, _objects, eventContent, GameState, _persistentTrainers, doors,
                eventContent.SceneServicesEnabled ? this : null, options, clockState, this);
        Events?.BindDailyTime(() => ProcessBerryTime(fromFieldEvent: true));
        Events?.BindBerryVisuals(IsBerrySparkling, MarkBerryPicked);
        Events?.BindSurf(StartSurf, () => SourceSurfEligibility.Inspect(_world, Party));
        if (Events?.Menus is { } fieldMenu)
        {
            Events.CastOldRod = TryCastOldRod;
            Events.CanUseBike = CanUseBike;
            Events.ToggleBike = TryToggleBike;
            fieldMenu.FlashRequest = TryFlash;
            fieldMenu.CutRequest = user => !FieldInputBlocked() && Events.TryFieldMove(user, Emerald.Content.FieldMove.Cut, IsAmbientActorWalking);
            fieldMenu.RockSmashRequest = user => !FieldInputBlocked() && Events.TryFieldMove(user, Emerald.Content.FieldMove.RockSmash, IsAmbientActorWalking);
        }
        if (mapScripts is not null)
        {
            _lifecycle = new(_world, Events ?? throw new InvalidOperationException("Callbacks require event content."), mapScripts, eventContent?.SceneServicesEnabled == true);
            if (!deferLifecycle)
                _lifecycle.EnterMap();
        }
        _checkpoints.Add(Snapshot);
    }
    private SourceObjectEvent[] ObjectDefinitions(WorldMap map) => map.Objects.Select(o => new SourceObjectEvent(map.Id, o.LocalId, o.GraphicsId, o.X, o.Y,
        o.AuthoredFacing ?? SourceNpcFacing.InitialFacing(o.MovementType,
            o.MovementType.EndsWith("_UP", StringComparison.Ordinal) ? Facing.Up : o.MovementType.EndsWith("_LEFT", StringComparison.Ordinal) ? Facing.Left : o.MovementType.EndsWith("_RIGHT", StringComparison.Ordinal) ? Facing.Right : Facing.Down),
        o.MovementType, ScriptFor(o), "", map.AuthoredPackageId is { } package
            ? $"forge://{package}/{map.Id}/actors/{o.LocalId}" : $"data/maps/{map.Name}/map.json",
        o.Flag, o.MovementRangeX, o.MovementRangeY)
    {
        IsAuthored = map.AuthoredPackageId is not null,
        AuthoredVisibility = o.AuthoredVisibility
    }).ToArray();
    private void EnterMap(bool restoreStable = false, bool preserveSourceMovement = false)
    {
        // Connected walks and native packages without source scripts also leave the current map.
        if (_objects.CurrentMap is { } previous && previous != _world.CurrentMap)
        {
            _world.ClearMapVisitFlags();
            if (Catalogue.Find(_world.CurrentMap)?.Lighting is not { AllowFlash: true })
                _world.ClearFlag(FlashFlag);
        }
        // LoadMap/LoadMapFromCameraTransition clear savedMusic before running
        // MAP_SCRIPT_ON_TRANSITION. A restored stable save keeps its explicit
        // value; merely refreshing an actor pose never changes music state.
        if (!restoreStable && _persistentContent?.SceneServicesEnabled == true)
            _world.SaveMusic("MUS_DUMMY");
        if (!preserveSourceMovement)
        {
            if (!restoreStable && _persistentContent?.SceneServicesEnabled == true)
                _world.ClearTemporaryFieldEventData();
            _world.ResetTransientActorFlags();
        }
        ResetWildOnMapEntry();
        _ambientWalks.Clear();
        _ambientFacingInView.Clear();
        _ambientEntry = _tick;
        _authoredAmbientTick = 0;
        _world.ResetMapMetatiles(_world.CurrentMap);
        var map = Catalogue.Find(_world.CurrentMap)!;
        ReconcileBikeMount(resetSpeed: _movementPhase != MovementPhase.Transition);
        var definitions = ObjectDefinitions(map);
        if (preserveSourceMovement)
            _objects.EnterConnectedMap(map.Id, _world, definitions, Events!.ReferencedMovementActors);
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
            ProcessBerryTime();
        _lifecycle?.EnterMap();
    }

    public TraversalSnapshot Tick(Facing? held, bool runHeld = false)
    {
        _tick++;
        UpdateAcroTrick(held, runHeld, FishingOwnsInput || EvolutionOwnsInput || SurfOwnsInput || RecoveryOwnsInput || WildOwnsInput ||
            _warpTicks > 0 || _warpNeutral || Events is { IsActive: true } or { RequiresNeutralInput: true } || Events?.Menus?.IsOpen == true);
        if (_remaining == 0)
        {
            ReconcileBikeMount();
            if (Events?.IsActive == true || Events?.Menus?.IsOpen == true || FieldInputBlocked())
                ResetBikeMomentum();
        }
        ReleaseSettledAmbientOrigins();
        if (_followerPersonality.HasValue && FollowerMember is null)
            SetFollower(null);
        if (EvolutionOwnsInput)
            return Snapshot;
        if (Events?.TrainerBattles is { Phase: TrainerCampaignPhase.Evolving, Evolutions: { } evolution })
        {
            if (!QueueEvolution(evolution, Events.CompleteTrainerEvolution, fromBattle: true))
                Events.CompleteTrainerEvolution();
            return Snapshot;
        }
        if (_wildNeutral && held is null)
            _wildNeutral = false;
        if (FishingOwnsInput)
        {
            TickFishing();
            return Snapshot;
        }
        if (WildOwnsInput || _wildNeutral && _authoredWildBattle is not null)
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
        if (AdvanceSurf())
            return Snapshot;
        TickBerryTime();
        TickBerryVisuals();
        if (IsCampaign && !RecoveryOwnsInput && Events is { IsActive: true, TrainerBattles.Phase: TrainerCampaignPhase.Lost })
        {
            try
            {
                ReturnFromTrainerLoss(Events.Snapshot.ExecutionId!);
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
        if (_remaining == 0 && !FieldInputBlocked() && TryBeginFloorDrop(held, runHeld))
            return Snapshot;
        if (_remaining == 0 && TryTrainerSight())
            return Snapshot;
        if (_remaining == 0 && (TryHatchEgg() || TryDeliverIncomingCall()))
            return Snapshot;
        if (_remaining == 0 && !FieldInputBlocked() && Events is not ({ IsActive: true } or { RequiresNeutralInput: true }) &&
            AcroTurnInput(held, runHeld) is { } direction)
            TryCommand(direction, runHeld);
        else if (_remaining == 0 && !FieldInputBlocked() && Events?.IsActive != true && Events?.RequiresNeutralInput != true)
            TryBrakeBike();
        if (_remaining > 0)
        {
            _remaining--;
            if (_movementPhase == MovementPhase.AcroTurnJump && _remaining == _duration / 2)
                _world.Face(TerrainRules.Opposite(_world.Facing));
            if (_remaining == 0)
                FinishMovementPhase(held, runHeld);
        }
        return Snapshot;
    }

    private bool FieldInputBlocked() => FishingOwnsInput || EvolutionOwnsInput || SurfOwnsInput || RecoveryOwnsInput || WildOwnsInput || _wildNeutral || _remaining > 0 ||
        _warpTicks > 0 || _warpNeutral || _lifecycle?.Snapshot.InputLocked == true || Truck?.Snapshot.InputLocked == true ||
        Events?.Menus?.IsOpen == true;
    private bool TryTrainerSight() => IsCampaign && FloorDropAt(_world.Position) is null && !FieldInputBlocked() && Events?.TryTrainerSight(IsAmbientActorWalking) == true;
    private const string FlashFlag = "FLAG_SYS_USE_FLASH";

    public int? FieldLightRadius
    {
        get
        {
            var map = Catalogue.Find(_world.CurrentMap)!;
            if (map.Lighting is not { } light || light.AllowFlash && _world.HasFlag(FlashFlag) ||
                light.ClearOnBadge is int badge && _world.HasFlag($"FLAG_BADGE0{badge}_GET"))
                return null;
            int radius = light.Radius + light.PixelsPerVictory * map.LightingTrainerFlags.Count(_world.HasFlag);
            return radius >= 144 ? null : radius;
        }
    }

    private bool TryFlash(Emerald.Core.PartyPokemon member)
    {
        if (FieldInputBlocked() || Events?.IsActive == true || !_world.HasFlag("FLAG_BADGE02_GET") ||
            Catalogue.Find(_world.CurrentMap)?.Lighting is not { AllowFlash: true } || FieldLightRadius is null ||
            member.Origin005?.IsEgg == true || !Party.Slots.Contains(member) ||
            !member.Moves.Any(move => move.MoveId == (int)Emerald.Battle.MoveId.Flash)) return false;
        _world.SetFlag(FlashFlag);
        return true;
    }

    public EventCommandResult Interact()
    {
        if (TryTrainerSight())
            return new(true, "TrainerSight");
        bool blocked = FieldInputBlocked() || FloorDropAt(_world.Position) is not null;
        if (!blocked && Events?.IsActive != true && _warpResources is not null &&
            Catalogue.Find(_world.CurrentMap)?.SecondaryAccesses.FirstOrDefault(access =>
                access.X == _world.Position.X && access.Y == _world.Position.Y && access.Facing == _world.Facing) is { } side)
            return BeginSecondaryAccess(side.Destination);
        var result = Events?.Interact(blocked, IsAmbientActorWalking) ?? new(false, "NarrativeDisabledRegressionProfile");
        if (!blocked && (Events is null || result.Reason == "NoEventInFront") && TryReactWithFollower())
            return new(true, "FollowerReacted");
        return result;
    }
    public EventCommandResult UseRegisteredKeyItem() => TryTrainerSight() ? new(true, "TrainerSight")
        : Events?.UseRegisteredKeyItem(FieldInputBlocked() || FloorDropAt(_world.Position) is not null) ?? new(false, "NarrativeDisabledRegressionProfile");

    internal static string ScriptFor(WorldObject source)
    {
        if (source.AuthoredScript is { } authored)
            return authored;
        using var json = System.Text.Json.JsonDocument.Parse(source.RawJson);
        return json.RootElement.GetProperty("script").GetString()!;
    }
}
