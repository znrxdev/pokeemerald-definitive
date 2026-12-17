using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle;

public static class SourceAccuracyRules
{
    private sealed record Profile(int Schema,int Generation,ushort NoGuard,ushort NeutralizingGas,bool AttackerOrTarget,byte BypassDraws,bool Breakable,bool Suppressible);
    private static readonly Profile Data=Load();
    private static Profile Load()
    {
        using var stream=BattleResources.Open("accuracy.json");
        var d=JsonSerializer.Deserialize<Profile>(stream)!;
        if(d.Schema!=1||d.Generation!=9||d.NoGuard!=99||d.NeutralizingGas!=256||!d.AttackerOrTarget||d.BypassDraws!=0||d.Breakable||!d.Suppressible)throw new InvalidDataException("Unreviewed ordinary accuracy profile.");return d;
    }
    public static ushort NoGuard=>Data.NoGuard;
    public static ushort NeutralizingGas=>Data.NeutralizingGas;
    public static bool Bypasses(ushort user,ushort target)=>user==NoGuard||target==NoGuard;
}

public sealed partial class BattleState
{
    private AccuracyResult RollAccuracy(MoveData move,int actor,int target,ref Sfc32Random random,bool alwaysHits=false)
    {
        var user=_participants[actor];var defender=_participants[target];
        if(alwaysHits || RainAffectsBattle && SourceMoveSupplement.Flag(move.Id, "alwaysHitsInRain") ||
            SourceAccuracyRules.Bypasses(user.Pokemon.AbilityId,defender.Pokemon.AbilityId))return new(100,0,true,random.State);
        return AccuracyCalculator.Roll(move, ref random,
            (sbyte)(user.AccuracyStages[AccuracyStat.Accuracy] - BattleStages.Default),
            (sbyte)(defender.AccuracyStages[AccuracyStat.Evasion] - BattleStages.Default),
            defender.HeldItem == ItemId.BrightPowder && defender.Pokemon.AbilityId != 103 ? 90 : 100,
            user.Pokemon.AbilityId == SourceSpeciesAbilityRules.CompoundEyes);
    }
    private static void PreflightAccuracyContext(IReadOnlyList<BattleParticipant> members)
    {
        if (members.Any(p => p.Hp > 0 && p.Pokemon.AbilityId == SourceTruantRules.Truant) &&
            members.Any(p => p.Hp > 0 && p.Pokemon.AbilityId == SourceAccuracyRules.NeutralizingGas))
            throw new NotSupportedException("Truant under ability suppression requires the ability-change phase.");
        if (members.Any(p => p.Hp > 0 && p.Pokemon.AbilityId == SourceShedSkinRules.Ability) &&
            members.Any(p => p.Hp > 0 && p.Pokemon.AbilityId == SourceAccuracyRules.NeutralizingGas))
            throw new NotSupportedException("Shed Skin under field ability suppression is outside the reviewed ordinary phase; no state committed.");
        if(members.Any(p=>p.Hp>0&&p.HeldItem==ItemId.BrightPowder&&p.Pokemon.AbilityId==103)&&members.Any(p=>p.Hp>0&&p.Pokemon.AbilityId==SourceAccuracyRules.NeutralizingGas))
            throw new NotSupportedException("Evasion item under Klutz suppression requires source review; no entry committed.");
        if(members.Any(p=>p.Hp>0&&p.HeldItem==ItemId.PechaBerry&&(p.Status.Condition is PrimaryStatusCondition.Poison or PrimaryStatusCondition.ToxicPoison))
            ||members.Any(p=>p.Hp>0&&p.HeldItem==ItemId.PechaBerry)&&members.Any(p=>p.Hp>0&&p.Pokemon.AbilityId is 27 or 38))
            throw new NotSupportedException("Pecha status-cure/contact reaction is not integrated; no entry committed.");
        if(members.Any(p=>p.Hp>0&&p.Pokemon.AbilityId==SourceAccuracyRules.NoGuard)
            &&members.Any(p=>p.Hp>0&&p.Pokemon.AbilityId==SourceAccuracyRules.NeutralizingGas))
            throw new NotSupportedException("NoGuard under ability suppression requires source review; no state committed.");
        if (members.Any(p => p.Hp > 0 && p.Pokemon.AbilityId is SourceSpeciesAbilityRules.CompoundEyes
                or SourceSpeciesAbilityRules.Swarm or SourceSpeciesAbilityRules.Rivalry
                or SourceSpeciesAbilityRules.QuickFeet or SourceSpeciesAbilityRules.Moxie)
            && members.Any(p => p.Hp > 0 && p.Pokemon.AbilityId == SourceAccuracyRules.NeutralizingGas))
            throw new NotSupportedException("Evolution abilities under field suppression require their source callbacks.");
        if (members.Any(p => p.Hp > 0 && p.Pokemon.AbilityId == SourceSpeciesAbilityRules.Moxie)
            && members.Any(p => p.Hp > 0 && SourceEntryRules.CopiesPositiveStages(p.Pokemon.AbilityId, p.HeldItem)))
            throw new NotSupportedException("Move-end boost copying requires the stat reaction phase; no state committed.");
    }
}
