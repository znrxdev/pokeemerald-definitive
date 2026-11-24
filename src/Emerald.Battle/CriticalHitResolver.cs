using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle;

public sealed record CriticalHitContext(int MoveStage=0,int BonusStages=0,int HoldEffectStages=0,
 bool FocusEnergy=false,bool DragonCheer=false,bool AffectionBonus=false,bool SuperLuck=false,
 bool Always=false,bool LaserFocus=false,bool MercilessPoison=false,bool Armor=false,bool LuckyChant=false,
 bool SuppressedByBattle=false,bool SelfInflicted=false);
public readonly record struct CriticalHitResult(bool IsCritical,int Stage,int? Denominator,ushort? Sample,
 Sfc32State Before,Sfc32State After,string Reason);
public sealed record BattleCriticalOptions(bool FirstBattle=false,bool CatchTutorial=false,bool PokeDude=false)
{public bool Suppressed=>FirstBattle||CatchTutorial||PokeDude;}

public static class CriticalHitResolver
{
 public static CriticalHitResult Roll(CriticalHitContext context,ref Sfc32Random random)
 {
  if(context.MoveStage is <0 or >4||context.BonusStages is <0 or >4||context.HoldEffectStages is <0 or >2)
   throw new ArgumentOutOfRangeException(nameof(context));
  var before=random.Capture();
  if(context.SuppressedByBattle||context.SelfInflicted||context.LuckyChant)
   return new(false,0,null,null,before,before,"source battle/self/side suppression");
  bool always=context.Always||context.LaserFocus||context.MercilessPoison;
  int stage=Math.Min(4,context.MoveStage+context.BonusStages+context.HoldEffectStages+(context.FocusEnergy?2:0)+(context.DragonCheer?1:0)+(context.AffectionBonus?2:0)+(context.SuperLuck?1:0));
  if(context.Armor)return new(false,stage,null,null,before,before,"source armor ability");
  if(always)return new(true,stage,null,null,before,before,"source always-critical condition");
  int denominator=SourceCriticalRules.Denominator(stage);ushort sample=random.Next16();
  // RandomChance(tag,1,N) => RandomWeighted(N-1,1). The successful bucket is last.
  bool critical=((uint)denominator*sample>>16)>=(uint)(denominator-1);
  return new(critical,stage,denominator,sample,before,random.Capture(),"source weighted critical roll");
 }
 public static CriticalHitResult RollMove(MoveId move,PersistentPokemon attacker,PersistentPokemon defender,bool poisoned,
  BattleCriticalOptions options,ref Sfc32Random random,bool focusEnergy=false)
 {
  var rule=SourceCriticalRules.Move(move);
  return Roll(new(MoveStage:rule.Stage,Always:rule.Always,FocusEnergy:focusEnergy,
   SuperLuck:SourceCriticalRules.HasAbility(attacker.AbilityId,"ABILITY_SUPER_LUCK"),
   MercilessPoison:poisoned&&SourceCriticalRules.HasAbility(attacker.AbilityId,"ABILITY_MERCILESS"),
   Armor:SourceCriticalRules.HasAbility(defender.AbilityId,"ABILITY_BATTLE_ARMOR")||SourceCriticalRules.HasAbility(defender.AbilityId,"ABILITY_SHELL_ARMOR"),
   SuppressedByBattle:options.Suppressed),ref random);
 }
}
public static class SourceCriticalRules
{
 public sealed record MoveRule(ushort Id,string Identifier,int Stage,bool Always);
 private sealed record Document(int Schema,int Generation,int[] Denominators,MoveRule[] Moves,Dictionary<string,ushort> Abilities,Dictionary<string,string> SourceHashes,string SourcePlanSha256);
 private static readonly Document Data=Load();
 private static readonly IReadOnlyDictionary<MoveId,MoveRule> Moves=Data.Moves.ToDictionary(m=>(MoveId)m.Id);
 private static Document Load()
 {
  using var stream=typeof(SourceCriticalRules).Assembly.GetManifestResourceStream("Emerald.Battle.Data.critical-rules-065.json")??throw new InvalidDataException("Missing original critical rules.");
  var doc=JsonSerializer.Deserialize<Document>(stream)??throw new InvalidDataException("Empty critical rules.");
  doc = doc with { Moves = doc.Moves.Concat(SourceMoveSupplement107.Rows.Select(row => new MoveRule(row.Id,row.Identifier,row.CriticalStage,row.AlwaysCritical))).ToArray() };
  if(doc.Schema!=1||doc.Generation!=9||!doc.Denominators.SequenceEqual(new[]{24,8,2,1,1})||doc.SourcePlanSha256.Length!=64
   ||!doc.Moves.Select(m=>(MoveId)m.Id).Order().SequenceEqual(Enum.GetValues<MoveId>().Order())||doc.Moves.Any(m=>m.Stage is <0 or >4)
   ||doc.SourceHashes.Any(h=>h.Value.Length!=64)||new[]{"ABILITY_SUPER_LUCK","ABILITY_MERCILESS","ABILITY_BATTLE_ARMOR","ABILITY_SHELL_ARMOR"}.Any(k=>!doc.Abilities.ContainsKey(k)))
   throw new InvalidDataException("Unreviewed critical rules configuration.");
  return doc;
 }
 public static int Denominator(int stage)=>stage is >=0 and <=4?Data.Denominators[stage]:throw new ArgumentOutOfRangeException(nameof(stage));
 public static MoveRule Move(MoveId move)=>Moves.TryGetValue(move,out var value)?value:throw new NotSupportedException("Move critical rule is not verified: "+move);
 public static bool HasAbility(ushort ability,string symbol)=>Data.Abilities.TryGetValue(symbol,out var expected)?ability==expected:throw new NotSupportedException("Unverified critical ability: "+symbol);
}
