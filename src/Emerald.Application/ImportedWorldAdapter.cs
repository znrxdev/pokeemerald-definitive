using Emerald.MapImport;
using Emerald.Core;
using Emerald.World;
using System.Text.Json;

namespace Emerald.Application;

public static class ImportedWorldAdapter
{
    public static WorldMap Adapt(ImportedMap map)
    {
        if (map.ContractVersion != 1 || map.Width <= 0 || map.Height <= 0 || map.Cells.Length != map.Width*map.Height)
            throw new InvalidDataException("Incompatible imported map geometry/schema.");
        var cells = new WorldCell[map.Cells.Length];
        // Una sola búsqueda por casilla en lugar de recorrer la paleta completa en cada una.
        var metatiles = new Dictionary<int, WorldMetatile>();
        foreach (var source in map.Metatiles)
        {
            if (!metatiles.TryAdd(source.Id, new WorldMetatile(source.Behavior, source.RawAttributes)))
                throw new InvalidDataException($"Duplicate metatile {source.Id} in '{map.Name}'.");
        }
        foreach (var c in map.Cells)
        {
            if (c.X < 0 || c.Y < 0 || c.X >= map.Width || c.Y >= map.Height || cells[c.Y*map.Width+c.X] is not null)
                throw new InvalidDataException("Invalid/duplicate map coordinate.");
            if (!metatiles.TryGetValue(c.MetatileId, out var m))
                throw new InvalidDataException($"Unknown metatile {c.MetatileId} in '{map.Name}' at ({c.X},{c.Y}).");
            if (c.MetatileId != (c.Raw & 1023) || c.Collision != ((c.Raw>>10)&3) || c.Elevation != (c.Raw>>12) || m.Behavior != (m.RawAttributes&255))
                throw new InvalidDataException("Packed geometry/attribute mismatch.");
            cells[c.Y*map.Width+c.X] = new(c.X,c.Y,c.Raw,c.MetatileId,(byte)c.Collision,(byte)c.Elevation,m.Behavior,m.RawAttributes);
        }
        var header = map.Header;
        string id = header.GetProperty("id").GetString() ?? throw new InvalidDataException("Map ID absent.");
        var connections = Items(header,"connections").Select(c => new WorldConnection(Str(c,"map"),Direction(Str(c,"direction")),c.GetProperty("offset").GetInt32())).ToArray();
        if (connections.Select(c=>c.Direction).Distinct().Count()!=connections.Length)throw new InvalidDataException("Ambiguous connections.");
        var objects = Items(header,"object_events").Select((o,i)=>new WorldObject(o.TryGetProperty("local_id",out var local) ? local.GetString()! : $"LOCALID_{i+1}",
            Str(o,"graphics_id"),checked((ushort)Int(o,"x")),checked((ushort)Int(o,"y")),checked((byte)Int(o,"elevation")),Str(o,"movement_type"),Str(o,"flag"),o.GetRawText())
        {
            MovementRangeX=o.TryGetProperty("movement_range_x",out var rangeX)?rangeX.GetByte():(byte)0,
            MovementRangeY=o.TryGetProperty("movement_range_y",out var rangeY)?rangeY.GetByte():(byte)0,
            NormalTrainerSightRange=o.TryGetProperty("trainer_type",out var trainer) && trainer.GetString()=="TRAINER_TYPE_NORMAL"
                ? checked((byte)Int(o,"trainer_sight_or_berry_tree_id")) : (byte)0,
            BerryPlotId002=BerryPlotId(o)
        }).ToArray();
        if (objects.Select(o=>o.LocalId).Distinct().Count()!=objects.Length)throw new InvalidDataException("Duplicate object identities.");
        var plotIds=objects.Where(o=>o.BerryPlotId002.HasValue).Select(o=>o.BerryPlotId002!.Value).ToArray();
        if(plotIds.Distinct().Count()!=plotIds.Length) throw new InvalidDataException("Duplicate berry plots in the same map.");
        foreach (var o in objects)if (o.Flag!="0" && !o.Flag.StartsWith("FLAG_",StringComparison.Ordinal))throw new InvalidDataException("Unknown object visibility predicate.");
        var warps = Items(header,"warp_events").Select(w=>new WorldWarp(Int(w,"x"),Int(w,"y"),Str(w,"dest_map"),WarpId(w),w.GetRawText())).ToArray();
        var coords = Items(header,"coord_events").Select((e,i)=>new WorldCoordEvent(i,Int(e,"x"),Int(e,"y"),Int(e,"elevation"),Str(e,"var"),Int(e,"var_value"),Str(e,"script"),e.GetRawText())).ToArray();
        return new(id,map.Name,map.Width,map.Height,Array.AsReadOnly(cells),Array.AsReadOnly(connections),Array.AsReadOnly(objects),Array.AsReadOnly(warps),Array.AsReadOnly(coords),
            header.GetRawText(), map.Layout.GetRawText(), JsonSerializer.Serialize(map.Sources), metatiles);
    }
    private static IEnumerable<JsonElement> Items(JsonElement root,string key) => root.TryGetProperty(key,out var e) && e.ValueKind==JsonValueKind.Array ? e.EnumerateArray() : [];
    private static string Str(JsonElement e,string key) => e.GetProperty(key).GetString() ?? throw new InvalidDataException(key);
    private static int? BerryPlotId(JsonElement row)
    {
        if(Str(row,"movement_type")!="MOVEMENT_TYPE_BERRY_TREE_GROWTH") return null;
        if(Str(row,"graphics_id")!="OBJ_EVENT_GFX_BERRY_TREE" || Str(row,"script")!="BerryTreeScript")
            throw new InvalidDataException("Unreviewed source berry plot actor.");
        var value=row.GetProperty("trainer_sight_or_berry_tree_id");
        if(value.ValueKind==JsonValueKind.String && SourceBerryCatalog002.Plots.TryGetValue(value.GetString()!,out var named))
            return named;
        int id=Int(row,"trainer_sight_or_berry_tree_id");
        return id is >=0 and <SourceBerryCatalog002.PlotCount ? id :
            throw new InvalidDataException("Berry plot ID is out of source range.");
    }
    private static int WarpId(JsonElement w) => w.GetProperty("dest_warp_id").ValueKind==JsonValueKind.String && w.GetProperty("dest_warp_id").GetString()=="WARP_ID_DYNAMIC" ? 0x7F : Int(w,"dest_warp_id");
    private static int Int(JsonElement e,string key) {var v=e.GetProperty(key);return v.ValueKind==JsonValueKind.Number ? v.GetInt32() : int.Parse(v.GetString()!,System.Globalization.CultureInfo.InvariantCulture);}
    public static Facing Direction(string d) => d.ToLowerInvariant() switch {"up"=>Facing.Up,"down"=>Facing.Down,"left"=>Facing.Left,"right"=>Facing.Right,_=>throw new InvalidDataException("Unknown direction "+d)};
}
