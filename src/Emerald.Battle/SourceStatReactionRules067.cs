using System.Text.Json;
using Emerald.Core;
namespace Emerald.Battle;

public sealed record SourceStatReaction067(ushort Ability,string Symbol,string Stat,sbyte Delta,bool IntimidateOnly,bool SkipAtCap);
public static class SourceStatReactionRules067
{
    private sealed record Profile(int Schema,int Generation,SourceStatReaction067[] Reactions);
    private static readonly IReadOnlyDictionary<ushort,SourceStatReaction067> Rows=Load();
    private static IReadOnlyDictionary<ushort,SourceStatReaction067> Load()
    {
        using var stream=typeof(SourceStatReactionRules067).Assembly.GetManifestResourceStream("Emerald.Battle.Data.stat-reactions-067.json")!;
        var data=JsonSerializer.Deserialize<Profile>(stream)!;
        if(data.Schema!=1||data.Generation!=9||data.Reactions.Length!=3||data.Reactions.Any(r=>r.Delta is <1 or >2||!Enum.TryParse<Stat>(r.Stat,out _)))throw new InvalidDataException("Unreviewed source stat-reaction profile.");
        return data.Reactions.ToDictionary(r=>r.Ability);
    }
    public static SourceStatReaction067? Lookup(ushort ability,bool intimidate)
        =>Rows.TryGetValue(ability,out var rule)&&(!rule.IntimidateOnly||intimidate)?rule:null;
}
