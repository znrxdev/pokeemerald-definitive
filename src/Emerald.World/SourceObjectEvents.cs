namespace Emerald.World;
public readonly record struct SourceObjectEvent(
    string Map, string LocalId, string GraphicsId, ushort X, ushort Y,
    Facing Facing, string MovementType, string ScriptSymbol, string MessageId,
    string SourcePath, string VisibilityFlag, byte MovementRangeX = 0, byte MovementRangeY = 0,
    string? SourceItem = null)
{
    public bool IsAuthored { get; init; }
    public SourceActorVisibility? AuthoredVisibility { get; init; }
}

public sealed record SourceActorVisibility(string Flag, bool Value);
public enum SourceObjectVisibilityKind : byte { AlwaysVisible, RequiredFlag, Unsupported }
public readonly record struct SourceObjectVisibility(SourceObjectVisibilityKind Kind, bool IsVisible, bool IsSupported, string Reason);
public static class SourceObjectVisibilityPolicy
{
    public static SourceObjectVisibility EvaluateVisibility(SourceObjectEvent definition, WorldState world)
    {
        if (definition.AuthoredVisibility is { } authored)
            return new(SourceObjectVisibilityKind.RequiredFlag, world.HasFlag(authored.Flag) == authored.Value, true,
                $"Authored visibility requires {authored.Flag} = {authored.Value}.");
        // Owner-approved edition choice: keep the rival's decorative ball after
        // the meeting. The native scene still owns its flags and progression;
        // the player's bedroom and collectible item balls retain their rules.
        bool rivalBedroom = world.PlayerGender == 0
            ? definition.Map == "MAP_LITTLEROOT_TOWN_MAYS_HOUSE_2F"
            : definition.Map == "MAP_LITTLEROOT_TOWN_BRENDANS_HOUSE_2F";
        if (rivalBedroom && definition.ScriptSymbol.EndsWith("_EventScript_RivalsPokeBall", StringComparison.Ordinal)
            && definition.VisibilityFlag.EndsWith("_2F_POKE_BALL", StringComparison.Ordinal)
            && world.GetVar("VAR_LITTLEROOT_RIVAL_STATE") >= 3)
            return new(SourceObjectVisibilityKind.AlwaysVisible, true, true, "edition: rival's decorative ball remains after meeting");
        if (string.IsNullOrWhiteSpace(definition.VisibilityFlag) || definition.VisibilityFlag == "0")
            return new(SourceObjectVisibilityKind.AlwaysVisible, true, true, "source flag 0");
        if (definition.VisibilityFlag.StartsWith("FLAG_", StringComparison.Ordinal))
            // Expansion's object-event loader uses !FlagGet(template->flagId):
            // an object is present while its hide/collected flag is clear and
            // is removed after the flag is set.  This polarity is source
            // semantics, not a test convention.
            return new(SourceObjectVisibilityKind.RequiredFlag, !world.HasFlag(definition.VisibilityFlag), true,
                $"visible while {definition.VisibilityFlag} is clear");
        return new(SourceObjectVisibilityKind.Unsupported, false, false,
            $"unsupported visibility predicate '{definition.VisibilityFlag}'");
    }

}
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
        _retainedConnected002.Clear();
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
public sealed partial class NativeNpcState
{
    private static readonly Facing[] WanderCycle = [Facing.Right, Facing.Left, Facing.Down, Facing.Up];
    private int _cycleIndex;
    public SourceObjectEvent Definition { get; }
    public string MovementType { get; private set; }
    public ushort X { get; private set; }
    public ushort Y { get; private set; }
    public Facing Facing { get; private set; }
    public bool MovementLocked { get; private set; }
    public bool IsInvisible {get;private set;}
    public void SetInvisible(bool invisible)=>IsInvisible=invisible;
    public int AcceptedMoves { get; private set; }
    public NativeNpcState(SourceObjectEvent definition)
    {
        Definition = definition;
        MovementType = definition.MovementType;
        X = definition.X; Y = definition.Y; Facing = definition.Facing;
    }
    public void SetMovementLocked(bool locked)
    {
        // Clearing held movement resets the source sprite callback; freezeall
        // instead pauses it at the Application event-owner boundary.
        if (MovementLocked && !locked) ResetFacingCallback002();
        MovementLocked = locked;
    }
    public void SetFacing(Facing direction) => Facing = direction;
    // MovementAction_FaceOriginalDirection indexes the current movement type,
    // including setobjectmovementtype changes made by a map/event callback.
    public Facing OriginalFacing => Definition.IsAuthored && MovementType == Definition.MovementType ? Definition.Facing : MovementType switch
    {
        "MOVEMENT_TYPE_FACE_UP" => Facing.Up,
        "MOVEMENT_TYPE_FACE_DOWN" or "MOVEMENT_TYPE_LOOK_AROUND" or "MOVEMENT_TYPE_WANDER_AROUND" => Facing.Down,
        "MOVEMENT_TYPE_FACE_LEFT" => Facing.Left,
        "MOVEMENT_TYPE_FACE_RIGHT" => Facing.Right,
        _ => SourceNpcFacing002.InitialFacing(MovementType, Definition.Facing)
    };
    public void SetPosition(ushort x, ushort y) { X = x; Y = y; }
    public void SetMovementType(string movementType)
    {
        if (!IsSupportedMovementType(movementType)) throw new ArgumentException($"Unsupported movement type '{movementType}'.", nameof(movementType));
        MovementType = movementType;
        ResetFacingCallback002();
        Facing = movementType switch
        {
            "MOVEMENT_TYPE_FACE_UP" => Facing.Up,
            "MOVEMENT_TYPE_FACE_DOWN" => Facing.Down,
            "MOVEMENT_TYPE_FACE_LEFT" => Facing.Left,
            "MOVEMENT_TYPE_FACE_RIGHT" => Facing.Right,
            _ => SourceNpcFacing002.InitialFacing(movementType, Facing)
        };
    }
    public static bool IsSupportedMovementType(string movementType)
        => movementType is "MOVEMENT_TYPE_FACE_UP" or "MOVEMENT_TYPE_FACE_DOWN" or "MOVEMENT_TYPE_FACE_LEFT" or "MOVEMENT_TYPE_FACE_RIGHT"
            or "MOVEMENT_TYPE_WANDER_AROUND" or "MOVEMENT_TYPE_LOOK_AROUND" or "MOVEMENT_TYPE_INVISIBLE"
            || SourceNpcFacing002.HasFacingCallback(movementType) || SourceNpcFacing002.IsWander(movementType)
            || SourceNpcFacing002.IsWalkSequence(movementType);
    public bool TryMove(WorldState world, Facing direction)
    {
        if (MovementLocked || world.CurrentMap != Definition.Map) return false;
        var nx = direction == Facing.Left ? X - 1 : direction == Facing.Right ? X + 1 : X;
        var ny = direction == Facing.Up ? Y - 1 : direction == Facing.Down ? Y + 1 : Y;
        if (!world.CanMoveObject(Definition.Map, X, Y, nx, ny, direction)) return false;
        Facing = direction;
        X = (ushort)nx; Y = (ushort)ny;
        world.SetDynamicObjectPosition($"{Definition.Map}:{Definition.LocalId}", Definition.Map, X, Y);
        return true;
    }
    public bool Tick(WorldState world, MapPosition? playerFrom = null, ushort? ambientDirection = null)
    {
        if (MovementLocked || !SourceNpcFacing002.IsWander(MovementType) &&
            MovementType != "MOVEMENT_TYPE_LOOK_AROUND" && !SourceNpcFacing002.IsWalkSequence(MovementType)) return false;
        Facing direction = AmbientDirection(ambientDirection);
        Facing = direction;
        if(MovementType=="MOVEMENT_TYPE_LOOK_AROUND")return false;
        var nx = direction == Emerald.World.Facing.Left ? X - 1 : direction == Emerald.World.Facing.Right ? X + 1 : X;
        var ny = direction == Emerald.World.Facing.Up ? Y - 1 : direction == Emerald.World.Facing.Down ? Y + 1 : Y;
        var minX = Definition.X - Definition.MovementRangeX;
        var maxX = Definition.X + Definition.MovementRangeX;
        var minY = Definition.Y - Definition.MovementRangeY;
        var maxY = Definition.Y + Definition.MovementRangeY;
        if (nx < minX || nx > maxX || ny < minY || ny > maxY || nx < 0 || ny < 0 ||
            (nx, ny) == (world.Position.X, world.Position.Y) ||
            (playerFrom is {} from && (nx, ny) == (from.X, from.Y)) ||
            world.IsDynamicObjectBlocked(Definition.Map,(ushort)nx,(ushort)ny) ||
            !TryMove(world,direction)) return false;
        AcceptedMoves++;
        return true;
    }

    private Facing AmbientDirection(ushort? draw)
    {
        if (SourceNpcFacing002.IsWalkSequence(MovementType))
        {
            bool rightFirst = MovementType == "MOVEMENT_TYPE_WALK_SEQUENCE_DOWN_RIGHT_UP_LEFT";
            if (_cycleIndex == 3 && X == Definition.X && Y == Definition.Y) _cycleIndex = 0;
            if (_cycleIndex == 0 && Y >= Definition.Y + Definition.MovementRangeY) _cycleIndex = 1;
            int corner = Definition.X + (rightFirst ? Definition.MovementRangeX : -Definition.MovementRangeX);
            if (_cycleIndex == 1 && X == corner) _cycleIndex = 2;
            if (_cycleIndex == 2 && Y == Definition.Y) _cycleIndex = 3;
            return _cycleIndex switch
            {
                0 => Facing.Down,
                1 => rightFirst ? Facing.Right : Facing.Left,
                2 => Facing.Up,
                _ => rightFirst ? Facing.Left : Facing.Right
            };
        }
        if (draw is { } randomPick)
        {
            // The native North/South table begins with South.
            if (MovementType == "MOVEMENT_TYPE_WANDER_DOWN_AND_UP")
                return (randomPick & 1) == 0 ? Facing.Down : Facing.Up;
            return SourceNpcFacing002.Direction(MovementType, randomPick);
        }
        // Preserve the existing deterministic legacy wandering cadence.
        return MovementType == "MOVEMENT_TYPE_WANDER_AROUND"
            ? WanderCycle[_cycleIndex++ % WanderCycle.Length]
            : SourceNpcFacing002.Direction(MovementType, unchecked((ushort)_cycleIndex++));
    }
    public MapPosition Position => new(Definition.Map, X, Y);
}

