using System.Collections.ObjectModel;
using Emerald.Content;
using Emerald.Core;

namespace Emerald.World;

public sealed record WorldCell(int X, int Y, ushort Raw, int MetatileId, byte Collision, byte Elevation, int Behavior, ushort RawAttributes);
public sealed record SecondaryAccess(int X, int Y, Facing Facing, MapPosition Destination);
public sealed record WorldConnection(string DestinationMap, Facing Direction, int Offset)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool SeparateView { get; init; }
}
public sealed record WorldObject(string LocalId, string GraphicsId, ushort X, ushort Y, byte Elevation, string MovementType, string Flag, string RawJson)
{
    public FieldMove? RequiredFieldMove { get; init; }
    public string? AuthoredScript { get; init; }
    public Facing? AuthoredFacing { get; init; }
    public string? AuthoredStillTile { get; init; }
    public SourceActorVisibility? AuthoredVisibility { get; init; }
    public byte MovementRangeX { get; init; }
    public byte MovementRangeY { get; init; }
    public byte NormalTrainerSightRange { get; init; }
    public string? SightDisabledFlag { get; init; }
    public string? AuthoredSightTrainer { get; init; }
    public int? BerryPlotId { get; init; }
}
public sealed record WorldWarpCondition(string Variable, int Value);

public sealed record WorldWarp(int X,int Y,string DestinationMap,int DestinationWarpId,string RawJson)
{
    public byte? AuthoredElevation { get; init; }
    public WorldWarpCondition? Condition { get; init; }
}
public sealed record WorldCoordEvent(int Index,int X,int Y,int Elevation,string Variable,int Value,string Script,string RawJson);
public sealed record WorldInteractPoint(int X, int Y, byte Elevation, string Script, string? HideWhenFlag)
{
    public bool DetectableHiddenItem { get; init; }
}
public sealed record WorldMetatile(int Behavior,ushort RawAttributes);
public sealed record WorldMap(string Id,string Name,int Width,int Height,
    IReadOnlyList<WorldCell> Cells,IReadOnlyList<WorldConnection> Connections,IReadOnlyList<WorldObject> Objects,
    IReadOnlyList<WorldWarp> Warps,IReadOnlyList<WorldCoordEvent> CoordEvents,string OriginalHeaderJson,string OriginalLayoutJson,string ProvenanceJson,IReadOnlyDictionary<int,WorldMetatile>? Metatiles=null)
{
    public IReadOnlyDictionary<(int X, int Y), WorldCellVariant[]>? CellVariants { get; init; }
    public NativeLighting? Lighting { get; init; }
    public IReadOnlyList<NativeFloorDrop> FloorDrops { get; init; } = [];
    public bool? AllowCycling { get; init; }
    public IReadOnlyList<WorldInteractPoint> InteractPoints { get; init; } = [];
    public IReadOnlyList<string> LightingTrainerFlags { get; init; } = [];
    public IReadOnlyList<SecondaryAccess> SecondaryAccesses { get; init; } = [];
    public string? AuthoredPackageId { get; init; }
    // Continúa usando las reglas de puertas, guiones y guardado del mapa importado.
    public string? AdaptedByPackage { get; init; }
    public SourceMapScriptDefinition? AuthoredLifecycle { get; init; }
    public string? AuthoredMusic { get; init; }
    private readonly NativeShop? _shop;
    private readonly IReadOnlyDictionary<string, IReadOnlyList<ItemId>>? _stock;
    public NativeShop? Shop
    {
        get => _shop;
        init
        {
            _shop = value;
            _stock = null;
            if (value is null)
                return;
            if (value.Validate(Id) is { } error)
                throw new InvalidDataException($"{Id}/shop: {error}");

            // Los guiones anteriores aún eligen la fase de la historia. Los artículos proceden de Forge.
            _stock = value.Stock.ToDictionary(row => row.RequiredFlag ?? "",
                row => (IReadOnlyList<ItemId>)Array.AsReadOnly(row.Items.Select(ItemCatalog.ResolveRuntimeId).ToArray()),
                StringComparer.Ordinal);
        }
    }

    public IReadOnlyList<ItemId>? StockForStage(string? requiredFlag) => _stock?[requiredFlag ?? ""];
    public WorldEncounterTable? LandEncounters { get; init; }
    public WorldEncounterTable? OldRodEncounters { get; init; }
    public WorldEncounterTable? WaterEncounters { get; init; }
    public WorldCell? Cell(int x,int y) => x >= 0 && y >= 0 && x < Width && y < Height ? Cells[y*Width+x] : null;
}
public interface IWorldMapData { WorldMap? Find(string id); }
public sealed class WorldMapCatalogue : IWorldMapData
{
    private readonly IReadOnlyDictionary<string,WorldMap> _maps;
    public static WorldMapCatalogue Empty { get; } = new([]);
    public IReadOnlyCollection<WorldMap> Maps => _maps.Values.ToArray();
    public WorldMapCatalogue(IEnumerable<WorldMap> maps) => _maps = new ReadOnlyDictionary<string,WorldMap>(maps.ToDictionary(m=>m.Id,StringComparer.Ordinal));
    public WorldMap? Find(string id) => _maps.GetValueOrDefault(id);
}

/// <summary>Walking subset from event_object_movement.c and metatile_behavior.c. Unknown modes fail closed.</summary>
public static class TerrainRules
{
    public static Facing ParseDirection(string direction) => direction.ToLowerInvariant() switch
    {
        "up" => Facing.Up,
        "down" => Facing.Down,
        "left" => Facing.Left,
        "right" => Facing.Right,
        _ => throw new InvalidDataException("Unknown direction " + direction)
    };

    public const int EncounterGroundBehavior = 0x08;
    public const int BridgeDeckBehavior = 0x2B; // MB_REFLECTION_UNDER_BRIDGE

    public static bool ElevationsMeet(byte current,byte target) => current == 0 || target is 0 or 15 || current == target;
    // OW_RUNNING_INDOORS is GEN_LATEST in the effective Expansion configuration.
    // Use the current metatile's exclusions from bike.c / metatile_behavior.c.
    public static bool AllowsRunning(int behavior, byte elevation) =>
        behavior is not (0x03 or 0x0A or 0x28 or >= 0x74 and <= 0x77) &&
        (behavior != 0x78 || (elevation & 1) != 0);
    public static WorldMovementBlockReason Check(WorldCell source,WorldCell target,Facing direction,byte currentElevation)
        => Check(source, target, direction, currentElevation, fromScenePlacement: false);

    internal static WorldMovementBlockReason Check(WorldCell source, WorldCell target, Facing direction,
        byte currentElevation, bool fromScenePlacement)
    {
        if (!Enum.IsDefined(direction)) return WorldMovementBlockReason.InvalidCommand;
        if (source.Behavior < 0 || target.Behavior < 0 || source.Behavior > 255 || target.Behavior > 255 || target.Collision > 3 || target.Elevation > 15)
            return WorldMovementBlockReason.UnsupportedMetadata;
        if (target.Collision != 0) return WorldMovementBlockReason.Terrain;
        if (Blocks(source.Behavior,direction) || Blocks(target.Behavior,Opposite(direction))) return WorldMovementBlockReason.Directional;
        if (!ElevationsMeet(currentElevation,target.Elevation)) return WorldMovementBlockReason.Elevation;
        if ((!fromScenePlacement && !SupportsWalking(source)) || !SupportsWalking(target))
            return WorldMovementBlockReason.UnsupportedMode;
        return WorldMovementBlockReason.None;
    }
    public static bool IsLedge(int behavior, Facing facing) => facing switch
    {
        Facing.Right => behavior == 0x38,
        Facing.Left => behavior == 0x39,
        Facing.Up => behavior == 0x3A,
        Facing.Down => behavior == 0x3B,
        _ => false
    };

    // Defined MB_* enum values for walking. Ledges are handled separately.
    public static bool SupportedWalkBehavior(int b) => b is 0x00 or 0x02 or 0x03 or 0x07 or 0x08 or 0x09 or 0x0A or 0x0B or 0x16 or 0x17 or 0x1D or 0x1E or 0x1F or 0x21 or 0x24 or 0x25 or 0x60 or 0x69
        || b is >= 0x30 and <= 0x37 || b is 0xC0 or 0xC1 or 0xB5 or 0xC3;
    public static bool IsBridgeDeck(WorldCell cell) => cell is { Behavior: BridgeDeckBehavior, Collision: 0, Elevation: 3 };
    public static bool SupportsWalking(WorldCell cell) => SupportedWalkBehavior(cell.Behavior) || IsBridgeDeck(cell);
    // B5/C3 indican suelo para decoración; no alteran la colisión ni la elevación originales.
    public static Facing Opposite(Facing d) => d switch {Facing.Up=>Facing.Down,Facing.Down=>Facing.Up,Facing.Left=>Facing.Right,_=>Facing.Left};
    private static bool Blocks(int b,Facing d) => d switch
    {
        Facing.Right => b is 0x30 or 0x34 or 0x36 or 0xC1 or 0xBE,
        Facing.Left => b is 0x31 or 0x35 or 0x37 or 0xC1 or 0xBE,
        Facing.Up => b is 0x32 or 0x34 or 0x35 or 0xC0,
        Facing.Down => b is 0x33 or 0x36 or 0x37 or 0xC0,
        _ => true
    };
}
