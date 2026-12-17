using System.Text.Json;
using Emerald.Core;
namespace Emerald.Battle;

public sealed record SourceStatReaction(ushort Ability,string Symbol,string Stat,sbyte Delta,bool IntimidateOnly,bool SkipAtCap);
public static class SourceStatReactionRules
{
    private sealed record Profile(int Schema,int Generation,SourceStatReaction[] Reactions);
    private static readonly IReadOnlyDictionary<ushort,SourceStatReaction> Rows=Load();
    private static IReadOnlyDictionary<ushort,SourceStatReaction> Load()
    {
        using var stream=BattleResources.Open("stat-reactions.json");
        var data=JsonSerializer.Deserialize<Profile>(stream)!;
        if(data.Schema!=1||data.Generation!=9||data.Reactions.Length!=3||data.Reactions.Any(r=>r.Delta is <1 or >2||!Enum.TryParse<Stat>(r.Stat,out _)))throw new InvalidDataException("Unreviewed source stat-reaction profile.");
        return data.Reactions.ToDictionary(r=>r.Ability);
    }
    public static SourceStatReaction? Lookup(ushort ability,bool intimidate)
        =>Rows.TryGetValue(ability,out var rule)&&(!rule.IntimidateOnly||intimidate)?rule:null;
}
