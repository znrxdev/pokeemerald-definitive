using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Emerald.World;

namespace Emerald.Application;

/// <summary>Edition policy, not an Emerald Expansion rule. It decorates the
/// imported map without modifying its original header, warps or source data.</summary>
public static class PokemonCenterMaintenance001
{
    public const string Contract = "EDITION_POKEMON_CENTER_2F_MAINTENANCE_GATE";
    public const string LocalId = "EDITION_CENTER_2F_SCIENTIST";
    public const string EventId = "Edition_EventScript_Center2FMaintenance";
    public const string TextId = "Edition_Text_Center2FMaintenance";
    public const string GraphicsId = "OBJ_EVENT_GFX_SCIENTIST_1";
    public const string Message = @"Excuse me! The second floor is\nclosed for maintenance.\pPlease use the services\non this floor.";
    private const string Provenance = "edition/EDITION_POKEMON_CENTER_2F_MAINTENANCE_GATE";
    private static readonly string Hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Contract + "\n" + Message)));

    public sealed record Placement(string Map, ushort X, ushort Y, Facing Facing);

    /// <summary>Occupancy uses elevation 0 as a wildcard, but native rendering
    /// refreshes previousElevation from the stair cell (event_object_movement.c).
    /// Keep these two concerns separate; never edit the original stair or warp.</summary>
    public static int SourceVisualPriority(WorldMap map,WorldObject actor)
    {
        if(actor.LocalId!=LocalId)throw new ArgumentException("Not a maintenance actor.",nameof(actor));
        byte elevation=map.Cell(actor.X,actor.Y)?.Elevation??throw new InvalidDataException("Maintenance cell is absent.");
        ReadOnlySpan<byte> priorities=[2,2,2,2,1,2,1,2,1,2,1,2,1,0,0,2];
        if(elevation==15)throw new NotSupportedException("Maintenance at a bridge needs a separate reviewed placement.");
        return priorities[elevation==0?actor.Elevation:elevation];
    }

    /// <summary>Uses the real imported stair warp. Later maps can supply an
    /// explicit placement on that stair and a facing appropriate to the room.</summary>
    public static WorldMap Apply(WorldMap map, Placement? placement = null)
    {
        ArgumentNullException.ThrowIfNull(map);
        if (!map.Name.EndsWith("_PokemonCenter_1F", StringComparison.Ordinal))
        {
            if (placement is not null) throw new InvalidDataException("Maintenance placement must target a Pokemon Center first floor.");
            return map;
        }
        var stairs = map.Warps.Where(w => w.DestinationMap.EndsWith("_POKEMON_CENTER_2F", StringComparison.Ordinal)).ToArray();
        if (stairs.Length != 1) throw new NotSupportedException("A reviewed single upstairs warp is required for the maintenance policy.");
        var stair = stairs[0];
        placement ??= new(map.Id, checked((ushort)stair.X), checked((ushort)stair.Y), Facing.Right);
        if (placement.Map != map.Id || placement.X != stair.X || placement.Y != stair.Y || !Enum.IsDefined(placement.Facing))
            throw new InvalidDataException("Maintenance scientist must occupy the actual upstairs warp of the configured map.");
        var cell = map.Cell(placement.X, placement.Y) ?? throw new InvalidDataException("Maintenance stair is outside the map.");
        if (cell.Collision != 0) throw new InvalidDataException("Maintenance stair must be a source walkable cell.");
        string direction = placement.Facing switch { Facing.Up => "UP", Facing.Down => "DOWN", Facing.Left => "LEFT", _ => "RIGHT" };
        string movement = "MOVEMENT_TYPE_FACE_" + direction;
        string raw = JsonSerializer.Serialize(new { local_id = LocalId, graphics_id = GraphicsId, x = placement.X, y = placement.Y,
            elevation = 0, movement_type = movement, movement_range_x = 0, movement_range_y = 0,
            trainer_type = "TRAINER_TYPE_NONE", trainer_sight_or_berry_tree_id = "0", script = EventId, flag = "0", edition_contract = Contract });
        // The edition guard spans the stair/ground elevation boundary. Source
        // elevation0 is the shared object interaction/occupancy wildcard; keep
        // the original tile/warp elevation4 intact instead of editing terrain.
        var actor = new WorldObject(LocalId, GraphicsId, placement.X, placement.Y, 0, movement, "0", raw);
        var existing = map.Objects.SingleOrDefault(o => o.LocalId == LocalId);
        if (existing is not null)
        {
            if (existing != actor) throw new InvalidDataException("Conflicting maintenance scientist declaration.");
            return map;
        }
        if (map.Objects.Any(o => o.X == actor.X && o.Y == actor.Y))
            throw new InvalidDataException("The maintenance stair already has an original object; do not replace it.");
        return map with { Objects = map.Objects.Append(actor).ToArray() };
    }

    /// <summary>Uses the normal shared dialogue executor. No story flags, party,
    /// RNG or persistent domain owners are introduced by this edition policy.</summary>
    public static SourceEventBundle Content() => new(1,
        [new(EventId, new(1, EventId, "linear-event", Provenance, 1, Hash, [],
            [new(EventOpCode.LockAll), new(EventOpCode.FacePlayer, Target: "SELECTED"),
                new(EventOpCode.Message, TextId), new(EventOpCode.ReleaseAll), new(EventOpCode.End)]), null)],
        [new(1, TextId, Provenance, 1, Hash, Message, Message.Replace(@"\n", "\n").Replace(@"\p", "\f"), [@"\n", @"\p"])], Hash);
}
