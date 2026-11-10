using System.Text.Json;
using System.Security.Cryptography;

namespace Emerald.Core;

/// <summary>Effective ordinary pocket capacities and item classification.</summary>
internal static class SourceBagPocketRules133
{
    private sealed record Row(ushort Id,string Pocket);
    private sealed record Profile(int Schema,ushort Maximum,Dictionary<string,int> Capacities,string[] SingleStackPockets,Row[] Items,Dictionary<string,string> SourceHashes);
    private sealed record Extension(int Schema,string BaseSha256,Row[] Items,Dictionary<string,string> SourceHashes);
    private sealed record BerryAlias(int Schema,string ParentFingerprint,Row[] Items,Dictionary<string,string> SourceHashes);
    private static readonly byte[] Bytes=Read();
    private static readonly Profile Data=Load();
    private static readonly byte[] ExtensionBytes=Read("bag-pockets-campaign-002.json");
    private static readonly Extension Additional=LoadExtension();
    private static readonly string BaseFingerprint=Convert.ToHexString(SHA256.HashData(Bytes));
    private static readonly string PreviousFingerprint=Convert.ToHexString(SHA256.HashData([..Bytes,..ExtensionBytes]));
    private static readonly byte[] BerryBytes=Read("bag-berry-alias-002.json");
    private static readonly BerryAlias BerryAdditional=LoadBerryAlias();
    private static readonly IReadOnlyDictionary<ushort,string> Pockets=Data.Items.Concat(Additional.Items).Concat(BerryAdditional.Items).ToDictionary(r=>r.Id,r=>r.Pocket);
    public static string Fingerprint {get;}=Convert.ToHexString(SHA256.HashData([..Bytes,..ExtensionBytes,..BerryBytes]));
    public static bool Accepts(InventoryCheckpoint104 checkpoint) =>
        checkpoint.SourcePocketProfile133==Fingerprint ||
        checkpoint.SourcePocketProfile133==PreviousFingerprint && checkpoint.Items is not null &&
        checkpoint.Items.Keys.Concat(checkpoint.SourceStacks008?.Select(row=>row.Item) ?? [])
            .All(item=>Data.Items.Concat(Additional.Items).Any(row=>row.Id==(ushort)item)) ||
        checkpoint.SourcePocketProfile133==BaseFingerprint && checkpoint.Items is not null &&
        checkpoint.Items.Keys.Concat(checkpoint.SourceStacks008?.Select(row=>row.Item) ?? [])
            .All(item=>Data.Items.Any(row=>row.Id==(ushort)item));
    public static ushort Maximum=>Data.Maximum;
    public static int Capacity(string pocket)=>Data.Capacities[pocket];
    public static bool SingleStack(string pocket)=>Data.SingleStackPockets.Contains(pocket,StringComparer.Ordinal);
    public static string Pocket(ItemId item)=>Pockets.TryGetValue((ushort)item,out var pocket)?pocket:throw new NotSupportedException("Source item pocket is not projected: "+(ushort)item);
    private static byte[] Read(string name="bag-pockets-133.json")
    {
        using var stream=typeof(InventoryState).Assembly.GetManifestResourceStream("Emerald.Core.Data."+name)??throw new InvalidDataException("Missing source bag profile.");
        using var memory=new MemoryStream();stream.CopyTo(memory);return memory.ToArray();
    }
    private static Extension LoadExtension()
    {
        var extension=JsonSerializer.Deserialize<Extension>(ExtensionBytes)??throw new InvalidDataException("Missing campaign bag extension.");
        if(extension.Schema!=1 || extension.BaseSha256!=Convert.ToHexString(SHA256.HashData(Bytes)) ||
            extension.Items.Length!=2 || extension.Items.Any(row=>Data.Items.Any(original=>original.Id==row.Id)) ||
            !extension.Items.SequenceEqual(new[]{new Row(120,"POCKET_KEY_ITEMS"),new Row(199,"POCKET_ITEMS")}) ||
            extension.SourceHashes.Count!=4 || extension.SourceHashes.Values.Any(hash=>hash.Length!=64))
            throw new InvalidDataException("Unreviewed campaign bag extension.");
        return extension;
    }
    private static BerryAlias LoadBerryAlias()
    {
        var alias=JsonSerializer.Deserialize<BerryAlias>(BerryBytes)??throw new InvalidDataException("Missing berry item alias contract.");
        if(alias.Schema!=1 || alias.ParentFingerprint!=PreviousFingerprint ||
            !alias.Items.SequenceEqual(new[]{new Row(514,"POCKET_BERRIES")}) ||
            alias.Items.Any(row=>Data.Items.Concat(Additional.Items).Any(original=>original.Id==row.Id)) ||
            alias.SourceHashes.Count!=3 || alias.SourceHashes.Values.Any(h=>h.Length!=64))
            throw new InvalidDataException("Unreviewed berry alias compatibility.");
        return alias;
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
    private readonly List<InventoryStack008> _sourceStacks008 = [];
    public bool RequiresStackSave008 { get; private set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool UsesSourcePockets133 {get;private init;}
    /// <summary>New explicit empty ordinary bag; never infer native slot state
    /// from a legacy bag. Metadata-only stored IDs do not acquire item effects.</summary>
    public static InventoryState CreateSourcePockets133()=>new(){UsesSourcePockets133=true};
    public void ReorderSourcePocket(string pocket, IReadOnlyList<ItemId> ordered)
    {
        if (!UsesSourcePockets133) throw new InvalidOperationException("This inventory does not have source pockets.");
        var stacks = _sourceStacks008.Where(stack => SourceBagPocketRules133.Pocket(stack.Item) == pocket).ToArray();
        if (stacks.Select(stack => stack.Item).Distinct().Count() != stacks.Length)
            throw new InvalidOperationException("Duplicate item piles require their physical slot permutation.");
        ReorderSourceStacks008(pocket, ordered.Select(item => Array.FindIndex(stacks, stack => stack.Item == item)).ToArray());
    }

    private bool CanAddSource133(ItemId item,ushort amount)
    {
        if((ushort)item==0)return false;
        string pocket=SourceBagPocketRules133.Pocket(item);
        if(amount==0)return true;
        return FreeSpaceForItem133(item) >= amount;
    }

    // Source BagPocket_GetFreeSpaceForItem. Incoming is retained for older
    // single-pile callers; purchases use a cloned preflight for exact slots.
    public int FreeSpaceForItem133(ItemId item, ItemId? incoming = null)
    {
        int current = Count(item);
        if (!UsesSourcePockets133)
        {
            int usedSlots = _counts.Count + (incoming is {} added && Count(added) == 0 ? 1 : 0);
            return current > 0 || usedSlots < DistinctItemCapacity ? ushort.MaxValue - current : 0;
        }

        string pocket = SourceBagPocketRules133.Pocket(item);
        int used = _sourceStacks008.Count(stack => SourceBagPocketRules133.Pocket(stack.Item) == pocket);
        if (incoming is {} addedItem && Count(addedItem) == 0 &&
            SourceBagPocketRules133.Pocket(addedItem) == pocket) used++;
        int empty = Math.Max(0, SourceBagPocketRules133.Capacity(pocket) - used);
        int maximum = SourceBagPocketRules133.Maximum;
        if (SourceBagPocketRules133.SingleStack(pocket))
            return current > 0 || empty > 0 ? maximum - current : 0;
        return empty * maximum + _sourceStacks008.Where(stack => stack.Item == item).Sum(stack => maximum - stack.Quantity);
    }
    private static InventoryState RestoreSource133(InventoryCheckpoint104 checkpoint)
    {
        if(!SourceBagPocketRules133.Accepts(checkpoint)||checkpoint.DistinctItemCapacity!=DefaultDistinctItemCapacity||checkpoint.Items is null)
            throw new InvalidDataException("Source bag checkpoint profile is missing or differs.");
        var inventory=CreateSourcePockets133();
        if (checkpoint.SourceStacks008 is {} physical)
        {
            inventory.RestoreStacks008(physical);
            if (!inventory.Snapshot().OrderBy(pair => pair.Key).SequenceEqual(checkpoint.Items.OrderBy(pair => pair.Key)))
                throw new InvalidDataException("Physical BAG stacks differ from their aggregate quantities.");
            inventory.RequiresStackSave008 = true;
            return inventory;
        }
        foreach(var (item,count) in checkpoint.Items)
        {
            if(count==0||count>SourceBagPocketRules133.Maximum)throw new InvalidDataException("Source single-stack checkpoint quantity is invalid.");
            if(!inventory.TryAdd(item,count))throw new InvalidDataException("Source pocket checkpoint capacity is invalid.");
        }
        return inventory;
    }
}
