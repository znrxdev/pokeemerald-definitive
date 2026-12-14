using Emerald.Content;

namespace Emerald.World;

internal readonly record struct SceneActorPlacement(MapFramePoint Point, Facing? Facing, string Mode);

public sealed partial class NativeMovementScheduler
{
    private const string DoorPlacement = ":door";
    private readonly Dictionary<string, (string Owner, MapFramePoint Point)> _sceneOrigins = new(StringComparer.Ordinal);

    internal void PlaceActor(string execution, string actor, int x, int y, Facing? facing, string mode)
    {
        var placement = new SceneActorPlacement(new(_world.CurrentMap, x, y), facing, mode);
        ValidatePlacement(execution, actor, placement);
        if (actor != "PLAYER" && _registry?.Find(actor) is null)
        {
            if (_registry is null)
                throw new InvalidOperationException($"Unknown scene actor '{actor}'.");
            _registry.StageScenePlacement(_world, execution, actor, placement);
            return;
        }

        RecordAuthoredStart(execution, actor);
        if (IsConnected(placement))
        {
            _sceneOrigins.Remove(actor);
            HoldConnectedPlacement(execution, actor, placement.Point);
        }
        else
        {
            var at = placement.Point.ToPersistentCoordinates();
            if (actor == "PLAYER")
                _world.SetPosition(at.Map, at.X, at.Y);
            else
            {
                bool occupies = HoldsPhysicalPosition(placement);
                _registry!.SetObjectPosition(_world, actor, at.X, at.Y, occupies);
                TrackSceneOrigin(execution, actor, placement.Point, occupies);
            }
            ClearConnectedPlacement(actor);
        }
        if (facing is { } direction)
            Face(execution, actor, direction);
    }

    internal void SetAuthoredVisibility(string execution, string actor, bool visible)
    {
        if (_registry is null)
            throw new InvalidOperationException($"Unknown scene actor '{actor}'.");
        if (_active.Values.Any(request => request.ObjectId == actor))
            throw new InvalidOperationException($"Cannot change visibility while '{actor}' is moving.");
        if (visible && _registry.Find(actor) is null && _registry.GetScenePlacement(execution, actor) is { } placement)
        {
            ValidatePlacement(execution, actor, placement);
            bool connected = IsConnected(placement);
            bool occupies = !connected && HoldsPhysicalPosition(placement);
            _registry.SetSceneVisibility(_world, execution, actor, true,
                connected ? null : placement.Point.ToPersistentCoordinates(), occupiesMap: occupies);
            if (!connected && !occupies)
            {
                var npc = ActiveNpc(actor);
                _authoredStarts.TryAdd((execution, actor),
                    (_registry.SceneHomePosition(_world.CurrentMap, actor), npc.Facing));
                TrackSceneOrigin(execution, actor, placement.Point, occupies);
            }
            if (placement.Facing is { } direction)
                Face(execution, actor, direction);
            if (connected)
                HoldConnectedPlacement(execution, actor, placement.Point);
            return;
        }
        if (!visible && _registry.Find(actor) is not null)
            RecordAuthoredStart(execution, actor);
        _registry.SetSceneVisibility(_world, execution, actor, visible);
        if (!visible)
            ClearConnectedPlacement(actor);
    }

    private void ValidatePlacement(string execution, string actor, SceneActorPlacement placement)
    {
        var at = placement.Point;
        var map = _world.Maps.Find(_world.CurrentMap)!;
        if (HasActive(execution) || _active.Values.Any(request => request.ObjectId == actor) ||
            _signedNpcFrames002.TryGetValue(actor, out var frame) && frame.Execution != execution ||
            _sceneOrigins.TryGetValue(actor, out var staged) && staged.Owner != execution)
            throw new InvalidOperationException($"Cannot position '{actor}' during active movement.");
        if (IsConnected(placement))
        {
            if (actor == "PLAYER" || placement.Mode == map.Id ||
                !SetActorPositionAction.IsInConnectedStrip(map.Width, map.Height, new(at.X, at.Y)) ||
                WorldConnectionCoordinates.Resolve(_world.Maps, map.Id, at.X, at.Y) is not { } target ||
                target.Map != placement.Mode || _world.Maps.Find(target.Map) is not { } neighbor ||
                WalkablePlacement(neighbor, target) is not { } cell ||
                _world.IsWalkOccupied(neighbor, target.X, target.Y, cell.Elevation) ||
                _signedNpcFrames002.Any(pair => pair.Key != actor && pair.Value.Point == at))
                throw new InvalidOperationException($"Unsafe connected placement of {actor} at {at} towards '{placement.Mode}'.");
            return;
        }

        bool validTerrain = placement.Mode == DoorPlacement
            ? map.Cell(at.X, at.Y) is not null && Doors?.AllowsPassage(at.ToPersistentCoordinates(), execution) == true
            : actor == "PLAYER" ? WalkablePlacement(map, at) is not null : RepresentedSceneCell(map, at) is not null;
        if (!validTerrain || actor != "PLAYER" && !_world.IsPlayerHidden && _world.Position == at ||
            _registry?.ActiveObjects.Any(other => other.Definition.LocalId != actor && other.X == at.X &&
                other.Y == at.Y && OccupiesHomeTile(other.Definition.LocalId) && !other.IsInvisible) == true ||
            _sceneOrigins.Any(pair => pair.Key != actor && pair.Value.Point == at &&
                _registry?.Find(pair.Key) is { IsInvisible: false }) ||
            _registry?.BlocksSceneDestination(_world, actor, at) == true)
            throw new InvalidOperationException($"Unsafe placement of {actor} at {at}.");
    }

    private WorldCell? RepresentedSceneCell(WorldMap map, MapFramePoint at) =>
        _world.EffectiveCell(map.Id, at.X, at.Y) is { Collision: <= 3, Elevation: < 15, Behavior: >= 0 and <= 255 } cell &&
            !map.Warps.Any(warp => warp.X == at.X && warp.Y == at.Y) ? cell : null;

    private WorldCell? WalkablePlacement(WorldMap map, MapFramePoint at) =>
        RepresentedSceneCell(map, at) is { Collision: 0 } cell && TerrainRules.SupportsWalking(cell) ? cell : null;

    private bool HoldsPhysicalPosition(SceneActorPlacement placement) =>
        placement.Mode == DoorPlacement || WalkablePlacement(_world.Maps.Find(placement.Point.Map)!, placement.Point) is not null;

    private void TrackSceneOrigin(string execution, string actor, MapFramePoint position, bool occupies)
    {
        if (occupies)
            _sceneOrigins.Remove(actor);
        else
            _sceneOrigins[actor] = (execution, position);
    }

    // Solo el evento que colocó al NPC puede salir de la posición escénica.
    private bool LeavesSceneOrigin(NativeMovementRequest request, MapFramePoint from) =>
        _sceneOrigins.TryGetValue(request.ObjectId, out var origin) && origin == (request.ExecutionId, from);

    private static bool IsConnected(SceneActorPlacement placement) => placement.Mode is not ("" or DoorPlacement);

    private NativeNpcState ActiveNpc(string actor)
        => _registry?.CurrentMap == _world.CurrentMap && _registry.Find(actor) is { } npc
            ? npc : throw new InvalidOperationException($"Movement actor missing: {actor}.");

    private void HoldConnectedPlacement(string execution, string actor, MapFramePoint at)
    {
        _world.RemoveDynamicObject($"{at.Map}:{actor}");
        _signedNpcFrames002[actor] = (execution, at, false);
        _poses[actor] = new(execution, "connected-placement", actor, at, at, FacingFor(actor), "delay_1", 1, 1);
    }

    // La posición habitual queda libre durante la escena y se valida de nuevo antes de recuperarla.
    private void ValidateSceneReturns(string execution)
    {
        if (_registry is null)
            return;

        var occupiedReturns = new HashSet<MapPosition>();
        foreach (var (actor, stage) in _sceneOrigins)
        {
            if (stage.Owner != execution || stage.Point.Map != _world.CurrentMap ||
                !_registry.IsVisibleAfterScene(_world, actor))
                continue;
            var at = _authoredStarts[(execution, actor)].At;
            if (_world.Position == at || _world.IsDynamicObjectBlocked(at.Map, at.X, at.Y) ||
                !occupiedReturns.Add(at))
                throw new InvalidOperationException($"The return position for scene actor '{actor}' is occupied.");
        }
    }

    private bool OccupiesHomeTile(string actor)
        => !_sceneOrigins.ContainsKey(actor) && (!_signedNpcFrames002.TryGetValue(actor, out var frame) || frame.OccupiesHomeTile);

    private void ClearConnectedPlacement(string actor)
    {
        if (_signedNpcFrames002.Remove(actor))
            _poses.Remove(actor);
    }
}
