using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle;

public sealed record MoveRecoil(int Actor,int Target,int DamageBasis,int Percent,int Requested,ushort HpBefore,ushort HpAfter,string Reason);

public static class SourceRecoilRules
{
    private sealed record MoveRow(ushort Id,int Percent);
    private sealed record Profile(int Schema,int Generation,MoveRow[] Moves,Dictionary<string,ushort> PreventAbilities,Dictionary<string,ushort> UnsupportedAbilities);
    private static readonly Profile Data=Load();
    private static readonly IReadOnlyDictionary<MoveId,int> Percentages=Data.Moves.ToDictionary(m=>(MoveId)m.Id,m=>m.Percent);
    private static Profile Load()
    {
        using var stream=BattleResources.Open("recoil.json");
        var d=JsonSerializer.Deserialize<Profile>(stream)!;
        if(d.Schema!=1||d.Generation!=9||d.Moves.Length!=10||d.Moves.Any(m=>m.Percent is not(25 or 33 or 50)))throw new InvalidDataException("Unreviewed ordinary recoil profile.");
        return d;
    }
    public static bool Contains(MoveId move)=>Percentages.ContainsKey(move);
    public static int Percent(MoveId move)=>Percentages[move];
    public static string? PreventedBy(ushort ability)=>Data.PreventAbilities.FirstOrDefault(kv=>kv.Value==ability).Key;
    public static bool Unsupported(ushort ability)=>Data.UnsupportedAbilities.Values.Contains(ability)&&!SourcePowerRules.IsReckless(ability);
    public static ushort Gas=>Data.UnsupportedAbilities["NEUTRALIZING_GAS"];
}

public sealed partial class BattleState
{
    private void PreflightRecoil(int actor,MoveId move)
    {
        if(!SourceRecoilRules.Contains(move)&&!SourceCrashRules.Contains(move))return;
        if(SourceRecoilRules.Unsupported(_participants[actor].Pokemon.AbilityId)
            ||_participants.Any(p=>p.Hp>0&&p.Pokemon.AbilityId==SourceRecoilRules.Gas)
            ||_doublesReserves.SelectMany(side=>side).Any(p=>!p.IsFainted&&p.Pokemon.AbilityId==SourceRecoilRules.Gas))
            throw new NotSupportedException("Recoil power/type/suppression requires separate review; no command committed.");
    }
    private MoveRecoil? ApplyMoveRecoil(MoveId move,int actor,int target,int hpDamage)
    {
        if(!SourceRecoilRules.Contains(move))return null;
        var user=_participants[actor];int percent=SourceRecoilRules.Percent(move);ushort before=user.Hp;
        if(hpDamage==0)return new(actor,target,0,percent,0,before,before,"NoDamage");
        if(before==0)return new(actor,target,hpDamage,percent,0,0,0,"ActorFainted");
        if(SourceRecoilRules.PreventedBy(user.Pokemon.AbilityId) is{} ability)return new(actor,target,hpDamage,percent,0,before,before,ability);
        int requested=Math.Max(1,hpDamage*percent/100);
        user.Hp=(ushort)Math.Max(0,before-requested);
        return new(actor,target,hpDamage,percent,requested,before,user.Hp,"Applied");
    }
}
