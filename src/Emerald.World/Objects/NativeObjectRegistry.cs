namespace Emerald.World;

public sealed partial class NativeObjectRegistry
{
    private readonly Dictionary<string, SourceObjectEvent> _definitions = new(StringComparer.Ordinal);
    private readonly Dictionary<string, NativeNpcState> _active = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (ushort X, ushort Y)> _permanentPositions = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _movementTypes = new(StringComparer.Ordinal);
    private readonly HashSet<string> _persistedRemoved = new(StringComparer.Ordinal);
    private readonly HashSet<string> _explicitlyAdded = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (string Execution, bool Visible)> _sceneVisibility = new(StringComparer.Ordinal);
    private readonly Dictionary<(string Execution, string Actor), SceneActorPlacement> _scenePlacements = [];
    public string? CurrentMap { get; private set; }
    public IReadOnlyCollection<NativeNpcState> ActiveObjects => _active.Values;
    public IReadOnlyCollection<SourceObjectEvent> RegisteredDefinitions => _definitions.Values;
    public MapPosition? LastRemovedObjectPosition { get; private set; }
    public IReadOnlyList<string> LastRestoreDiagnostics { get; private set; } = [];


    public void EnterMap(string map, WorldState world, IEnumerable<SourceObjectEvent> definitions, bool restorePersisted = false)
    {
        ExitMap(world);
        ValidateDefinitions(definitions);
        foreach (var definition in definitions.Where(d => d.Map == map))
        {
            var key = $"{definition.Map}:{definition.LocalId}";
            if (!_definitions.TryAdd(key, definition))
                throw new InvalidOperationException($"Duplicate source object identity {key}.");
        }
        CurrentMap = map;
        // Registry-owned occupancy replaces the fallback catalog occupancy so
        // hidden objects can be removed without changing the source map.
        world.SetSourceObjectsActive(false);
        if (restorePersisted) RestorePersistedState(world);
        RefreshVisibility(world);
    }

    /// <summary>Rehydrates only source identities known for the active map.
    /// Persisted positions/visibility are applied before normal source
    /// visibility evaluation; unknown entries are reported and ignored.</summary>
    public IReadOnlyList<string> RestorePersistedState(WorldState world)
    {
        var diagnostics = new List<string>();
        foreach (var snapshot in world.DynamicObjects.Where(x => x.Map == CurrentMap))
        {
            var localId = snapshot.LocalId.StartsWith(CurrentMap + ":", StringComparison.Ordinal)
                ? snapshot.LocalId[(CurrentMap!.Length + 1)..] : snapshot.LocalId;
            var key = $"{CurrentMap}:{localId}";
            if (!_definitions.ContainsKey(key)) { diagnostics.Add($"ignored-unknown:{snapshot.LocalId}"); continue; }
            if (world.HasRemovedSourceObject(CurrentMap!, localId)) { diagnostics.Add($"ignored-removed:{snapshot.LocalId}"); continue; }
            var state = new NativeNpcState(_definitions[key]);
            state.SetPosition(snapshot.X, snapshot.Y);
            if (_movementTypes.TryGetValue(key, out var restoredMovementType)) state.SetMovementType(restoredMovementType);
            _active[key] = state;
            world.SetDynamicObjectPosition(snapshot.LocalId, snapshot.Map, snapshot.X, snapshot.Y);
            if (!snapshot.Visible) world.HideDynamicObject(snapshot.LocalId);
            diagnostics.Add($"restored:{snapshot.LocalId}:{snapshot.X},{snapshot.Y}:{snapshot.Visible}");
        }
        foreach (var removed in world.RemovedSourceObjects.Where(x => x.StartsWith(CurrentMap + ":", StringComparison.Ordinal)))
        {
            _persistedRemoved.Add(removed);
            var localId = removed[(CurrentMap!.Length + 1)..];
            var key = $"{CurrentMap}:{localId}";
            if (_active.Remove(key)) world.RemoveDynamicObject(key);
            diagnostics.Add($"removed:{removed}");
        }
        LastRestoreDiagnostics = diagnostics;
        return diagnostics;
    }

    public SourceObjectVisibility GetVisibility(string localId, WorldState world)
    {
        var definition = _definitions.Values.FirstOrDefault(d => d.LocalId == localId);
        if (string.IsNullOrEmpty(definition.LocalId))
            throw new KeyNotFoundException($"Unknown source object {localId}.");
        return SourceObjectVisibilityPolicy.EvaluateVisibility(definition, world);
    }

    public IReadOnlyList<string> RefreshVisibility(WorldState world)
    {
        var changes = new List<string>();
        foreach (var pair in _definitions.ToArray())
        {
            var visible = _sceneVisibility.TryGetValue(pair.Key, out var scene)
                ? new SourceObjectVisibility(SourceObjectVisibilityKind.RequiredFlag, scene.Visible, true, "Authored scene visibility")
                : OrdinaryVisibility(pair.Key, pair.Value, world);
            var active = _active.ContainsKey(pair.Key);
            if (visible.IsVisible && visible.IsSupported && !active)
            {
                Activate(world, pair.Key, pair.Value);
                changes.Add($"{pair.Key}:hidden->visible");
            }
            else if ((!visible.IsVisible || !visible.IsSupported) && active)
            {
                _active.Remove(pair.Key);
                world.RemoveDynamicObject(pair.Key);
                changes.Add($"{pair.Key}:visible->hidden ({visible.Reason})");
            }
        }
        return changes;
    }

    private SourceObjectVisibility OrdinaryVisibility(string key, SourceObjectEvent actor, WorldState world)
    {
        if (_explicitlyAdded.Contains(key))
            return new(SourceObjectVisibilityKind.AlwaysVisible, true, true, "Explicit source addobject until removal or map exit");
        if (_persistedRemoved.Contains(key))
            return new(SourceObjectVisibilityKind.RequiredFlag, false, true, "persisted source object removal");
        return SourceObjectVisibilityPolicy.EvaluateVisibility(actor, world);
    }

    internal bool IsVisibleAfterScene(WorldState world, string localId)
    {
        string key = $"{world.CurrentMap}:{localId}";
        return _definitions.TryGetValue(key, out var actor) &&
            OrdinaryVisibility(key, actor, world) is { IsVisible: true, IsSupported: true };
    }

    public static void ValidateDefinitions(IEnumerable<SourceObjectEvent> definitions)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var definition in definitions)
        {
            var key = $"{definition.Map}:{definition.LocalId}";
            if (!seen.Add(key)) throw new InvalidOperationException($"Duplicate source object identity {key}.");
        }
    }

    public void ExitMap(WorldState world)
    {
        _retainedConnected.Clear();
        _explicitlyAdded.Clear();
        _sceneVisibility.Clear();
        _scenePlacements.Clear();
        foreach (var key in _active.Keys.ToArray()) world.RemoveDynamicObject(key);
        _active.Clear();
        _definitions.Clear();
        // LoadObjEventTemplatesFromHeader replaces the current map's saved
        // templates at a map load. A stable save restores its own template
        // through RestorePersistentState; these edits do not belong to every
        // future visit to the old map.
        _permanentPositions.Clear();
        _movementTypes.Clear();
        _persistedRemoved.Clear();
        world.SetSourceObjectsActive(false);
        CurrentMap = null;
    }

    public NativeNpcState? Find(string localId)
        => _active.Values.FirstOrDefault(state => state.Definition.LocalId == localId);

    internal void StageScenePlacement(WorldState world, string execution, string localId, SceneActorPlacement placement)
    {
        if (CurrentMap != world.CurrentMap || !_definitions.ContainsKey($"{world.CurrentMap}:{localId}"))
            throw new InvalidOperationException($"Unknown scene actor '{localId}'.");
        _scenePlacements[(execution, localId)] = placement;
    }

    internal SceneActorPlacement? GetScenePlacement(string execution, string localId)
        => _scenePlacements.TryGetValue((execution, localId), out var placement) ? placement : null;

    internal void SetSceneVisibility(WorldState world, string execution, string localId, bool visible,
        MapPosition? placement = null, bool occupiesMap = true)
    {
        string key = $"{world.CurrentMap}:{localId}";
        if (CurrentMap != world.CurrentMap || !_definitions.TryGetValue(key, out var actor))
            throw new InvalidOperationException($"Unknown scene actor '{localId}'.");
        bool activating = visible && !_active.ContainsKey(key);
        if (activating && occupiesMap)
            EnsureSceneSpawnFree(world, actor, placement ?? DefaultPosition(key, actor));
        _sceneVisibility[key] = (execution, visible);
        if (activating)
            Activate(world, key, actor, placement, occupiesMap);
        if (visible)
            _scenePlacements.Remove((execution, localId));
        RefreshVisibility(world);
    }

    internal MapPosition SceneHomePosition(string map, string localId)
    {
        string key = $"{map}:{localId}";
        return DefaultPosition(key, _definitions[key]);
    }

    private MapPosition DefaultPosition(string key, SourceObjectEvent actor)
        => _permanentPositions.TryGetValue(key, out var permanent)
            ? new(actor.Map, permanent.X, permanent.Y)
            : new(actor.Map, actor.X, actor.Y);

    private void Activate(WorldState world, string key, SourceObjectEvent actor, MapPosition? placement = null, bool occupiesMap = true)
    {
        var at = placement ?? DefaultPosition(key, actor);
        var state = new NativeNpcState(actor);
        state.SetPosition(at.X, at.Y);
        if (_movementTypes.TryGetValue(key, out var movementType)) state.SetMovementType(movementType);
        _active.Add(key, state);
        if (occupiesMap)
            world.SetDynamicObjectPosition(key, actor.Map, state.X, state.Y);
    }

    internal void ValidateAuthoredVisibilityChange(WorldState world, string flag, bool value)
    {
        foreach (var (key, actor) in _definitions)
            if (actor.AuthoredVisibility is { } condition && condition.Flag == flag && condition.Value == value &&
                !_active.ContainsKey(key))
                EnsureSceneSpawnFree(world, actor, DefaultPosition(key, actor));
    }

    private void EnsureSceneSpawnFree(WorldState world, SourceObjectEvent actor, MapPosition at)
    {
        if (world.Position == at || world.IsDynamicObjectBlocked(at.Map, at.X, at.Y))
            throw new InvalidOperationException($"The spawn for scene actor '{actor.LocalId}' is occupied.");
    }

    internal bool BlocksSceneDestination(WorldState world, string mover, MapFramePoint at)
    {
        foreach (var (key, scene) in _sceneVisibility)
        {
            var actor = _definitions[key];
            if (!scene.Visible && actor.LocalId != mover && actor.Map == at.Map && actor.X == at.X && actor.Y == at.Y &&
                SourceObjectVisibilityPolicy.EvaluateVisibility(actor, world).IsVisible)
                return true;
        }
        return false;
    }

    internal void ReleaseSceneVisibility(WorldState world, string execution)
    {
        foreach (var key in _scenePlacements.Keys.Where(key => key.Execution == execution).ToArray())
            _scenePlacements.Remove(key);
        int count = 0;
        foreach (var key in _sceneVisibility.Where(pair => pair.Value.Execution == execution).Select(pair => pair.Key).ToArray())
            if (_sceneVisibility.Remove(key)) count++;
        if (count > 0) RefreshVisibility(world);
    }

    public bool AddObject(WorldState world, string localId)
    {
        if (string.IsNullOrWhiteSpace(localId) || CurrentMap != world.CurrentMap) return false;
        var key = $"{CurrentMap}:{localId}";
        if(!_definitions.ContainsKey(key))return false;
        _explicitlyAdded.Add(key);
        if (_active.ContainsKey(key)) return true;
        if (!_definitions.TryGetValue(key, out var definition)) return false;
        var state = new NativeNpcState(definition);
        if (_permanentPositions.TryGetValue(key, out var permanent)) state.SetPosition(permanent.X, permanent.Y);
        if (_movementTypes.TryGetValue(key, out var movementType)) state.SetMovementType(movementType);
        _active.Add(key, state);
        world.SetDynamicObjectPosition(key, definition.Map, state.X, state.Y);
        return true;
    }

    public bool RemoveObject(WorldState world, string localId)
    {
        if (string.IsNullOrWhiteSpace(localId) || CurrentMap != world.CurrentMap) return false;
        var key = $"{CurrentMap}:{localId}";
        if (!_active.TryGetValue(key, out var removed)) return false;
        _explicitlyAdded.Remove(key);
        if(removed.Definition.VisibilityFlag is { Length: > 0 } flag && flag!="0")world.SetFlag(flag); // RemoveObjectEventByLocalIdAndMap sets the template hide flag.
        LastRemovedObjectPosition = removed.Position;
        _active.Remove(key);
        world.RemoveDynamicObject(key);
        return true;
    }

    public bool SetObjectPosition(WorldState world, string localId, ushort x, ushort y) =>
        SetObjectPosition(world, localId, x, y, occupiesMap: true);

    internal bool SetObjectPosition(WorldState world, string localId, ushort x, ushort y, bool occupiesMap)
    {
        if(CurrentMap!=world.CurrentMap||world.Maps.Find(CurrentMap)?.Cell(x,y) is null)return false;
        if(localId=="PLAYER"){world.SetPosition(CurrentMap,x,y);return true;}
        var key=$"{CurrentMap}:{localId}";
        if(!_active.TryGetValue(key,out var active))return false;
        active.SetPosition(x, y);
        if (occupiesMap)
            world.SetDynamicObjectPosition(key, CurrentMap, x, y);
        else
            world.RemoveDynamicObject(key);
        return true;
    }
    public bool SetObjectPermanentPosition(WorldState world, string localId, ushort x, ushort y)
    {
        if (string.IsNullOrWhiteSpace(localId) || CurrentMap != world.CurrentMap) return false;
        var key = $"{CurrentMap}:{localId}";
        if (!_definitions.ContainsKey(key)) return false;
        _permanentPositions[key] = (x, y);
        if (_active.TryGetValue(key, out var active))
        {
            active.SetPosition(x, y);
            world.SetDynamicObjectPosition(key, CurrentMap, x, y);
        }
        return true;
    }

    /// <summary>Applies the source setobjectmovementtype command to the active
    /// object. Unsupported movement tables fail closed; FACE_* types also
    /// update the object's facing just like the production object template.</summary>
    public bool SetObjectMovementType(WorldState world, string localId, string movementType)
    {
        if (string.IsNullOrWhiteSpace(localId) || CurrentMap != world.CurrentMap || string.IsNullOrWhiteSpace(movementType)) return false;
        var key = $"{CurrentMap}:{localId}";
        if (!_definitions.ContainsKey(key) || !NativeNpcState.IsSupportedMovementType(movementType)) return false;
        _movementTypes[key] = movementType;
        if (_active.TryGetValue(key, out var active)) active.SetMovementType(movementType);
        return true;
    }

    /// <summary>Returns whether an active source object already owns a tile.
    /// Movement arbitration uses this before committing a second object's
    /// destination, preserving the production world's single-occupancy rule.</summary>
    public bool IsOccupied(string map, ushort x, ushort y, string? exceptLocalId = null)
        => _active.Values.Any(state => state.Definition.Map == map &&
            state.Definition.LocalId != exceptLocalId && state.X == x && state.Y == y);
}

/// <summary>A map actor's logical pose and movement progress.</summary>
