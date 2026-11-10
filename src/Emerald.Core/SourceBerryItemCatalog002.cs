using System.Text.Json;

namespace Emerald.Core;

public sealed record SourceBerryItem002(ushort Id,string Symbol,string Name,string Plural,string Description,
    string Pocket,uint Price,bool Important,int AtlasIndex,int SourceLine);

public static class SourceBerryItemCatalog002
{
    private sealed record Profile(int Schema,int AtlasColumns,SourceBerryItem002[] Items,
        Dictionary<string,string> SourceHashes,string BerryCatalogSha256);
    public const int AtlasColumns=8;
    private static readonly IReadOnlyDictionary<ushort,SourceBerryItem002> Items=Load();

    private static IReadOnlyDictionary<ushort,SourceBerryItem002> Load()
    {
        using var stream=typeof(SourceBerryItemCatalog002).Assembly.GetManifestResourceStream("Emerald.Core.Data.berry-items-002.json")
            ?? throw new InvalidDataException("Source berry items missing.");
        var profile=JsonSerializer.Deserialize<Profile>(stream) ?? throw new InvalidDataException("Empty berry item profile.");
        var expected=SourceBerryCatalog002.Berries.Select(row=>row.ItemId).Append((ushort)ItemId.WailmerPail).Order();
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
    public static bool TryGet(ItemId item,out SourceBerryItem002 row)=>Items.TryGetValue((ushort)item,out row!);
    public static SourceBerryItem002 Get(ItemId item)=>TryGet(item,out var row)?row:
        throw new NotSupportedException("Unrepresented source berry item: "+(ushort)item);
}
