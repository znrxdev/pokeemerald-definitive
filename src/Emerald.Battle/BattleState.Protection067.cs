using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle;
public enum ProtectionMethod067:byte {None,Normal,WideGuard,QuickGuard,Endure}
public sealed record Protection067(int Actor,bool Success,byte UsesBefore,byte UsesAfter,int Denominator,ushort? Sample,string Reason,Sfc32State Before,Sfc32State After,ProtectionMethod067 Method=ProtectionMethod067.Normal,bool ConsecutiveFailureIgnored=false);
public static class SourceProtectionRules067
{
    private sealed record Flag(ushort Id,bool IgnoresProtect);
    private sealed record MethodRow(ushort Id,string Method,bool ConsecutiveAlwaysSucceeds);
    private sealed record Profile(int Schema,int Generation,int[] Denominators,ushort[] Moves,MethodRow[] Methods,Flag[] Flags,Dictionary<string,ushort> UnsupportedAbilities);
    private static readonly Profile Data=Load();
    private static readonly HashSet<MoveId> Moves=Data.Moves.Select(id=>(MoveId)id).ToHashSet();
    private static readonly IReadOnlyDictionary<MoveId,bool> Flags=Data.Flags.ToDictionary(f=>(MoveId)f.Id,f=>f.IgnoresProtect);
    private static readonly IReadOnlyDictionary<MoveId,MethodRow> Methods=Data.Methods.ToDictionary(m=>(MoveId)m.Id);
    private static Profile Load()
    {
        using var stream=typeof(SourceProtectionRules067).Assembly.GetManifestResourceStream("Emerald.Battle.Data.protect-067.json")!;var d=JsonSerializer.Deserialize<Profile>(stream)!;
        if(d.Schema!=1||d.Generation!=9||!d.Denominators.SequenceEqual(new[]{1,3,9,27})||d.Moves.Length!=5||d.Methods.Length!=5||!d.Moves.Order().SequenceEqual(d.Methods.Select(m=>m.Id).Order()))throw new InvalidDataException("Unreviewed Protect family profile.");return d;
    }
    public static bool Contains(MoveId move)=>Moves.Contains(move);
    public static int Denominator(byte uses)=>Data.Denominators[Math.Min(uses,(byte)(Data.Denominators.Length-1))];
    public static bool Ignores(MoveId move)=>Flags.TryGetValue(move,out bool ignores)?ignores:
        SourceMoveSupplement107.Find(move) is { } row?row.InteractionFlags.Contains("ignoresProtect"):
        throw new NotSupportedException("Protection flags require import for "+move);
    public static bool UnsupportedAbility(ushort ability)=>Data.UnsupportedAbilities.Values.Contains(ability);
    public static bool ConsecutiveAlwaysSucceeds(MoveId move)=>Methods[move].ConsecutiveAlwaysSucceeds;
    public static ProtectionMethod067 Method(MoveId move)=>Methods[move].Method switch
    {
        "PROTECT_NORMAL"=>ProtectionMethod067.Normal,
        "PROTECT_WIDE_GUARD"=>ProtectionMethod067.WideGuard,
        "PROTECT_QUICK_GUARD"=>ProtectionMethod067.QuickGuard,
        "ENDURE"=>ProtectionMethod067.Endure,
        _=>throw new InvalidDataException("Unreviewed protection method.")
    };
}
public sealed partial class BattleState
{
    private void PreflightProtection067(MoveId move)
    {
        bool present=_participants.Any(p=>p.Moves.Any(SourceProtectionRules067.Contains))||_doublesReserves.SelectMany(side=>side).Any(p=>p.Moves.Any(m=>SourceProtectionRules067.Contains((MoveId)m.MoveId)));
        if(!present)return;
        if(_participants.Any(p=>p.Hp>0&&SourceProtectionRules067.UnsupportedAbility(p.Pokemon.AbilityId))||_doublesReserves.SelectMany(side=>side).Any(p=>!p.IsFainted&&SourceProtectionRules067.UnsupportedAbility(p.Pokemon.AbilityId)))throw new NotSupportedException("Protection ability bypass/order requires source review; no move committed.");
    }
    // Source gProtectStructs belongs to a battle position, not to its Pokémon.
    // Side guards survive faint/switch at that position until turn-end cleanup.
    private readonly ProtectionMethod067[] _sideProtection067=new ProtectionMethod067[4];
    private void ClearProtectionTurn067()=>Array.Clear(_sideProtection067);
    private bool IsSideProtected067(int target,ProtectionMethod067 method)
        =>_sideProtection067[target]==method||(IsDoubleBattle&&_sideProtection067[target^2]==method);
    private bool IsProtectedTarget067(MoveId move,int actor,int target,bool retargeted = false)
    {
        if(actor==target)return false;
        string targets=retargeted ? "TARGET_SELECTED" : BattleSourceRules.Target(move);
        if(targets is "TARGET_USER" or "TARGET_OPPONENTS_FIELD" or "TARGET_ALL_BATTLERS")return false;
        bool ordinary=_participants[target].Volatile.Protected;
        bool wide=IsSideProtected067(target,ProtectionMethod067.WideGuard)&&targets is "TARGET_BOTH" or "TARGET_FOES_AND_ALLY";
        bool quick=IsSideProtected067(target,ProtectionMethod067.QuickGuard)&&BattleSourceRules.Priority(move)>0;
        return (ordinary||wide||quick)&&!SourceProtectionRules067.Ignores(move);
    }
    private ActionResult ExecuteProtection067(bool player,MoveId move,bool targetHasActed,IReadOnlySet<int>? acted,ref Sfc32Random random)
    {
        int actor=player?_attackerIndex:_defenderIndex;var v=_participants[actor].Volatile;byte uses=v.ConsecutiveProtectUses;int denominator=SourceProtectionRules067.Denominator(uses);var before=random.Capture();ushort? sample=null;
        bool later=IsDoubleBattle?_participants.Where((p,id)=>id!=actor&&p.Hp>0&&!(acted?.Contains(id)??false)).Any():!targetHasActed&&(player?OpponentHp:PlayerHp)>0;
        var method=SourceProtectionRules067.Method(move);
        bool success=later,ignored=false;
        if(later&&denominator>1)
        {
            sample=random.Next16();success=((uint)denominator*sample.Value>>16)==0;
            ignored=!success&&SourceProtectionRules067.ConsecutiveAlwaysSucceeds(move);
            success|=ignored;
        }
        v.CompleteProtection(success,method==ProtectionMethod067.Normal,method==ProtectionMethod067.Endure);
        bool team=method is ProtectionMethod067.WideGuard or ProtectionMethod067.QuickGuard;
        _sideProtection067[actor]=success&&team?method:ProtectionMethod067.None;
        var result=new Protection067(actor,success,uses,v.ConsecutiveProtectUses,denominator,sample,!later?"LastToMove":success?(team?"ProtectedSide":method==ProtectionMethod067.Endure?"Endured":"Protected"):"ConsecutiveFailure",before,random.Capture(),method,ignored);
        LastMessage=success?(team?"Protected its team":method==ProtectionMethod067.Endure?"Braced itself":"Protected itself"):"Protection failed";
        return new(true,success,move,null,null,Protection:result);
    }
}
