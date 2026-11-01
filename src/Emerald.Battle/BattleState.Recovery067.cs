using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle;

public sealed record MoveRecovery067(int Actor,ushort HpBefore,ushort HpAfter,ushort Requested,ushort Restored,string Reason);
public static class SourceRecoveryRules067
{
    private sealed record Profile(int Schema,int Generation,int HealDivisor,int MinimumHeal,Dictionary<string,ushort> UnsupportedOrderAbilities);
    private static readonly Profile Data=Load();
    private static Profile Load()
    {
        using var stream=typeof(SourceRecoveryRules067).Assembly.GetManifestResourceStream("Emerald.Battle.Data.recovery-067.json")!;
        var d=JsonSerializer.Deserialize<Profile>(stream)!;
        if(d.Schema!=1||d.Generation!=9||d.HealDivisor!=2||d.MinimumHeal!=1||d.UnsupportedOrderAbilities.Count!=4)throw new InvalidDataException("Unreviewed recovery profile.");return d;
    }
    public static ushort Amount(ushort maximum)=>(ushort)Math.Max(Data.MinimumHeal,maximum/Data.HealDivisor);
    public static bool UnsupportedOrder(ushort ability)=>Data.UnsupportedOrderAbilities.Values.Contains(ability);
}
public sealed partial class BattleState
{
    private void PreflightRecovery067(int actor,MoveId move)
    {
        if(SourceDirectMoveCatalog067.IsHpRecovery(move)&&SourceRecoveryRules067.UnsupportedOrder(_participants[actor].Pokemon.AbilityId))
            throw new NotSupportedException("Recovery priority/order ability requires source review; no turn committed.");
    }
    private ActionResult ExecuteRecovery067(int actor,MoveId move)
    {
        var participant=_participants[actor];ushort before=participant.Hp,maximum=participant.Pokemon.CalculateStats().Hp,amount=SourceRecoveryRules067.Amount(maximum);
        participant.Hp=(ushort)Math.Min(maximum,before+amount);ushort restored=(ushort)(participant.Hp-before);
        var result=new MoveRecovery067(actor,before,participant.Hp,amount,restored,restored==0?"AlreadyAtFullHp":"Recovered");
        LastMessage=restored==0?"HP is already full":$"{participant.Pokemon.Species} recovered {restored} HP";
        return new(true,true,move,null,null,Recovery:result);
    }
}
