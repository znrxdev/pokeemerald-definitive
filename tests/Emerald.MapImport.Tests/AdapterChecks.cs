using System.Text.Json;
using Emerald.Core;
using Emerald.MapImport;

internal static class AdapterChecks
{
    internal static void Run(ImportedMap map)
    {
        void Reject(ImportedMap invalid, string reason)
        {
            try
            {
                ImportedWorldAdapter.Adapt(invalid);
            }
            catch (InvalidDataException)
            {
                return;
            }
            throw new InvalidOperationException($"Accepted invalid map: {reason}.");
        }

        ImportedMap Header(object header) => map with { Header = JsonSerializer.SerializeToElement(header) };

        Reject(map with { Width = int.MaxValue }, "dimension overflow");
        Reject(map with { Layout = JsonSerializer.SerializeToElement(new { width = map.Width + 1 }) }, "layout mismatch");
        var cells = map.Cells.ToArray();
        cells[0] = cells[1];
        Reject(map with { Cells = cells }, "duplicate cell");
        cells[0] = map.Cells[0] with { Elevation = map.Cells[0].Elevation ^ 1 };
        Reject(map with { Cells = cells }, "inconsistent packed elevation");
        Reject(map with { Metatiles = [] }, "missing metatile");
        Reject(map with { Metatiles = [.. map.Metatiles, map.Metatiles[0]] }, "duplicate metatile");
        var tiles = map.Metatiles.ToArray();
        tiles[0] = tiles[0] with { LayerType = tiles[0].LayerType ^ 1 };
        Reject(map with { Metatiles = tiles }, "inconsistent layer");

        const string id = "MAP_TEST";
        var link = new { map = "MAP_NEIGHBOR", direction = "left", offset = -2 };
        Reject(Header(new { id, connections = new[] { link, link } }), "duplicate connection direction");
        var warp = new { x = 0, y = 0, elevation = 3, dest_map = "MAP_DYNAMIC", dest_warp_id = "WARP_ID_DYNAMIC" };
        Reject(Header(new { id, warp_events = new[] { warp, warp } }), "duplicate warp");
        Reject(Header(new { id, warp_events = new[] { warp with { dest_warp_id = "0" } } }), "dynamic mismatch");
        Reject(Header(new { id, warp_events = new[] { warp with { x = map.Width } } }), "unrepresented destination");

        var plot = BerryCatalog.Plots.First();
        var tree = new
        {
            local_id = "TREE", x = 0, y = 0, elevation = 3, flag = "0",
            graphics_id = "OBJ_EVENT_GFX_BERRY_TREE", movement_type = "MOVEMENT_TYPE_BERRY_TREE_GROWTH",
            script = "BerryTreeScript", trainer_sight_or_berry_tree_id = plot.Key
        };
        var duplicate = tree with
        {
            local_id = "OTHER", x = 1,
            trainer_sight_or_berry_tree_id = plot.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)
        };
        Reject(Header(new { id, object_events = new[] { tree, duplicate } }), "numeric alias of named plot");
        Reject(Header(new { id, object_events = new[] { tree, tree } }), "duplicate actor identity");
        Reject(Header(new { id, object_events = new[] { tree with { elevation = 16 } } }), "out-of-range elevation");

        var branch = new { x = 1, y = 1, elevation = 0, @var = "VAR_STEP", var_value = "1", script = "Begin" };
        var next = branch with { var_value = "2", script = "Finish" };
        var valid = Header(new
        {
            id, connections = new[] { link }, object_events = new[] { tree },
            warp_events = new[] { warp }, coord_events = new[] { branch, next }
        });
        var world = ImportedWorldAdapter.Adapt(valid);
        if (world.Warps.Single().DestinationWarpId != 127 || world.Connections.Single().Offset != -2 ||
            world.Objects.Single().BerryPlotId != plot.Value || world.CoordEvents[1].Script != "Finish" ||
            world.CoordEvents[1].Index != 1 || world.OriginalHeaderJson != valid.Header.GetRawText())
            throw new InvalidOperationException("Imported identities, event order or source data changed.");
    }
}
