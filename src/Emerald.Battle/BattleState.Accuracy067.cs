using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle;

public static class SourceAccuracyRules067
{
    private sealed record Profile(int Schema,int Generation,ushort NoGuard,ushort NeutralizingGas,bool AttackerOrTarget,byte BypassDraws,bool Breakable,bool Suppressible);
    private static readonly Profile Data=Load();
    private static Profile Load()
    {
        using var stream=typeof(SourceAccuracyRules067).Assembly.GetManifestResourceStream("Emerald.Battle.Data.accuracy-067.json")!;
        var d=JsonSerializer.Deserialize<Profile>(stream)!;
        if(d.Schema!=1||d.Generation!=9||d.NoGuard!=99||d.NeutralizingGas!=256||!d.AttackerOrTarget||d.BypassDraws!=0||d.Breakable||!d.Suppressible)throw new InvalidDataException("Unreviewed ordinary accuracy profile.");return d;
    }
    public static ushort NoGuard=>Data.NoGuard;
    public static ushort NeutralizingGas=>Data.NeutralizingGas;
    public static bool Bypasses(ushort user,ushort target)=>user==NoGuard||target==NoGuard;
}

public sealed partial class BattleState
{
    private AccuracyResult RollAccuracy067(MoveData move,int actor,int target,ref Sfc32Random random,bool alwaysHits=false)
    {
        var user=_participants[actor];var defender=_participants[target];
        if(alwaysHits||SourceAccuracyRules067.Bypasses(user.Pokemon.AbilityId,defender.Pokemon.AbilityId))return new(100,0,true,random.State);
        return AccuracyCalculator.Roll(move,ref random,(sbyte)(user.AccuracyStages[AccuracyStat.Accuracy]-BattleStages.Default),(sbyte)(defender.AccuracyStages[AccuracyStat.Evasion]-BattleStages.Default));
    }
    private static void PreflightAccuracyContext067(IReadOnlyList<BattleParticipant067> members)
    {
        if(members.Any(p=>p.Hp>0&&p.Pokemon.AbilityId==SourceAccuracyRules067.NoGuard)
            &&members.Any(p=>p.Hp>0&&p.Pokemon.AbilityId==SourceAccuracyRules067.NeutralizingGas))
            throw new NotSupportedException("NoGuard under ability suppression requires source review; no state committed.");
    }
}
