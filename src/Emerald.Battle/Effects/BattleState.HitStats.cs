using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle;
public sealed record HitStatReaction(int Actor,int Target,ushort Ability,IReadOnlyList<SecondaryStatResult> Changes);
public static class SourceHitStatRules
{
    public sealed record Change(string Stat,sbyte Delta);
    public sealed record Rule(ushort Ability,string Symbol,string[] Types,bool PhysicalOnly,Change[] Changes);
    private sealed record Profile(int Schema,int Generation,Rule[] Reactions,Dictionary<string,ushort> UnsupportedModifiers);
    private static readonly Profile Data=Read();
    private static readonly IReadOnlyDictionary<ushort,Rule> Rules=Load();
    private static Profile Read()
    {
        using var stream=BattleResources.Open("hit-stats.json");var d=JsonSerializer.Deserialize<Profile>(stream)!;
        if(d.Schema!=1||d.Generation!=9||d.Reactions.Length!=5)throw new InvalidDataException("Unreviewed damage-stat profile.");return d;
    }
    private static IReadOnlyDictionary<ushort,Rule> Load()=>Data.Reactions.ToDictionary(r=>r.Ability);
    public static bool UnsupportedAbilityContext(ushort ability)=>Data.UnsupportedModifiers.Values.Contains(ability);
    public static bool Has(ushort ability)=>Rules.ContainsKey(ability);
    public static Rule? Lookup(ushort ability)=>Rules.GetValueOrDefault(ability);
    public static bool Matches(ushort ability,MoveData move)=>Lookup(ability) is{} rule&&(!rule.PhysicalOnly||move.Category==MoveCategory.Physical)&&(rule.Types.Length==0||rule.Types.Contains(move.Type.ToString()));
}
public sealed partial class BattleState
{
    private HitStatReaction? ApplyHitStatReaction(int actor,int target,MoveData move,ushort before,ushort after,bool damageHit=false)
    {
        var p=_participants[target];var rule=SourceHitStatRules.Lookup(p.Pokemon.AbilityId);
        if(rule is null||actor==target||after==0||after>before||after==before&&!damageHit||!SourceHitStatRules.Matches(p.Pokemon.AbilityId,move))return null;
        var modifiers=rule.Changes.Select(c=>new SecondaryStatModifier(Enum.Parse<Stat>(c.Stat),c.Delta)).ToArray();
        if(!modifiers.Any(m=>SourceStatRules.Resolve(m,p.Stages[m.Stat!.Value],p.Pokemon.AbilityId,p.HeldItem,true,availabilityCheck:true).After!=p.Stages[m.Stat.Value]))return null;
        var changes=new List<SecondaryStatResult>();
        foreach(var m in modifiers)
        {
            var stat=m.Stat!.Value;var change=SourceStatRules.Resolve(m,p.Stages[stat],p.Pokemon.AbilityId,p.HeldItem,true);p.Stages[stat]=change.After;changes.Add(change);
        }
        return new(actor,target,p.Pokemon.AbilityId,changes.AsReadOnly());
    }
    private static IReadOnlyList<StatItemEvent>? AggregateHitItems(IEnumerable<Strike> hits)
    {var events=hits.SelectMany(h=>h.Result.StatItems??[]).ToArray();return events.Length==0?null:events;}
    private static IReadOnlyList<HitStatReaction>? AggregateHitStats(IEnumerable<Strike> hits)
    {var events=hits.SelectMany(h=>h.Result.HitStats??[]).ToArray();return events.Length==0?null:events;}
}
