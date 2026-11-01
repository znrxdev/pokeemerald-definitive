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
    private static readonly Profile Data=Load();
    private static readonly IReadOnlyDictionary<ItemId,byte> Parameters=Data.Items.ToDictionary(i=>(ItemId)i.Id,i=>i.Parameter);
    private static Profile Load()
    {
        using var stream=typeof(SourceTurnOrderRules067).Assembly.GetManifestResourceStream("Emerald.Battle.Data.turn-order-067.json")!;
        var data=JsonSerializer.Deserialize<Profile>(stream)!;
        if(data.Schema!=1||data.Generation!=9||!data.Items.Select(i=>(ItemId)i.Id).Order().SequenceEqual(Enum.GetValues<ItemId>().Order()))throw new InvalidDataException("Unreviewed source order profile.");return data;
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
