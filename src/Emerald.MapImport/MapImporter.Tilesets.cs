using System.Text.RegularExpressions;
using System.Text.Json;

namespace Emerald.MapImport;

public static partial class MapImporter
{
    private static (TilesetData Primary, TilesetData Secondary) ReadTilesets(SourceBundle source, JsonElement layout)
    {
        string headers = source.Text("src/data/tilesets/headers.h");
        string graphics = source.Text("src/graphics.c") + "\n" + source.Text("src/data/tilesets/graphics.h");
        string metas = source.Text("src/data/tilesets/metatiles.h");
        var primary = ReadTileset(source, layout.GetProperty("primary_tileset").GetString()!, headers, graphics, metas);
        var secondary = ReadTileset(source, layout.GetProperty("secondary_tileset").GetString()!, headers, graphics, metas);
        if (primary.Info.IsSecondary || !secondary.Info.IsSecondary)
            throw new InvalidDataException("Primary/secondary identity mismatch.");
        return (primary, secondary);
    }

    private static Metatile ReadMetatile(int id, TilesetData primary, TilesetData secondary)
    {
        var data = id < PrimaryMetatiles ? primary : secondary;
        int local = id < PrimaryMetatiles ? id : id - PrimaryMetatiles;
        if (id > 0x3ff || (uint)local >= data.Attributes.Length)
            throw new InvalidDataException($"Metatile {id} outside source table.");
        ushort attributes = data.Attributes[local];
        int layer = Metatile.DecodeLayer(attributes);
        if (layer > 2)
            throw new InvalidDataException($"Unknown layer {layer} at metatile {id}.");
        var tiles = data.Words.AsSpan(local * 8, 8).ToArray().Select(DecodeTile).ToArray();
        return new(id, data.Info.Id, attributes, Metatile.DecodeBehavior(attributes), layer, tiles);
    }

    private sealed record TilesetData(TilesetInfo Info, IndexedImage Image, ushort[] Words, ushort[] Attributes, string[] Palettes);
    private static TilesetData ReadTileset(SourceBundle source, string id, string headers, string graphics, string metas)
    {
        string body = Match(headers, @"\b" + Regex.Escape(id) + @"\s*=\s*\{(.*?)\};").Groups[1].Value;
        string Field(string name) => Match(body, @"\." + name + @"\s*=\s*(\w+)").Groups[1].Value;
        if (id == "gTileset_Rustboro" && Field("callback") != "InitTilesetAnim_Rustboro")
            throw new InvalidDataException("Rustboro source callback was omitted or replaced.");
        string tileSymbol = Field("tiles");
        string palSymbol = Field("palettes");
        string metaSymbol = Field("metatiles");
        string attrSymbol = Field("metatileAttributes");
        var tileMatch = Match(graphics, @"\b" + Regex.Escape(tileSymbol) + """\[\]\s*=\s*INCGFX_U\d+\("([^"]+)"([^;]*);""");
        string tilePath = tileMatch.Groups[1].Value;
        var image = PngCodec.ReadIndexed(source.Bytes(tilePath));
        var countMatch = Regex.Match(tileMatch.Groups[2].Value, @"-num_tiles\s+(\d+)");
        int tileCount = countMatch.Success ? int.Parse(countMatch.Groups[1].Value) : image.TileCount;
        if (tileCount <= 0 || tileCount > image.TileCount || image.Width % 8 != 0 || image.Height % 8 != 0)
            throw new InvalidDataException("Invalid source tile count.");
        string Bin(string symbol) => Match(metas, @"\b" + Regex.Escape(symbol) + """\[\]\s*=\s*INCBIN_U16\("([^"]+)"\)""").Groups[1].Value;
        string meta = Bin(metaSymbol);
        string attrs = Bin(attrSymbol);
        string palBody = Match(graphics, @"\b" + Regex.Escape(palSymbol) + @"\[\]\[16\]\s*=\s*\{(.*?)\};").Groups[1].Value;
        string[] palettes = Regex.Matches(palBody, """INCGFX_U16\("([^"]+)"\s*,""").Select(m => m.Groups[1].Value).ToArray();
        if (palettes.Length < PaletteCount)
            throw new InvalidDataException("Incomplete palette table.");
        var words = Words(source.Bytes(meta));
        var attributes = Words(source.Bytes(attrs));
        if (words.Length % 8 != 0 || attributes.Length != words.Length / 8)
            throw new InvalidDataException("Metatile/attribute count mismatch.");
        return new(new(id, Field("isSecondary") == "TRUE", tilePath, tileCount, meta, attrs, Field("callback")), image, words, attributes, palettes);
    }
}
