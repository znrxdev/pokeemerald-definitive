using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle;

public sealed record OrderPreparation067(int Actor,byte ItemParameter,byte ItemRoll,bool ItemRollPassed,byte AbilityRoll,bool AbilityRollPassed,bool QuickDrawActivated,bool QuickClawActivated,Sfc32State RandomAfter)
{
    public bool Quick=>QuickDrawActivated||QuickClawActivated;
}

/// <summary>SetActionsAndBattlersTurnOrder samples item parameter then Quick Draw
/// for each move participant, even when neither result can activate an effect.</summary>
public static class SourceTurnOrderRules067
{
    private sealed record Item(ushort Id,string Symbol,byte Parameter);
    private sealed record Profile(int Schema,int Generation,byte QuickDrawChance,ushort QuickDrawAbility,ushort QuickClawItem,Item[] Items);
    private sealed record BerryProfile(int Schema,int Generation,string BaseSha256,Item[] Items,Dictionary<string,string> SourceHashes);
    private static readonly Profile Data=Load();
    private static readonly IReadOnlyDictionary<ItemId,byte> Parameters=Data.Items.ToDictionary(i=>(ItemId)i.Id,i=>i.Parameter);
    private static Profile Load()
    {
        using var stream=typeof(SourceTurnOrderRules067).Assembly.GetManifestResourceStream("Emerald.Battle.Data.turn-order-067.json")!;
        using var original=new MemoryStream(); stream.CopyTo(original);
        var bytes=original.ToArray();
        var data=JsonSerializer.Deserialize<Profile>(bytes)??throw new InvalidDataException("Missing source order profile.");
        using var berryStream=typeof(SourceTurnOrderRules067).Assembly.GetManifestResourceStream("Emerald.Battle.Data.berry-turn-order-002.json")!;
        var berries=JsonSerializer.Deserialize<BerryProfile>(berryStream)??throw new InvalidDataException("Missing source berry order profile.");
        var expected=SourceBerryCatalog002.Berries.Select(b=>b.ItemId).Append((ushort)ItemId.WailmerPail).Order();
        if(data.Schema!=1 || data.Generation!=9 || berries.Schema!=1 || berries.Generation!=data.Generation ||
            !string.Equals(berries.BaseSha256,Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)),StringComparison.OrdinalIgnoreCase) ||
            !berries.Items.Select(i=>i.Id).SequenceEqual(expected) || berries.SourceHashes.Count<5 ||
            berries.SourceHashes.Values.Any(h=>h.Length!=64) || data.Items.Select(i=>i.Id).Distinct().Count()!=data.Items.Length)
            throw new InvalidDataException("Unreviewed source order profile.");
        var rows=data.Items.ToDictionary(i=>i.Id);
        foreach(var item in berries.Items)
        {
            if(rows.TryGetValue(item.Id,out var previous))
            {
                if(previous.Parameter!=item.Parameter || previous.Symbol!=item.Symbol)
                    throw new InvalidDataException("Berry order data disagrees with the existing source profile.");
            }
            else rows.Add(item.Id,item);
        }
        foreach (var item in SourcePowerRules067.TypePowerItems)
            rows.Add(item.Id, new(item.Id, item.Symbol, item.Parameter));
        // Expansion item entries have no hold-effect parameter for these items.
        rows.Add((ushort)ItemId.RareCandy, new((ushort)ItemId.RareCandy, "ITEM_RARE_CANDY", 0));
        rows.Add((ushort)ItemId.Manectite, new((ushort)ItemId.Manectite, "ITEM_MANECTITE", 0));
        rows.Add((ushort)ItemId.MegaRing, new((ushort)ItemId.MegaRing, "ITEM_MEGA_RING", 0));
        var required=Enum.GetValues<ItemId>().Select(id=>(ushort)id).Concat(expected).ToHashSet();
        if(!required.SetEquals(rows.Keys)) throw new InvalidDataException("Unreviewed source order identity.");
        return data with{Items=rows.Values.ToArray()};
    }
    public static byte Parameter(ItemId? item)=>item is{} id?Parameters[id]:(byte)0;
    public static OrderPreparation067 Prepare(int actor,ushort ability,ItemId? item,MoveId? move,ref Sfc32Random random)
    {
        byte parameter=Parameter(item),itemRoll=0;
        // Unlike the additional-effect convention, source RandomPercentage(0)
        // is false. It still short-circuits without drawing a random number.
        bool claw=parameter>0&&SecondaryEffectRules.ChancePasses(parameter,ref random,out itemRoll);
        bool draw=SecondaryEffectRules.ChancePasses(Data.QuickDrawChance,ref random,out byte abilityRoll);
        bool activated=move is{} chosen&&ability==Data.QuickDrawAbility&&MoveCatalog.Get(chosen).Category!=MoveCategory.Status&&draw;
        return new(actor,parameter,itemRoll,claw,abilityRoll,draw,activated,!activated&&move is not null&&item is{} held&&(ushort)held==Data.QuickClawItem&&claw,random.Capture());
    }
}
