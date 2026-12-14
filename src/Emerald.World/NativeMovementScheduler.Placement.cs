using Emerald.Content;

namespace Emerald.World;

internal readonly record struct SceneActorPlacement(MapFramePoint Point, Facing? Facing, string Mode);

public sealed partial class NativeMovementScheduler
{
    private const string DoorPlacement = ":door";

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
            HoldConnectedPlacement(execution, actor, placement.Point);
        else
        {
            var at = placement.Point.ToPersistentCoordinates();
            if (actor == "PLAYER")
                _world.SetPosition(at.Map, at.X, at.Y);
            else
                _registry!.SetObjectPosition(_world, actor, at.X, at.Y);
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
            _registry.SetSceneVisibility(_world, execution, actor, true,
                connected ? null : placement.Point.ToPersistentCoordinates(), occupiesMap: !connected);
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
        if (HasActive(execution) || _signedNpcFrames002.TryGetValue(actor, out var frame) && frame.Execution != execution)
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
            : WalkablePlacement(map, at) is not null;
        if (!validTerrain || actor != "PLAYER" && !_world.IsPlayerHidden && _world.Position == at ||
            _registry?.ActiveObjects.Any(other => other.Definition.LocalId != actor && other.X == at.X &&
                other.Y == at.Y && OccupiesHomeTile(other.Definition.LocalId) && !other.IsInvisible) == true ||
            _registry?.BlocksSceneDestination(_world, actor, at) == true)
            throw new InvalidOperationException($"Unsafe placement of {actor} at {at}.");
    }

    private WorldCell? WalkablePlacement(WorldMap map, MapFramePoint at)
        => _world.EffectiveCell(map.Id, at.X, at.Y) is { Collision: 0, Elevation: not 15 } cell &&
            TerrainRules.SupportsWalking(cell) && !map.Warps.Any(warp => warp.X == at.X && warp.Y == at.Y)
                ? cell : null;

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

    private bool OccupiesHomeTile(string actor)
        => !_signedNpcFrames002.TryGetValue(actor, out var frame) || frame.OccupiesHomeTile;

    private void ClearConnectedPlacement(string actor)
    {
        if (_signedNpcFrames002.Remove(actor))
            _poses.Remove(actor);
    }
}
