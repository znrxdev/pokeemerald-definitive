using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle;
public sealed record StrikeCount067(int Count,string Reason,ushort? Sample,Sfc32State Before,Sfc32State After);
public static class SourceVariableStrikes067
{
    private sealed record Profile(int Schema,int Generation,int[] Weights,ushort LoadedDice,ushort SkillLink,int LoadedDiceMin,int LoadedDiceMax,ushort[] Moves);
    private static readonly Profile Data=Load();
    private static readonly HashSet<MoveId> Moves=Data.Moves.Select(id=>(MoveId)id).ToHashSet();
    private static Profile Load()
    {
        using var stream=typeof(SourceVariableStrikes067).Assembly.GetManifestResourceStream("Emerald.Battle.Data.variable-strikes-067.json")!;
        var d=JsonSerializer.Deserialize<Profile>(stream)!;
        if(d.Schema!=1||d.Generation!=9||!d.Weights.SequenceEqual(new[]{0,0,7,7,3,3})||d.LoadedDice!=(ushort)ItemId.LoadedDice||d.LoadedDiceMin!=4||d.LoadedDiceMax!=5||d.Moves.Length!=14)throw new InvalidDataException("Unreviewed variable strike profile.");return d;
    }
    public static bool Contains(MoveId move)=>Moves.Contains(move);
    public static bool SkipsLaterAccuracy(ushort ability,ItemId? item)=>ability==Data.SkillLink||item is{} held&&(ushort)held==Data.LoadedDice&&SourceEntryItemRules067.Active(ability);
    public static StrikeCount067 RollPopulation(ushort ability,ItemId? item,ref Sfc32Random random)
    {
        var before=random.Capture();int maximum=SourceFixedStrikes067.Count(MoveId.PopulationBomb);
        if(ability==Data.SkillLink)return new(maximum,"SkillLink",null,before,before);
        if(item is not{} held||(ushort)held!=Data.LoadedDice||!SourceEntryItemRules067.Active(ability))return new(maximum,"Fixed",null,before,before);
        ushort sample=random.Next16();return new(Data.LoadedDiceMin+(int)((uint)(maximum-Data.LoadedDiceMin+1)*sample>>16),"LoadedDice",sample,before,random.Capture());
    }
    public static StrikeCount067 Roll(ushort ability,ItemId? item,ref Sfc32Random random)
    {
        var before=random.Capture();
        if(ability==Data.SkillLink)return new(5,"SkillLink",null,before,before);
        ushort sample=random.Next16();
        if(item is{} held&&(ushort)held==Data.LoadedDice&&SourceEntryItemRules067.Active(ability))return new(Data.LoadedDiceMin+(int)(2u*sample>>16),"LoadedDice",sample,before,random.Capture());
        int bucket=(int)((uint)Data.Weights.Sum()*sample>>16),total=0;
        for(int count=0;count<Data.Weights.Length;count++){total+=Data.Weights[count];if(bucket<total)return new(count,"Weighted",sample,before,random.Capture());}
        throw new InvalidDataException("Invalid variable strike weight table.");
    }
}
