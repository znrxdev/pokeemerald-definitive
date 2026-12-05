using System.Text.Json;
using Emerald.Core;
namespace Emerald.Battle;

/// <summary>Reviewed rows sharing damage, stat and recovery handlers; flags retain partial interaction provenance.</summary>
public static class SourceDirectMoveCatalog067
{
    public sealed record Row(ushort Id,string Identifier,string Name,ushort Power,byte Accuracy,byte Pp,string Type,string Category,int Priority,string Target,int CriticalStage,bool AlwaysCritical,string[] InteractionFlags,SecondaryEffectData[]? SecondaryEffects=null,string PrimaryEffect="EFFECT_HIT",byte DrainPercent=0,bool RequiresRecharge=false,PrimaryStatusCondition? Status=null,ushort FixedHpDamage=0);
    private sealed record Document(int Schema,int Generation,Row[] Moves,Dictionary<string,string> SourceHashes,string SourcePlanSha256,Dictionary<string,ushort>? NonlethalUnsupportedAbilities=null);
    private static readonly Document Data=Load();
    public static IReadOnlyList<Row> Rows {get;}=Array.AsReadOnly(Data.Moves);
    private static readonly HashSet<MoveId> StatMoves=Data.Moves.Where(r=>r.PrimaryEffect=="EFFECT_STAT_CHANGE").Select(r=>(MoveId)r.Id).ToHashSet();
    public static bool IsPrimaryStatChange(MoveId move)=>StatMoves.Contains(move);
    private static readonly HashSet<MoveId> SelfRecoveryMoves=Data.Moves.Where(r=>r.PrimaryEffect is "EFFECT_RESTORE_HP" or "EFFECT_SOFTBOILED" or
        "EFFECT_MORNING_SUN" or "EFFECT_SYNTHESIS" or "EFFECT_MOONLIGHT").Select(r=>(MoveId)r.Id).ToHashSet();
    private static readonly HashSet<MoveId> TargetedRecoveryMoves = Data.Moves.Where(row => row.PrimaryEffect == "EFFECT_HEAL_PULSE")
        .Select(row => (MoveId)row.Id).ToHashSet();
    public static bool IsHpRecovery(MoveId move) => IsSelfRecovery(move) || IsTargetedHpRecovery(move);
    internal static bool IsSelfRecovery(MoveId move) => SelfRecoveryMoves.Contains(move);
    public static bool IsTargetedHpRecovery(MoveId move) => TargetedRecoveryMoves.Contains(move);
    private static readonly HashSet<MoveId> NonlethalMoves=Data.Moves.Where(r=>r.PrimaryEffect=="EFFECT_FALSE_SWIPE").Select(r=>(MoveId)r.Id).ToHashSet();
    public static bool IsNonlethalDamage(MoveId move)=>NonlethalMoves.Contains(move);
    private static readonly HashSet<MoveId> MixedDefendingStatMoves=Data.Moves.Where(r=>r.PrimaryEffect=="EFFECT_PSYSHOCK").Select(r=>(MoveId)r.Id).ToHashSet();
    public static bool HasMixedDefendingStat(MoveId move)=>MixedDefendingStatMoves.Contains(move);
    public static Stat DefendingStat(MoveData move)=>move.Category==MoveCategory.Physical||HasMixedDefendingStat(move.Id)?Stat.Defense:Stat.SpecialDefense;
    private static readonly HashSet<MoveId> TargetAttackMoves=Data.Moves.Where(r=>r.PrimaryEffect=="EFFECT_FOUL_PLAY").Select(r=>(MoveId)r.Id).ToHashSet();
    private static readonly HashSet<MoveId> UserDefenseAttackMoves=Data.Moves.Where(r=>r.PrimaryEffect=="EFFECT_BODY_PRESS").Select(r=>(MoveId)r.Id).ToHashSet();
    public static bool UsesTargetAttack(MoveId move)=>TargetAttackMoves.Contains(move);
    public static bool HasNonstandardAttackingStat(MoveId move)=>UsesTargetAttack(move)||UserDefenseAttackMoves.Contains(move);
    public static Stat AttackingStat(MoveData move)=>UserDefenseAttackMoves.Contains(move.Id)?Stat.Defense:move.Category==MoveCategory.Physical?Stat.Attack:Stat.SpecialAttack;
    public static bool NonlethalAbilityUnsupported(ushort ability)=>Data.NonlethalUnsupportedAbilities?.Values.Contains(ability)==true;
    private static Document Load()
    {
        using var stream=typeof(SourceDirectMoveCatalog067).Assembly.GetManifestResourceStream("Emerald.Battle.Data.direct-moves-067.json")??throw new InvalidDataException("Source direct move catalog missing.");
        var doc=JsonSerializer.Deserialize<Document>(stream)??throw new InvalidDataException("Empty source direct move catalog.");
        if(doc.Schema!=1||doc.Generation!=9||doc.SourcePlanSha256.Length!=64||doc.SourceHashes.Values.Any(h=>h.Length!=64))throw new InvalidDataException("Invalid direct move provenance.");
        var added = SourceMoveSupplement107.Rows.ToArray();
        if (added.Any(row => doc.Moves.Any(old => old.Id == row.Id))) throw new InvalidDataException("Duplicate supplemental move.");
        return doc with { Moves = doc.Moves.Concat(added).ToArray() };
    }
    internal static MoveData Definition(Row row)=>new((MoveId)row.Id,row.Name,row.Power,row.Accuracy,row.Pp,SourcePokemonData.ParseType(row.Type),row.Category switch{"DAMAGE_CATEGORY_PHYSICAL"=>MoveCategory.Physical,"DAMAGE_CATEGORY_SPECIAL"=>MoveCategory.Special,"DAMAGE_CATEGORY_STATUS"=>MoveCategory.Status,_=>throw new NotSupportedException("Unimported move category.")},Effect:row.Status,DrainPercent:row.DrainPercent,SecondaryEffects:row.SecondaryEffects,SoundBased:row.InteractionFlags.Contains("soundMove"),RequiresRecharge:row.RequiresRecharge,FixedHpDamage:row.FixedHpDamage);
}
