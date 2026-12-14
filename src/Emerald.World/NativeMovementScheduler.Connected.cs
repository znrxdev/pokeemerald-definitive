namespace Emerald.World;

public sealed partial class NativeMovementScheduler
{
    // La pose sigue en el marco del mapa de origen. Solo proyectamos para consultar
    // el terreno y la ocupación con las mismas coordenadas que usaría el jugador.
    private void ValidateConnectedStep(string actor, MapFramePoint from, MapFramePoint to, Facing direction,
        string neighbor, bool fromScenePlacement)
    {
        (WorldMap Map, WorldCell Cell) Resolve(MapFramePoint point)
        {
            if (WorldConnectionCoordinates.Resolve(_world.Maps, point.Map, point.X, point.Y) is not { } tile ||
                tile.Map != _world.CurrentMap && tile.Map != neighbor ||
                _world.EffectiveCell(tile.Map, tile.X, tile.Y) is not { } cell)
                throw new InvalidOperationException($"No connected cell in {neighbor} for {point}.");
            return (_world.Maps.Find(tile.Map)!, cell);
        }

        var (_, source) = Resolve(from);
        var (map, target) = Resolve(to);
        if (map.Warps.Any(w => w.X == target.X && w.Y == target.Y))
            throw new InvalidOperationException($"NPC cannot cross a warp in {map.Id} at ({target.X}, {target.Y}).");
        var reason = fromScenePlacement && target.Elevation == 15 ? WorldMovementBlockReason.Elevation :
            TerrainRules.Check(source, target, direction, source.Elevation, fromScenePlacement);
        if (reason != WorldMovementBlockReason.None)
            throw new InvalidOperationException($"Connected step blocked in {map.Id} at ({target.X}, {target.Y}): {reason}.");

        bool blocked = map.Id == _world.CurrentMap
            ? _world.Position == to || _registry!.BlocksSceneDestination(_world, actor, to) ||
                _registry.ActiveObjects.Any(a => a.Definition.LocalId != actor && a.Position == to && OccupiesHomeTile(a.Definition.LocalId))
            : _world.IsWalkOccupied(map, target.X, target.Y, source.Elevation) ||
                _signedNpcFrames002.Any(p => p.Key != actor && p.Value.Point == to &&
                    _registry!.Find(p.Key) is not null && !Vacating(p.Key, to));
        if (blocked)
            throw new InvalidOperationException($"Connected destination occupied in {map.Id} at ({target.X}, {target.Y}).");
    }
}
