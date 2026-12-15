using System.Text.Json;

namespace Emerald.Core;

public sealed record BerryItem(ushort Id,string Symbol,string Name,string Plural,string Description,
    string Pocket,uint Price,bool Important,int AtlasIndex,int SourceLine);

public static class BerryItemCatalog
{
    private sealed record Profile(int Schema,int AtlasColumns,BerryItem[] Items,
        Dictionary<string,string> SourceHashes,string BerryCatalogSha256);
    public const int AtlasColumns=8;
    private static readonly IReadOnlyDictionary<ushort,BerryItem> Items=Load();

    private static IReadOnlyDictionary<ushort,BerryItem> Load()
    {
        using var stream=typeof(BerryItemCatalog).Assembly.GetManifestResourceStream("Emerald.Core.Data.berry-items-002.json")
            ?? throw new InvalidDataException("Source berry items missing.");
        var profile=JsonSerializer.Deserialize<Profile>(stream) ?? throw new InvalidDataException("Empty berry item profile.");
        var expected=BerryCatalog.Berries.Select(row=>row.ItemId).Append((ushort)ItemId.WailmerPail).Order();
        if(profile.Schema!=1 || profile.AtlasColumns!=AtlasColumns ||
            !profile.Items.Select(row=>row.Id).SequenceEqual(expected) ||
            !profile.Items.Select(row=>row.AtlasIndex).SequenceEqual(Enumerable.Range(0,68)) ||
            profile.Items.Any(row=>string.IsNullOrWhiteSpace(row.Name) || string.IsNullOrWhiteSpace(row.Plural) ||
                string.IsNullOrWhiteSpace(row.Description) || row.SourceLine<1 || row.Important!=(row.Id==(ushort)ItemId.WailmerPail) ||
                row.Pocket!=(row.Important?"POCKET_KEY_ITEMS":"POCKET_BERRIES")) ||
            profile.BerryCatalogSha256.Length!=64 || profile.SourceHashes.Count<100 || profile.SourceHashes.Values.Any(h=>h.Length!=64))
            throw new InvalidDataException("Malformed berry item projection.");
        return profile.Items.ToDictionary(row=>row.Id);
    }
    public static bool TryGet(ItemId item,out BerryItem row)=>Items.TryGetValue((ushort)item,out row!);
    public static BerryItem Get(ItemId item)=>TryGet(item,out var row)?row:
        throw new NotSupportedException("Unrepresented source berry item: "+(ushort)item);
}
