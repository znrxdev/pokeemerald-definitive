using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle;

public sealed record MoveRecoil067(int Actor,int Target,int DamageBasis,int Percent,int Requested,ushort HpBefore,ushort HpAfter,string Reason);

public static class SourceRecoilRules067
{
    private sealed record MoveRow(ushort Id,int Percent);
    private sealed record Profile(int Schema,int Generation,MoveRow[] Moves,Dictionary<string,ushort> PreventAbilities,Dictionary<string,ushort> UnsupportedAbilities);
    private static readonly Profile Data=Load();
    private static readonly IReadOnlyDictionary<MoveId,int> Percentages=Data.Moves.ToDictionary(m=>(MoveId)m.Id,m=>m.Percent);
    private static Profile Load()
    {
        using var stream=typeof(SourceRecoilRules067).Assembly.GetManifestResourceStream("Emerald.Battle.Data.recoil-067.json")!;
        var d=JsonSerializer.Deserialize<Profile>(stream)!;
        if(d.Schema!=1||d.Generation!=9||d.Moves.Length!=10||d.Moves.Any(m=>m.Percent is not(25 or 33 or 50)))throw new InvalidDataException("Unreviewed ordinary recoil profile.");
        return d;
    }
    public static bool Contains(MoveId move)=>Percentages.ContainsKey(move);
    public static int Percent(MoveId move)=>Percentages[move];
    public static string? PreventedBy(ushort ability)=>Data.PreventAbilities.FirstOrDefault(kv=>kv.Value==ability).Key;
    public static bool Unsupported(ushort ability)=>Data.UnsupportedAbilities.Values.Contains(ability)&&!SourcePowerRules067.IsReckless(ability);
    public static ushort Gas=>Data.UnsupportedAbilities["NEUTRALIZING_GAS"];
}

public sealed partial class BattleState
{
    private void PreflightRecoil067(int actor,MoveId move)
    {
        if(!SourceRecoilRules067.Contains(move)&&!SourceCrashRules067.Contains(move))return;
        if(SourceRecoilRules067.Unsupported(_participants[actor].Pokemon.AbilityId)
            ||_participants.Any(p=>p.Hp>0&&p.Pokemon.AbilityId==SourceRecoilRules067.Gas)
            ||_doublesReserves.SelectMany(side=>side).Any(p=>!p.IsFainted&&p.Pokemon.AbilityId==SourceRecoilRules067.Gas))
            throw new NotSupportedException("Recoil power/type/suppression requires separate review; no command committed.");
    }
    private MoveRecoil067? ApplyMoveRecoil067(MoveId move,int actor,int target,int hpDamage)
    {
        if(!SourceRecoilRules067.Contains(move))return null;
        var user=_participants[actor];int percent=SourceRecoilRules067.Percent(move);ushort before=user.Hp;
        if(hpDamage==0)return new(actor,target,0,percent,0,before,before,"NoDamage");
        if(before==0)return new(actor,target,hpDamage,percent,0,0,0,"ActorFainted");
        if(SourceRecoilRules067.PreventedBy(user.Pokemon.AbilityId) is{} ability)return new(actor,target,hpDamage,percent,0,before,before,ability);
        int requested=Math.Max(1,hpDamage*percent/100);
        user.Hp=(ushort)Math.Max(0,before-requested);
        return new(actor,target,hpDamage,percent,requested,before,user.Hp,"Applied");
    }
}
