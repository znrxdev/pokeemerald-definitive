using System.Text.Json;
using Emerald.Core;
namespace Emerald.Battle;

/// <summary>Reviewed rows sharing damage, stat and recovery handlers; flags retain partial interaction provenance.</summary>
public static class SourceDirectMoveCatalog
{
    public sealed record Row(ushort Id,string Identifier,string Name,ushort Power,byte Accuracy,byte Pp,string Type,string Category,int Priority,string Target,int CriticalStage,bool AlwaysCritical,string[] InteractionFlags,SecondaryEffectData[]? SecondaryEffects=null,string PrimaryEffect="EFFECT_HIT",byte DrainPercent=0,bool RequiresRecharge=false,PrimaryStatusCondition? Status=null,ushort FixedHpDamage=0);
    private sealed record Document(int Schema, int Generation, Row[] Moves, Dictionary<string, string> SourceHashes,
        string SourcePlanSha256, Dictionary<string, ushort>? NonlethalUnsupportedAbilities = null,
        Document[]? Supplements = null);

    private static readonly Document Data = Load();
    internal static IReadOnlyList<Row> SupplementRows { get; } = ReadSupplements(Data);
    public static IReadOnlyList<Row> Rows { get; } = Array.AsReadOnly(Data.Moves.Concat(SupplementRows).ToArray());

    private static readonly HashSet<MoveId> StatMoves=Rows.Where(r=>r.PrimaryEffect=="EFFECT_STAT_CHANGE").Select(r=>(MoveId)r.Id).ToHashSet();
    public static bool IsPrimaryStatChange(MoveId move)=>StatMoves.Contains(move);
    private static readonly HashSet<MoveId> SelfRecoveryMoves=Rows.Where(r=>r.PrimaryEffect is "EFFECT_RESTORE_HP" or "EFFECT_SOFTBOILED" or
        "EFFECT_MORNING_SUN" or "EFFECT_SYNTHESIS" or "EFFECT_MOONLIGHT").Select(r=>(MoveId)r.Id).ToHashSet();
    private static readonly HashSet<MoveId> TargetedRecoveryMoves = Rows.Where(row => row.PrimaryEffect == "EFFECT_HEAL_PULSE")
        .Select(row => (MoveId)row.Id).ToHashSet();
    public static bool IsHpRecovery(MoveId move) => IsSelfRecovery(move) || IsTargetedHpRecovery(move);
    internal static bool IsSelfRecovery(MoveId move) => SelfRecoveryMoves.Contains(move);
    public static bool IsTargetedHpRecovery(MoveId move) => TargetedRecoveryMoves.Contains(move);
    private static readonly HashSet<MoveId> NonlethalMoves=Rows.Where(r=>r.PrimaryEffect=="EFFECT_FALSE_SWIPE").Select(r=>(MoveId)r.Id).ToHashSet();
    public static bool IsNonlethalDamage(MoveId move)=>NonlethalMoves.Contains(move);
    private static readonly HashSet<MoveId> MixedDefendingStatMoves=Rows.Where(r=>r.PrimaryEffect=="EFFECT_PSYSHOCK").Select(r=>(MoveId)r.Id).ToHashSet();
    public static bool HasMixedDefendingStat(MoveId move)=>MixedDefendingStatMoves.Contains(move);
    public static Stat DefendingStat(MoveData move)=>move.Category==MoveCategory.Physical||HasMixedDefendingStat(move.Id)?Stat.Defense:Stat.SpecialDefense;
    private static readonly HashSet<MoveId> TargetAttackMoves=Rows.Where(r=>r.PrimaryEffect=="EFFECT_FOUL_PLAY").Select(r=>(MoveId)r.Id).ToHashSet();
    private static readonly HashSet<MoveId> UserDefenseAttackMoves=Rows.Where(r=>r.PrimaryEffect=="EFFECT_BODY_PRESS").Select(r=>(MoveId)r.Id).ToHashSet();
    public static bool UsesTargetAttack(MoveId move)=>TargetAttackMoves.Contains(move);
    public static bool HasNonstandardAttackingStat(MoveId move)=>UsesTargetAttack(move)||UserDefenseAttackMoves.Contains(move);
    public static Stat AttackingStat(MoveData move)=>UserDefenseAttackMoves.Contains(move.Id)?Stat.Defense:move.Category==MoveCategory.Physical?Stat.Attack:Stat.SpecialAttack;
    public static bool NonlethalAbilityUnsupported(ushort ability)=>Data.NonlethalUnsupportedAbilities?.Values.Contains(ability)==true;

    private static Document Load()
    {
        using var stream = BattleResources.Open("direct-moves.json");
        var data = JsonSerializer.Deserialize<Document>(stream) ?? throw new InvalidDataException("Empty source direct move catalog.");
        ValidateProvenance(data);
        return data;
    }

    private static void ValidateProvenance(Document data)
    {
        if (data.Schema != 1 || data.Generation != 9 || data.SourcePlanSha256.Length != 64 ||
            data.SourceHashes.Count == 0 || data.SourceHashes.Values.Any(hash => hash.Length != 64))
            throw new InvalidDataException("Invalid direct move provenance.");
    }

    private static IReadOnlyList<Row> ReadSupplements(Document data)
    {
        // Each source projection has its own fingerprint and a fixed position in the fallback tables.
        if (data.Supplements is not { Length: 3 } projections)
            throw new InvalidDataException("Missing direct move projections.");
        MoveId[] expected = [MoveId.Gust, MoveId.Snarl, MoveId.Pursuit];
        for (int index = 0; index < projections.Length; index++)
        {
            var projection = projections[index];
            ValidateProvenance(projection);
            bool pursuit = expected[index] == MoveId.Pursuit;
            if (projection.Moves is not [var row] || row.Id != (ushort)expected[index] ||
                row.PrimaryEffect != (pursuit ? "EFFECT_PURSUIT" : "EFFECT_HIT") || row.Power == 0 ||
                row.CriticalStage is < 0 or > 4 ||
                row.Category != (pursuit ? "DAMAGE_CATEGORY_PHYSICAL" : "DAMAGE_CATEGORY_SPECIAL"))
                throw new InvalidDataException("Unreviewed source move supplement.");
        }

        var added = projections.SelectMany(projection => projection.Moves)
            .Concat(AdditionalEffectMoves.Rows)
            // moves_info.h from the effective GEN9 source at e3ecd96adac04644.
            .Append(new((ushort)MoveId.FuryCutter, "MOVE_FURY_CUTTER", "Fury Cutter", 40, 95, 20,
                "TYPE_BUG", "DAMAGE_CATEGORY_PHYSICAL", 0, "TARGET_SELECTED", 0, false,
                ["makesContact", "slicingMove"], PrimaryEffect: "EFFECT_FURY_CUTTER"))
            .ToArray();
        var ids = data.Moves.Select(row => row.Id).ToHashSet();
        if (added.Any(row => !ids.Add(row.Id)))
            throw new InvalidDataException("Duplicate supplemental move.");
        return Array.AsReadOnly(added);
    }

    internal static MoveData Definition(Row row)=>new((MoveId)row.Id,row.Name,row.Power,row.Accuracy,row.Pp,SourcePokemonData.ParseType(row.Type),row.Category switch{"DAMAGE_CATEGORY_PHYSICAL"=>MoveCategory.Physical,"DAMAGE_CATEGORY_SPECIAL"=>MoveCategory.Special,"DAMAGE_CATEGORY_STATUS"=>MoveCategory.Status,_=>throw new NotSupportedException("Unimported move category.")},Effect:row.Status,DrainPercent:row.DrainPercent,SecondaryEffects:row.SecondaryEffects,SoundBased:row.InteractionFlags.Contains("soundMove"),RequiresRecharge:row.RequiresRecharge,FixedHpDamage:row.FixedHpDamage);
}
