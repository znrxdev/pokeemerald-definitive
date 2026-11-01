using System.Text.Json;
using System.Security.Cryptography;

namespace Emerald.Core;

/// <summary>Count/space projection for ordinary source pockets. Source slots,
/// multiple stacks, Pyramid and obtain-item presentation are separate contracts.</summary>
internal static class SourceBagPocketRules133
{
    private sealed record Row(ushort Id,string Pocket);
    private sealed record Profile(int Schema,ushort Maximum,Dictionary<string,int> Capacities,string[] SingleStackPockets,Row[] Items,Dictionary<string,string> SourceHashes);
    private static readonly byte[] Bytes=Read();
    private static readonly Profile Data=Load();
    private static readonly IReadOnlyDictionary<ushort,string> Pockets=Data.Items.ToDictionary(r=>r.Id,r=>r.Pocket);
    public static string Fingerprint=>Convert.ToHexString(SHA256.HashData(Bytes));
    public static ushort Maximum=>Data.Maximum;
    public static int Capacity(string pocket)=>Data.Capacities[pocket];
    public static bool SingleStack(string pocket)=>Data.SingleStackPockets.Contains(pocket,StringComparer.Ordinal);
    public static string Pocket(ItemId item)=>Pockets.TryGetValue((ushort)item,out var pocket)?pocket:throw new NotSupportedException("Source item pocket is not projected: "+(ushort)item);
    private static byte[] Read()
    {
        using var stream=typeof(InventoryState).Assembly.GetManifestResourceStream("Emerald.Core.Data.bag-pockets-133.json")??throw new InvalidDataException("Missing source bag profile.");
        using var memory=new MemoryStream();stream.CopyTo(memory);return memory.ToArray();
    }
    private static Profile Load()
    {
        var p=JsonSerializer.Deserialize<Profile>(Bytes)??throw new InvalidDataException("Empty source bag profile.");
        string[] names=["POCKET_ITEMS","POCKET_KEY_ITEMS","POCKET_POKE_BALLS","POCKET_TM_HM","POCKET_BERRIES"];
        if(p.Schema!=1||p.Maximum!=999||!p.Capacities.Keys.Order().SequenceEqual(names.Order())||p.Capacities.Values.Any(c=>c<=0)
            ||!p.SingleStackPockets.Order().SequenceEqual(new[]{"POCKET_BERRIES","POCKET_TM_HM"})||p.SourceHashes.Count!=4||p.SourceHashes.Values.Any(h=>h.Length!=64)
            ||p.Items.Length==0||p.Items.Any(r=>r.Id==0||!p.Capacities.ContainsKey(r.Pocket))||p.Items.Select(r=>r.Id).Distinct().Count()!=p.Items.Length)
            throw new InvalidDataException("Unreviewed source bag profile.");
        return p;
    }
}

public sealed partial class InventoryState
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool UsesSourcePockets133 {get;private init;}
    /// <summary>New explicit empty ordinary bag; never infer native slot state
    /// from a legacy bag. Metadata-only stored IDs do not acquire item effects.</summary>
    public static InventoryState CreateSourcePockets133()=>new(){UsesSourcePockets133=true};
    private bool CanAddSource133(ItemId item,ushort amount)
    {
        if((ushort)item==0)return false;
        string pocket=SourceBagPocketRules133.Pocket(item);
        if(amount==0)return true;
        int used=_counts.Keys.Count(i=>SourceBagPocketRules133.Pocket(i)==pocket);
        int capacity=SourceBagPocketRules133.Capacity(pocket),current=Count(item),total=current+amount;
        if(total>SourceBagPocketRules133.Maximum)
        {
            if(SourceBagPocketRules133.SingleStack(pocket)||used==capacity)return false;
            throw new NotSupportedException("Source ordinary bag needs multiple physical stacks; no count changed.");
        }
        return current>0||used<capacity;
    }
    private static InventoryState RestoreSource133(InventoryCheckpoint104 checkpoint)
    {
        if(checkpoint.SourcePocketProfile133!=SourceBagPocketRules133.Fingerprint||checkpoint.DistinctItemCapacity!=DefaultDistinctItemCapacity||checkpoint.Items is null)
            throw new InvalidDataException("Source bag checkpoint profile is missing or differs.");
        var inventory=CreateSourcePockets133();
        foreach(var (item,count) in checkpoint.Items)
        {
            if(count==0||count>SourceBagPocketRules133.Maximum)throw new InvalidDataException("Source single-stack checkpoint quantity is invalid.");
            if(!inventory.TryAdd(item,count))throw new InvalidDataException("Source pocket checkpoint capacity is invalid.");
        }
        return inventory;
    }
}
