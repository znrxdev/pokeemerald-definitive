namespace Emerald.World;

/// <summary>State that is shared by production-style map movement and event scripts.
/// The identifiers and warp coordinates in this catalog are copied from the Expansion
/// map JSON files; this type intentionally does not serialize saves.</summary>
public sealed partial class WorldState
{
    public bool IsFreshNewGame
    {
        get; private set;
    }
    public void MarkFreshNewGame() => IsFreshNewGame = true;
    public int? BerryTimeOriginMinutes
    {
        get; private set;
    }
    public void InitializeBerryTimeOrigin(int minutes)
    {
        if (minutes is < 0 or >= 1440)
            throw new ArgumentOutOfRangeException(nameof(minutes));
        BerryTimeOriginMinutes = minutes;
    }
    private readonly Dictionary<string, string> _textVariables = new(StringComparer.Ordinal);
    public void SetTextVariable(string key, string value)
    {
        if (key is not ("STR_VAR_1" or "STR_VAR_2" or "STR_VAR_3"))
            throw new NotSupportedException("Unsupported source text buffer.");
        _textVariables[key] = value;
    }
    public IReadOnlyDictionary<string, string> TextVariables => new Dictionary<string, string>(_textVariables, StringComparer.Ordinal) { { "PLAYER", PlayerName }, { "KUN", "" }, { "REGION", "HOENN" }, { "RIVAL", SourceSceneRules.Text(GetVar("VAR_PLAYER_GENDER") == 0 ? "May" : "Brendan") } };
    public string? SavedMusic
    {
        get; private set;
    }
    public void SaveMusic(string id)
    {
        if (!id.StartsWith("MUS_", StringComparison.Ordinal))
            throw new InvalidDataException("Unresolved music ID.");
        SavedMusic = id == "MUS_DUMMY" ? null : id;
    }
    public string MapDefaultMusic
    {
        get
        {
            var map = Maps.Find(CurrentMap)!;
            if (map.AuthoredPackageId is not null || map.AdaptedByPackage is not null)
                return map.AuthoredMusic ?? "MUS_DUMMY";
            using var h = System.Text.Json.JsonDocument.Parse(map.OriginalHeaderJson);
            return h.RootElement.GetProperty("music").GetString()!;
        }
    }
    public string DefaultMusic => SavedMusic ?? MapDefaultMusic;
    private readonly Dictionary<MapPosition, SourceMetatileChange> _sourceMetatiles = [];
    public IReadOnlyList<SourceMetatileChange> MetatileChanges => _sourceMetatiles.Values.ToArray();
    public void ResetMapMetatiles(string map)
    {
        foreach (var key in _sourceMetatiles.Keys.Where(k => k.Map == map).ToArray())
            _sourceMetatiles.Remove(key);
    }
    public void ApplySourceMetatile(ushort x, ushort y, int id, bool collision)
    {
        if (Maps.Find(CurrentMap) is not { } map || map.Cell(x, y) is null || map.Metatiles?.ContainsKey(id) != true)
            throw new InvalidDataException("Unimported source metatile change.");
        var key = new MapPosition(CurrentMap, x, y);
        _sourceMetatiles[key] = new(key, id, collision);
    }
    public int AuthoredCellVariantIndex(string map, int x, int y) =>
        Maps.Find(map)?.CellVariants?.TryGetValue((x, y), out var variants) == true ? MatchingVariant(variants) : -1;

    private int MatchingVariant(WorldCellVariant[] variants) =>
        Array.FindIndex(variants, variant => HasFlag(variant.Flag) == variant.WhenSet);

    public WorldCell? EffectiveCell(string map, int x, int y)
    {
        var field = Maps.Find(map);
        var cell = field?.Cell(x, y);
        if (cell is null)
            return null;
        if (field!.CellVariants?.TryGetValue((x, y), out var variants) == true && MatchingVariant(variants) is >= 0 and var variant)
        {
            int collision = variants[variant].Blocked ? 1 : 0;
            return cell with { Collision = (byte)collision, Raw = (ushort)((cell.Raw & ~0x0C00) | (collision << 10)) };
        }
        if (!_sourceMetatiles.TryGetValue(new(map, (ushort)x, (ushort)y), out var change))
            return cell;
        var meta = Maps.Find(map)!.Metatiles![change.MetatileId];
        return cell with
        {
            MetatileId = change.MetatileId,
            Collision = (byte)(change.Collision ? 1 : 0),
            Behavior = meta.Behavior,
            RawAttributes = meta.RawAttributes
        };
    }
    private readonly Dictionary<string, int> _vars = new(StringComparer.Ordinal);
    private readonly HashSet<string> _flags = new(StringComparer.Ordinal);
    private readonly record struct DynamicObjectPose(MapPosition Position, MapPosition? StepOrigin);
    private readonly Dictionary<string, DynamicObjectPose> _dynamicObjects = new(StringComparer.Ordinal);
    private readonly HashSet<string> _hiddenDynamicObjects = new(StringComparer.Ordinal);
    // Session-scoped reward markers prevent an interrupted trainer script
    // from paying the same source reward twice in a new executor.
    private readonly HashSet<string> _committedRewardTransactions = new(StringComparer.Ordinal);
    private readonly HashSet<string> _committedItemTransactions = new(StringComparer.Ordinal);
    // Source-scoped handoff ledger. It records an item consumed by a named
    // event before completion so a fresh executor can resume without restoring
    // the item or bypassing an unrelated prerequisite.
    private readonly HashSet<string> _consumedItemTransactions = new(StringComparer.Ordinal);
    private readonly HashSet<string> _consumedSourceTriggers = new(StringComparer.Ordinal);
    private readonly HashSet<string> _removedSourceObjects = new(StringComparer.Ordinal);
    private readonly Dictionary<(ushort X, ushort Y), (string Name, bool Collision)> _metatileOverrides = [];
    private bool _sourceObjectsActive = true;
    public IWorldMapData Maps
    {
        get;
    }
    public byte Elevation
    {
        get; private set;
    }
    private readonly Dictionary<string, string> _sourceGraphics = new(StringComparer.Ordinal);
    public IReadOnlyDictionary<string, string> SourceGraphics => _sourceGraphics;
    public string ResolveSourceGraphics(string graphicsId)
    {
        const string dynamicPrefix = "OBJ_EVENT_GFX_VAR_";
        return graphicsId.StartsWith(dynamicPrefix, StringComparison.Ordinal)
            ? _sourceGraphics.GetValueOrDefault("VAR_OBJ_GFX_ID_" + graphicsId[dynamicPrefix.Length..]) ?? graphicsId
            : graphicsId;
    }
    public void SetSourceGraphics(string variable, int value, string symbol)
    {
        if (!variable.StartsWith("VAR_OBJ_GFX_ID_", StringComparison.Ordinal) || !symbol.StartsWith("OBJ_EVENT_GFX_", StringComparison.Ordinal) || value < 0)
            throw new InvalidDataException("Invalid source graphics variable.");
        SetVar(variable, value);
        _sourceGraphics[variable] = symbol;
    }
    public MapPosition? DynamicWarp
    {
        get; private set;
    }
    public string? Respawn
    {
        get; private set;
    }
    public void SetRespawn(string id)
    {
        if (!id.StartsWith("HEAL_LOCATION_", StringComparison.Ordinal))
            throw new InvalidDataException("Invalid source respawn.");
        Respawn = id;
    }
    public void SetDynamicWarp(string map, ushort x, ushort y)
    {
        if (Maps.Find(map)?.Cell(x, y) is not { } cell || cell.Collision != 0)
            throw new InvalidDataException("Invalid source dynamic destination.");
        DynamicWarp = new(map, x, y);
    }
    public bool EnableInteriorWarps
    {
        get; set;
    }
    public bool EnableHistoricalRoute101Gate
    {
        get; set;
    }
    private int _warpCount;

    public bool IsPlayerHidden
    {
        get; private set;
    }
    /// <summary>Save-facing player identity. These values are deliberately kept
    /// in the shared world graph so a reload cannot silently reset the avatar.</summary>
    public string PlayerName { get; private set; } = "PLAYER";
    public int PlayerGender
    {
        get; private set;
    }

    public string CurrentMap
    {
        get; private set;
    }
    public MapPosition Position
    {
        get; private set;
    }
    public Facing Facing
    {
        get; private set;
    }
    public IReadOnlyDictionary<string, int> Vars => _vars;
    public IReadOnlySet<string> Flags => _flags;
    public IReadOnlyList<DynamicObjectSnapshot> DynamicObjects => _dynamicObjects
        .OrderBy(pair => pair.Key, StringComparer.Ordinal)
        .Select(pair => new DynamicObjectSnapshot(pair.Key, pair.Value.Position.Map, pair.Value.Position.X,
            pair.Value.Position.Y, !_hiddenDynamicObjects.Contains(pair.Key)))
        .ToArray();
    public IReadOnlyList<string> RemovedSourceObjects => _removedSourceObjects.OrderBy(x => x, StringComparer.Ordinal).ToArray();
    public IReadOnlyList<string> ConsumedSourceTriggers => _consumedSourceTriggers.OrderBy(x => x, StringComparer.Ordinal).ToArray();
    public IReadOnlyList<MetatileOverrideSnapshot> MetatileOverrides => _metatileOverrides
        .OrderBy(pair => pair.Key.X).ThenBy(pair => pair.Key.Y)
        .Select(pair => new MetatileOverrideSnapshot(pair.Key.X, pair.Key.Y, pair.Value.Name, pair.Value.Collision)).ToArray();
    public WarpTransition? LastWarp
    {
        get; private set;
    }
    public int WarpCount => _warpCount;
    public WorldMovementBlockReason LastMovementBlockReason
    {
        get; private set;
    }

    public WorldState(string map, ushort x, ushort y, Facing facing = Facing.Down, IWorldMapData? maps = null)
    {
        Maps = maps ?? WorldMapCatalogue.Empty;
        CurrentMap = map;
        Position = new MapPosition(map, x, y);
        Facing = facing;
        Elevation = Maps.Find(map)?.Cell(x, y)?.Elevation ?? 0;
    }

    public int GetVar(string name) => _vars.TryGetValue(name, out var value) ? value : 0;
    public void SetVar(string name, int value) => _vars[name] = value;
    public bool HasFlag(string name) => _flags.Contains(name);
    public void SetFlag(string name) => _flags.Add(name);
    public void ClearFlag(string name) => _flags.Remove(name);
    public bool HasCommittedReward(string key) => _committedRewardTransactions.Contains(key);
    public bool TryCommitReward(string key) =>
        !string.IsNullOrWhiteSpace(key) && _committedRewardTransactions.Add(key);
    public bool HasCommittedItem(string key) => _committedItemTransactions.Contains(key);
    public bool TryCommitItem(string key) =>
        !string.IsNullOrWhiteSpace(key) && _committedItemTransactions.Add(key);
    public bool HasConsumedItem(string key) => _consumedItemTransactions.Contains(key);
    public bool TryCommitConsumedItem(string key) =>
        !string.IsNullOrWhiteSpace(key) && _consumedItemTransactions.Add(key);
    public bool HasConsumedSourceTrigger(string key) => _consumedSourceTriggers.Contains(key);
    public bool TryCommitSourceTrigger(string key) =>
        !string.IsNullOrWhiteSpace(key) && _consumedSourceTriggers.Add(key);
    public bool HasRemovedSourceObject(string localId) => _removedSourceObjects.Contains($"{CurrentMap}:{localId}");
    public bool HasRemovedSourceObject(string map, string localId) => _removedSourceObjects.Contains($"{map}:{localId}");
    public bool IsSourceObjectVisible(string localId) => !HasRemovedSourceObject(localId);
    public bool IsSourceObjectVisible(string map, string localId) => !HasRemovedSourceObject(map, localId);
    public void SetMetatileOverride(ushort x, ushort y, string name, bool collision)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("A metatile name is required.", nameof(name));
        _metatileOverrides[(x, y)] = (name, collision);
    }
    public bool TryGetMetatileOverride(ushort x, ushort y, out string name, out bool collision)
    {
        if (_metatileOverrides.TryGetValue((x, y), out var value))
        {
            name = value.Name;
            collision = value.Collision;
            return true;
        }
        name = string.Empty;
        collision = false;
        return false;
    }
    public bool CanInteractWithSourceObject(string map, string localId)
        => CurrentMap == map && IsSourceObjectVisible(map, localId);
    public void RemoveSourceObject(string localId)
    {
        if (!string.IsNullOrWhiteSpace(localId))
            _removedSourceObjects.Add($"{CurrentMap}:{localId}");
    }
    public void RestoreRemovedSourceObject(string qualifiedLocalId)
    {
        if (string.IsNullOrWhiteSpace(qualifiedLocalId) || !qualifiedLocalId.Contains(':', StringComparison.Ordinal))
            throw new ArgumentException("A map-qualified source object identity is required.", nameof(qualifiedLocalId));
        _removedSourceObjects.Add(qualifiedLocalId);
    }
    public void SetPosition(string map, ushort x, ushort y)
    {
        CurrentMap = map;
        Position = new MapPosition(map, x, y);
        Elevation = Maps.Find(map)?.Cell(x, y)?.Elevation ?? 0;
    }

    public void SetPlayerIdentity(string name, int gender)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 12)
            throw new ArgumentException("Player name must contain 1-12 characters.", nameof(name));
        if (gender is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(gender));
        PlayerName = name;
        PlayerGender = gender;
        SetVar("VAR_PLAYER_GENDER", gender);
    }

    public void Face(Facing direction)
    {
        if (!Enum.IsDefined(direction))
            throw new ArgumentOutOfRangeException(nameof(direction));
        Facing = direction;
    }
    public void SetPlayerHidden(bool hidden) => IsPlayerHidden = hidden;
    public void SetDynamicObjectPosition(string localId, string map, ushort x, ushort y)
    {
        _dynamicObjects[localId] = new(new(map, x, y), null);
        _hiddenDynamicObjects.Remove(localId);
    }

    public void SetDynamicObjectStepOrigin(string localId, MapPosition? origin)
    {
        if (_dynamicObjects.TryGetValue(localId, out var pose) && pose.StepOrigin != origin)
            _dynamicObjects[localId] = pose with
            {
                StepOrigin = origin
            };
    }
    public void RestoreDynamicObject(string localId, string map, ushort x, ushort y, bool visible)
    {
        SetDynamicObjectPosition(localId, map, x, y);
        if (!visible)
            HideDynamicObject(localId);
    }
    public bool AddDynamicObject(string localId)
        => _dynamicObjects.ContainsKey(localId) && _hiddenDynamicObjects.Remove(localId);
    public void HideDynamicObject(string localId)
    {
        if (_dynamicObjects.ContainsKey(localId))
            _hiddenDynamicObjects.Add(localId);
    }
    public bool IsDynamicObjectVisible(string map, string localId)
        => _dynamicObjects.TryGetValue(localId, out var pose) && pose.Position.Map == map && !_hiddenDynamicObjects.Contains(localId);
    public void RemoveDynamicObject(string localId)
    {
        _dynamicObjects.Remove(localId);
        _hiddenDynamicObjects.Remove(localId);
    }
    public void SetSourceObjectsActive(bool active) => _sourceObjectsActive = active;
    /// <summary>Source-backed opt-in collision state for the Mauville Gym red-beam
    /// metatiles. The production maps remain unchanged; CE-169 uses this generic
    /// state to prove that a closed beam rejects movement and an open beam permits it.</summary>
    public void SetMauvilleGymBarrierCollision(bool active)
    {
        if (active)
            throw new NotSupportedException("Mauville is not imported in 049.");
    }

    public WorldMovementResult Move(Facing direction) => Move(direction, WorldTravelMode.Walking);
    public WorldMovementResult Move(Facing direction, WorldTravelMode mode)
    {
        LastMovementBlockReason = WorldMovementBlockReason.None;
        if (!Enum.IsDefined(direction))
            return Block(WorldMovementBlockReason.InvalidCommand);
        var source = Maps.Find(CurrentMap);
        if (source is null || EffectiveCell(CurrentMap, Position.X, Position.Y) is not { } origin)
            return Block(WorldMovementBlockReason.UnsupportedMetadata);
        bool sideHop = mode == WorldTravelMode.AcroSideHop;
        if (sideHop && (!BikeTravelRules.IsPerpendicular(Facing, direction) || !BikeTravelRules.AllowsMap(source)))
            return Block(WorldMovementBlockReason.UnsupportedMode);
        if (!sideHop)
            Facing = direction;
        int x = Position.X + (direction == Facing.Left ? -1 : direction == Facing.Right ? 1 : 0);
        int y = Position.Y + (direction == Facing.Up ? -1 : direction == Facing.Down ? 1 : 0);
        var target = source;
        bool connected = x < 0 || y < 0 || x >= source.Width || y >= source.Height;
        if (connected)
        {
            if (sideHop)
                return Block(WorldMovementBlockReason.Boundary);
            var connection = source.Connections.SingleOrDefault(c => c.Direction == direction);
            if (connection is null)
                return Block(WorldMovementBlockReason.Boundary);
            if (EnableHistoricalRoute101Gate && CurrentMap == "MAP_ROUTE101" && GetVar("VAR_ROUTE101_STATE") == 2)
                return Block(WorldMovementBlockReason.StoryGate);
            target = Maps.Find(connection.DestinationMap);
            if (target is null)
                return Block(WorldMovementBlockReason.UnsupportedDestination);
            if (WorldConnectionCoordinates.Resolve(Maps, source.Id, x, y) is not { } projected)
                return Block(WorldMovementBlockReason.Boundary);
            x = projected.X;
            y = projected.Y;
        }
        if (EffectiveCell(target.Id, x, y) is not { } destination)
            return Block(WorldMovementBlockReason.Boundary);
        bool jumping = !sideHop && (mode == WorldTravelMode.Walking || BikeTravelRules.IsCycling(mode)) &&
            !connected && TerrainRules.IsLedge(destination.Behavior, direction);
        if (jumping)
        {
            x += x - Position.X;
            y += y - Position.Y;
            if (EffectiveCell(target.Id, x, y) is not { } landing)
                return Block(WorldMovementBlockReason.Boundary);
            destination = landing;
        }
        // La puerta animada es sólida para andar, pero admite la entrada norte original.
        // Native arrow warps are tested after entering their tile, when the
        // nonzero destination elevation has become the actor's effective one.
        // This preflight must use that same prospective level; terrain still
        // rejects a real layer mismatch before anything can be committed.
        byte enteredElevation = destination.Elevation is 0 or 15 || origin.Elevation == 15 ? Elevation : destination.Elevation;
        bool targetWarp = WorldWarpResolver.Find(target, x, y, enteredElevation) >= 0;
        if (sideHop && target.Warps.Any(warp => warp.X == x && warp.Y == y))
            return Block(WorldMovementBlockReason.UnsupportedDestination);
        bool supportedWarp = EnableInteriorWarps && targetWarp && WorldWarpResolver.IsSupported(destination.Behavior);
        if (supportedWarp && destination.Behavior == 0x69 && direction != Facing.Up)
            return Block(WorldMovementBlockReason.Directional);
        var checkedOrigin = EnableInteriorWarps && WorldWarpResolver.IsSupported(origin.Behavior)
            && WorldWarpResolver.Find(source, origin.X, origin.Y, Elevation) >= 0 ? origin with
            {
                Behavior = 0
            } : origin;
        var checkedDestination = supportedWarp ? destination with
        {
            Behavior = 0,
            Collision = destination.Behavior == 0x69 ? (byte)0 : destination.Collision
        } : destination;
        var destinationMode = BikeTravelRules.IsCycling(mode) && connected && !BikeTravelRules.AllowsMap(target)
            ? WorldTravelMode.Walking : mode;
        var reason = SourceSurfRules.Check(checkedOrigin, checkedDestination, direction, Elevation, destinationMode);
        if (reason != WorldMovementBlockReason.None)
            return Block(reason);
        // Warps are discovered but unsupported destinations must never teleport or mutate narrative state.
        if (!supportedWarp && target.Warps.Any(w => w.X == x && w.Y == y))
            return Block(WorldMovementBlockReason.UnsupportedDestination);
        if (IsWalkOccupied(target, x, y, Elevation))
            return Block(WorldMovementBlockReason.Object);
        var previous = Position;
        CurrentMap = target.Id;
        Position = new MapPosition(target.Id, (ushort)x, (ushort)y);
        // PlayerGetElevation reads previousElevation. Source object movement
        // preserves it on ELEVATION_TRANSITION(0) and under bridges(15).
        if (origin.Elevation != 15 && destination.Elevation is not (0 or 15))
            Elevation = destination.Elevation;
        if (!connected)
            return sideHop ? WorldMovementResult.AcroSideHop : jumping ? WorldMovementResult.JumpedLedge : WorldMovementResult.Moved;
        LastWarp = new WarpTransition(previous.Map, previous.X, previous.Y, target.Id, -1, (ushort)x, (ushort)y);
        _warpCount++;
        return WorldMovementResult.Warped;
    }

    private WorldMovementResult Block(WorldMovementBlockReason reason)
    {
        LastMovementBlockReason = reason;
        return WorldMovementResult.BlockedByBoundary;
    }

    internal bool IsWalkOccupied(WorldMap target, int x, int y, byte elevation) =>
        IsDynamicObjectBlocked(target.Id, (ushort)x, (ushort)y) ||
        ((_sourceObjectsActive || target.Id != CurrentMap) && target.Objects.Any(o =>
            o.X == x && o.Y == y && IsSourceObjectVisible(target.Id, o.LocalId) &&
            (o.AuthoredVisibility is { } condition
                ? HasFlag(condition.Flag) == condition.Value
                : o.Flag == "0" || !HasFlag(o.Flag)) &&
            TerrainRules.ElevationsMeet(elevation, o.Elevation)));

    internal bool IsDynamicObjectBlocked(string map, ushort x, ushort y)
    {
        var target = new MapPosition(map, x, y);
        return _dynamicObjects.Any(pair => (pair.Value.Position == target || pair.Value.StepOrigin == target)
            && !_hiddenDynamicObjects.Contains(pair.Key));
    }

    public bool IsDynamicObjectStepOriginReserved(MapPosition target)
        => _dynamicObjects.Any(pair => pair.Value.StepOrigin == target && !_hiddenDynamicObjects.Contains(pair.Key));

    public bool CanMoveObject(string map, int x, int y, int nx, int ny, Facing direction)
    {
        if (EffectiveCell(map, x, y) is not { } source || EffectiveCell(map, nx, ny) is not { } dest)
            return false;
        if (EnableInteriorWarps && WorldWarpResolver.IsSupported(source.Behavior) && WorldWarpResolver.Find(Maps.Find(map)!, x, y, source.Elevation) >= 0)
            source = source with
            {
                Behavior = 0
            };
        return TerrainRules.Check(source, dest, direction, source.Elevation) == WorldMovementBlockReason.None;
    }

    public WarpResolution ResolveWarp() => WorldWarpResolver.Resolve(Maps, Position, Elevation, Facing, DynamicWarp, GetVar);

    public bool TryCommitWarp(ResolvedWorldWarp warp, out string reason)
    {
        var resolved = warp.SpawnPolicy is "OriginalScriptCoordinates" or "OriginalScriptDoorForcedStepDown"
            ? WorldWarpResolver.ResolveScripted(Maps, Position, warp.DestinationMap, warp.WarpPosition.X,
                warp.WarpPosition.Y, allowDoorExit: warp.SpawnPolicy == "OriginalScriptDoorForcedStepDown")
            : ResolveWarp();
        if (resolved.Warp != warp)
        {
            reason = "StaleOrInvalidWarp";
            return false;
        }
        var target = Maps.Find(warp.DestinationMap)!;
        var arrival = warp.ArrivalPosition;
        if (IsDynamicObjectBlocked(target.Id, arrival.X, arrival.Y) || target.Objects.Any(o =>
            o.X == arrival.X && o.Y == arrival.Y && IsSourceObjectVisible(target.Id, o.LocalId)
            && (o.Flag == "0" || !HasFlag(o.Flag)) && TerrainRules.ElevationsMeet(warp.Elevation, o.Elevation)))
        {
            reason = "ArrivalObjectBlocked";
            return false;
        }
        // El destino se confirma de una vez, tras validar datos, recursos y ocupantes.
        LastWarp = new(Position.Map, Position.X, Position.Y, target.Id, warp.DestinationWarpId, arrival.X, arrival.Y);
        SetPosition(target.Id, arrival.X, arrival.Y);
        Facing = warp.Facing;
        _warpCount++;
        reason = "Committed";
        return true;
    }

    public WorldStateSnapshot Snapshot() => new(CurrentMap, Position, Facing,
        new Dictionary<string, int>(_vars, StringComparer.Ordinal),
        new HashSet<string>(_flags, StringComparer.Ordinal), LastWarp, _warpCount);
}

