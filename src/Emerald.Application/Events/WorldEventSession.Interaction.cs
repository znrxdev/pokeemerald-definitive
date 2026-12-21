using System.Text.Json;
using Emerald.Content;
using Emerald.Core;
using Emerald.World;

namespace Emerald.Application;

public sealed record FieldMoveEffect(FieldMove Move, MapPosition Target, long Tick);

public sealed partial class WorldEventSession
{
    private (string Actor, MapPosition Position, FieldMove Move)? _fieldTarget;
    public FieldMoveEffect? LastFieldEffect { get; private set; }

    private void ObserveFieldTarget()
    {
        if (_fieldTarget is not { } target) return;
        // A confirmed obstacle event hides its target before the timed presentation.
        // Consume this edge once, even if the authored animation alternates visibility.
        if (_world.CurrentMap == target.Position.Map && _objects.Find(target.Actor) is null)
        {
            LastFieldEffect = new(target.Move, target.Position, _tick);
            _fieldTarget = null;
        }
        else if (!IsActive || _world.CurrentMap != target.Position.Map)
            _fieldTarget = null;
    }

    // Source behavior IDs from include/constants/metatile_behaviors.h.
    private const int CounterBehavior = 0x80;
    private const int RegionMapBehavior = 0x85;
    private const int QuestionnaireBehavior = 0x8F;
    private const int PictureBookShelfBehavior = 0xE0;
    private const int BookShelfBehavior = 0xE1;
    private const int CenterBookShelfBehavior = 0xE2;
    private const int ShopShelfBehavior = 0xE5;

    internal bool TryFieldMove(PartyPokemon member, FieldMove move, Predicate<string> ambientActorWalking)
    {
        if (IsActive || _host.InputLocked || member.Origin005?.IsEgg == true ||
            !member.Moves.Any(m => m.MoveId == (int)move))
            return false;
        if (move == FieldMove.RockSmash && !_world.HasFlag("FLAG_BADGE03_GET"))
            return false;
        if (move == FieldMove.Cut)
            _dialogue.SelectedCutUser = member.Nickname ?? SpeciesCatalog.Get(member.Pokemon.Species).Name;
        bool accepted = Interact(false, ambientActorWalking, move).Accepted;
        if (!accepted) _dialogue.SelectedCutUser = null;
        return accepted;
    }

    public EventCommandResult Interact(bool avatarBusy, Predicate<string>? ambientActorWalking = null) =>
        Interact(avatarBusy, ambientActorWalking, null);

    private EventCommandResult Interact(bool avatarBusy, Predicate<string>? ambientActorWalking, FieldMove? requiredMove)
    {
        if (IsActive)
            return Result(false, "EventAlreadyActive");
        if (avatarBusy)
            return Result(false, "AvatarBusy");

        var (dx, dy) = _world.Facing switch
        {
            Facing.Up => (0, -1),
            Facing.Down => (0, 1),
            Facing.Left => (-1, 0),
            Facing.Right => (1, 0),
            _ => (0, 0)
        };
        int x = _world.Position.X + dx;
        int y = _world.Position.Y + dy;
        var cell = _world.EffectiveCell(_world.CurrentMap, x, y);

        // Only the NPC search can extend through a counter. The sign and
        // metatile script below always use the tile next to the player.
        bool counter = requiredMove is null && cell?.Behavior == CounterBehavior;
        int objectX = counter ? x + dx : x;
        int objectY = counter ? y + dy : y;
        var npc = _objects.ActiveObjects.FirstOrDefault(actor => actor.X == objectX && actor.Y == objectY);
        if (npc is not null && (!requiredMove.HasValue || npc.Definition.IsAuthored && !npc.IsInvisible))
            return InteractWithActor(npc.Definition, ambientActorWalking, requiredMove);
        if (requiredMove.HasValue)
            return Result(false, "NoFieldMoveTarget");

        var map = _world.Maps.Find(_world.CurrentMap)!;
        var interactPoint = map.InteractPoints.FirstOrDefault(point => point.X == x && point.Y == y &&
            TerrainRules.ElevationsMeet(_world.Elevation, point.Elevation) &&
            (point.HideWhenFlag is null || !_world.HasFlag(point.HideWhenFlag)));
        if (interactPoint is not null)
            return Begin(interactPoint.Script, null, "Field");

        if (map.AuthoredPackageId is not null)
        {
            if (_content.SceneServicesEnabled && _surfCheck?.Invoke().Allowed == true)
                return Begin("EventScript_UseSurf", null, "Water");
            return Result(false, "NoEventInFront");
        }

        // Preserve the original priority and the reason for a rejected sign.
        if (InteractWithSign(map, x, y, out string? rejectedSign) is { } sign)
            return sign;

        if (_content.SceneServicesEnabled && cell is not null && MetatileScript(cell.Behavior) is { } script)
            return Begin(script, null, cell.Behavior == SourcePcUi.PcBehavior ? "PC" : "Sign");

        return Result(false, rejectedSign ?? "NoEventInFront");
    }

    private EventCommandResult InteractWithActor(SourceObjectEvent actor, Predicate<string>? ambientActorWalking,
        FieldMove? requiredMove = null)
    {
        if (actor.IsAuthored && ambientActorWalking?.Invoke(actor.LocalId) == true)
            return Result(false, "ObjectMoving");

        var map = _world.Maps.Find(_world.CurrentMap)!;
        var definition = map.Objects.Single(item => item.LocalId == actor.LocalId);
        if (requiredMove.HasValue && definition.RequiredFieldMove != requiredMove)
            return Result(false, "NoFieldMoveTarget");
        if (!TerrainRules.ElevationsMeet(_world.Elevation, definition.Elevation))
            return Result(false, "ObjectElevationMismatch");

        var target = _objects.Find(actor.LocalId);
        var result = Begin(actor.ScriptSymbol, actor, actor.LocalId);
        if (result.Accepted && definition.RequiredFieldMove is { } move && target is not null)
        {
            _fieldTarget = (actor.LocalId, new(map.Id, target.X, target.Y), move);
            ObserveFieldTarget();
        }
        return result;
    }

    private EventCommandResult? InteractWithSign(WorldMap map, int x, int y, out string? rejection)
    {
        rejection = null;
        using var json = JsonDocument.Parse(map.OriginalHeaderJson);
        foreach (var sign in json.RootElement.GetProperty("bg_events").EnumerateArray())
        {
            if (sign.GetProperty("x").GetInt32() != x || sign.GetProperty("y").GetInt32() != y ||
                sign.GetProperty("type").GetString() != "sign")
                continue;

            byte elevation = checked((byte)sign.GetProperty("elevation").GetInt32());
            if (!TerrainRules.ElevationsMeet(_world.Elevation, elevation))
            {
                rejection = "BackgroundElevationMismatch";
                continue;
            }

            bool facesSign = sign.GetProperty("player_facing_dir").GetString() switch
            {
                "BG_EVENT_PLAYER_FACING_ANY" => true,
                "BG_EVENT_PLAYER_FACING_NORTH" => _world.Facing == Facing.Up,
                "BG_EVENT_PLAYER_FACING_SOUTH" => _world.Facing == Facing.Down,
                "BG_EVENT_PLAYER_FACING_WEST" => _world.Facing == Facing.Left,
                "BG_EVENT_PLAYER_FACING_EAST" => _world.Facing == Facing.Right,
                _ => false
            };
            if (!facesSign)
            {
                rejection = "BackgroundFacingMismatch";
                continue;
            }

            return Begin(sign.GetProperty("script").GetString()!, null, "Sign");
        }
        return null;
    }

    private string? MetatileScript(int behavior) => behavior switch
    {
        _ when behavior == SourcePcUi.PcBehavior => "EventScript_PC",
        _ when behavior == SourceSceneRules.TelevisionBehavior && _world.Facing == Facing.Up => "EventScript_TV",
        QuestionnaireBehavior => "EventScript_Questionnaire",
        PictureBookShelfBehavior => "EventScript_PictureBookShelf",
        BookShelfBehavior => "EventScript_BookShelf",
        CenterBookShelfBehavior => "EventScript_PokemonCenterBookShelf",
        ShopShelfBehavior => "EventScript_ShopShelf",
        RegionMapBehavior => "EventScript_RegionMap",
        _ => _surfCheck?.Invoke().Allowed == true ? "EventScript_UseSurf" : null
    };
}
