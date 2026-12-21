using System.Globalization;
using System.Text.Json;
using Emerald.Core;
using Emerald.World;

namespace Emerald.MapImport;

/// <summary>Projects an imported document into a map. World resolves travel and occupancy at runtime.</summary>
public static class ImportedWorldAdapter
{
    public static WorldMap Adapt(ImportedMap map, bool horizontalLinksOnly = false)
    {
        ArgumentNullException.ThrowIfNull(map);
        if (map.ContractVersion != 1 || map.Width <= 0 || map.Height <= 0 ||
            map.Cells is null || map.Cells.Length != (long)map.Width * map.Height ||
            map.Metatiles is null || map.Header.ValueKind != JsonValueKind.Object ||
            map.Layout.ValueKind != JsonValueKind.Object || string.IsNullOrWhiteSpace(map.Name))
            throw new InvalidDataException("Incompatible imported map geometry/schema.");

        if ((map.Layout.TryGetProperty("width", out _) && Integer(map.Layout, "width") != map.Width) ||
            (map.Layout.TryGetProperty("height", out _) && Integer(map.Layout, "height") != map.Height))
            throw new InvalidDataException($"Layout dimensions disagree with map '{map.Name}'.");

        var metatiles = DecodeMetatiles(map);
        var cells = DecodeCells(map, metatiles);
        var header = map.Header;
        return new WorldMap(Text(header, "id"), map.Name, map.Width, map.Height,
            Array.AsReadOnly(cells), Array.AsReadOnly(Connections(header, horizontalLinksOnly)), Array.AsReadOnly(Objects(map)),
            Array.AsReadOnly(Warps(map)), Array.AsReadOnly(CoordinateEvents(map)),
            header.GetRawText(), map.Layout.GetRawText(), JsonSerializer.Serialize(map.Sources), metatiles)
        {
            AllowCycling = header.TryGetProperty("allow_cycling", out var cycling) && cycling.ValueKind == JsonValueKind.True
        };
    }

    private static Dictionary<int, WorldMetatile> DecodeMetatiles(ImportedMap map)
    {
        // Scripted changes can reference metatiles that no initial cell uses.
        var result = new Dictionary<int, WorldMetatile>();
        foreach (var tile in map.Metatiles)
        {
            if (tile is null || tile.Id is < 0 or > 1023 ||
                tile.Behavior != Metatile.DecodeBehavior(tile.RawAttributes) ||
                tile.LayerType != Metatile.DecodeLayer(tile.RawAttributes) || tile.LayerType > 2)
                throw new InvalidDataException($"Invalid metatile attributes in '{map.Name}'.");
            if (!result.TryAdd(tile.Id, new WorldMetatile(tile.Behavior, tile.RawAttributes)))
                throw new InvalidDataException($"Duplicate metatile {tile.Id} in '{map.Name}'.");
        }
        return result;
    }

    private static WorldCell[] DecodeCells(ImportedMap map, Dictionary<int, WorldMetatile> metatiles)
    {
        var cells = new WorldCell[map.Cells.Length];
        foreach (var cell in map.Cells)
        {
            if (cell is null || !Contains(map, cell.X, cell.Y))
                throw new InvalidDataException($"Invalid cell in '{map.Name}'.");
            int index = cell.Y * map.Width + cell.X;
            if (cells[index] is not null)
                throw new InvalidDataException($"Duplicate cell in '{map.Name}' at ({cell.X},{cell.Y}).");
            if (cell != MapImporter.DecodeCell(cell.X, cell.Y, cell.Raw))
                throw new InvalidDataException($"Packed geometry mismatch in '{map.Name}' at ({cell.X},{cell.Y}).");
            if (!metatiles.TryGetValue(cell.MetatileId, out var tile))
                throw new InvalidDataException($"Unknown metatile {cell.MetatileId} in '{map.Name}' at ({cell.X},{cell.Y}).");

            cells[index] = new WorldCell(cell.X, cell.Y, cell.Raw, cell.MetatileId,
                (byte)cell.Collision, (byte)cell.Elevation, tile.Behavior, tile.RawAttributes);
        }
        return cells;
    }

    private static WorldConnection[] Connections(JsonElement header, bool horizontalLinksOnly)
    {
        var connections = new List<WorldConnection>();
        foreach (var row in Items(header, "connections"))
        {
            var name = Text(row, "direction");
            if (horizontalLinksOnly && name is "dive" or "emerge") continue;
            var direction = TerrainRules.ParseDirection(name);
            if (connections.Any(connection => connection.Direction == direction))
                throw new InvalidDataException($"Ambiguous connections toward {direction}.");
            connections.Add(new WorldConnection(Text(row, "map"), direction, Integer(row, "offset")));
        }
        return connections.ToArray();
    }

    private static WorldObject[] Objects(ImportedMap map)
    {
        var objects = new List<WorldObject>();
        var identities = new HashSet<string>(StringComparer.Ordinal);
        var plots = new HashSet<int>();
        foreach (var row in Items(map.Header, "object_events"))
        {
            string id = row.TryGetProperty("local_id", out _) ? Text(row, "local_id") : $"LOCALID_{objects.Count + 1}";
            if (!identities.Add(id))
                throw new InvalidDataException($"Duplicate object '{id}' in '{map.Name}'.");
            string flag = Text(row, "flag");
            if (flag != "0" && !flag.StartsWith("FLAG_", StringComparison.Ordinal))
                throw new InvalidDataException($"Unknown visibility predicate for '{id}'.");

            string graphics = Text(row, "graphics_id");
            string movement = Text(row, "movement_type");
            int? plot = movement == "MOVEMENT_TYPE_BERRY_TREE_GROWTH" ? BerryPlotId(row, graphics) : null;
            if (plot is int number && !plots.Add(number))
                throw new InvalidDataException($"Duplicate berry plot {number} in '{map.Name}'.");

            bool trainer = row.TryGetProperty("trainer_type", out _) && Text(row, "trainer_type") == "TRAINER_TYPE_NORMAL";
            var (x, y) = Position(map, row);
            objects.Add(new WorldObject(id, graphics, x, y, Elevation(row), movement, flag, row.GetRawText())
            {
                MovementRangeX = row.TryGetProperty("movement_range_x", out _) ? ByteValue(row, "movement_range_x") : (byte)0,
                MovementRangeY = row.TryGetProperty("movement_range_y", out _) ? ByteValue(row, "movement_range_y") : (byte)0,
                NormalTrainerSightRange = trainer ? ByteValue(row, "trainer_sight_or_berry_tree_id") : (byte)0,
                BerryPlotId = plot
            });
        }
        return objects.ToArray();
    }

    private static int BerryPlotId(JsonElement row, string graphics)
    {
        if (graphics != "OBJ_EVENT_GFX_BERRY_TREE" || Text(row, "script") != "BerryTreeScript")
            throw new InvalidDataException("Unreviewed source berry plot actor.");
        const string key = "trainer_sight_or_berry_tree_id";
        if (row.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String &&
            BerryCatalog.Plots.TryGetValue(value.GetString()!, out var named))
            return named;
        int id = Integer(row, key);
        return id is >= 0 and < BerryCatalog.PlotCount ? id :
            throw new InvalidDataException("Berry plot ID is out of source range.");
    }

    private static WorldWarp[] Warps(ImportedMap map)
    {
        const int dynamicWarp = 0x7f;
        var warps = new List<WorldWarp>();
        var positions = new HashSet<(ushort X, ushort Y, int Elevation)>();
        foreach (var row in Items(map.Header, "warp_events"))
        {
            var (x, y) = Position(map, row);
            // WorldWarpResolver reads this integer directly from the original row.
            if (!row.TryGetProperty("elevation", out var level) || level.ValueKind != JsonValueKind.Number ||
                !level.TryGetInt32(out int elevation) || elevation is < 0 or > 15)
                throw new InvalidDataException($"Invalid warp elevation at ({x},{y}) in '{map.Name}'.");
            if (!positions.Add((x, y, elevation)))
                throw new InvalidDataException($"Duplicate warp at ({x},{y},{elevation}) in '{map.Name}'.");
            string destination = Text(row, "dest_map");
            int index = row.TryGetProperty("dest_warp_id", out var value) &&
                value.ValueKind == JsonValueKind.String && value.ValueEquals("WARP_ID_DYNAMIC")
                ? dynamicWarp : Integer(row, "dest_warp_id");
            if (index < 0 || (destination == "MAP_DYNAMIC") != (index == dynamicWarp))
                throw new InvalidDataException($"Invalid warp destination at ({x},{y}) in '{map.Name}'.");
            warps.Add(new WorldWarp(x, y, destination, index, row.GetRawText()));
        }
        return warps.ToArray();
    }

    private static WorldCoordEvent[] CoordinateEvents(ImportedMap map)
    {
        // Multiple branches can share a position. Preserve their original order and indices.
        var events = new List<WorldCoordEvent>();
        foreach (var row in Items(map.Header, "coord_events"))
        {
            var (x, y) = Position(map, row);
            events.Add(new WorldCoordEvent(events.Count, x, y, Elevation(row), Text(row, "var"),
                Integer(row, "var_value"), Text(row, "script"), row.GetRawText()));
        }
        return events.ToArray();
    }

    private static bool Contains(ImportedMap map, int x, int y) =>
        x >= 0 && y >= 0 && x < map.Width && y < map.Height;

    private static (ushort X, ushort Y) Position(ImportedMap map, JsonElement row)
    {
        int x = Integer(row, "x");
        int y = Integer(row, "y");
        if (!Contains(map, x, y) || x > ushort.MaxValue || y > ushort.MaxValue)
            throw new InvalidDataException($"Invalid event coordinates ({x},{y}) in '{map.Name}'.");
        return ((ushort)x, (ushort)y);
    }

    private static byte Elevation(JsonElement row) => ByteValue(row, "elevation", 15);

    private static byte ByteValue(JsonElement row, string key, int maximum = byte.MaxValue)
    {
        int value = Integer(row, key);
        if (value < 0 || value > maximum)
            throw new InvalidDataException($"Out-of-range value for '{key}'.");
        return (byte)value;
    }

    private static IEnumerable<JsonElement> Items(JsonElement header, string key)
    {
        if (!header.TryGetProperty(key, out var entries) || entries.ValueKind == JsonValueKind.Null)
            yield break;
        if (entries.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException($"Expected an array for '{key}'.");
        foreach (var entry in entries.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object)
                throw new InvalidDataException($"Invalid entry in '{key}'.");
            yield return entry;
        }
    }

    private static string Text(JsonElement row, string key)
    {
        if (row.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String &&
            value.GetString() is { } text && !string.IsNullOrWhiteSpace(text))
            return text;
        throw new InvalidDataException($"Missing or invalid text for '{key}'.");
    }

    private static int Integer(JsonElement row, string key)
    {
        if (row.TryGetProperty(key, out var value))
        {
            if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int number))
                return number;
            if (value.ValueKind == JsonValueKind.String &&
                int.TryParse(value.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out number))
                return number;
        }
        throw new InvalidDataException($"Missing or invalid integer for '{key}'.");
    }
}
