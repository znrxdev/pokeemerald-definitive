using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle;

public sealed record CrashDamage067(int Actor,int Target,int Requested,ushort HpBefore,ushort HpAfter,string Reason);

public static class SourceCrashRules067
{
    private sealed record Profile(int Schema,int Generation,ushort[] Moves,int Divisor,ushort MagicGuard);
    private static readonly Profile Data=Load();
    private static Profile Load()
    {
        using var stream=typeof(SourceCrashRules067).Assembly.GetManifestResourceStream("Emerald.Battle.Data.crash-067.json")!;
        var d=JsonSerializer.Deserialize<Profile>(stream)!;
        if(d.Schema!=1||d.Generation!=9||d.Divisor!=2||d.MagicGuard!=98||!d.Moves.Order().SequenceEqual(new ushort[]{26,136}))throw new InvalidDataException("Unreviewed crash damage profile.");
        return d;
    }
    public static bool Contains(MoveId move)=>Data.Moves.Contains((ushort)move);
    public static bool Immune(ushort ability)=>ability==Data.MagicGuard;
    public static int Damage(ushort maxHp)=>Math.Max(1,maxHp/Data.Divisor);
}

public sealed partial class BattleState
{
    private ActionResult CompleteCrashPhase067(ActionResult action,bool player)
    {
        if(!action.Executed||action.Move is not{} move||!SourceCrashRules067.Contains(move))return action;
        string? failure=action.BlockedByProtection?"Protected":action.Damage is{TypeMultiplier:0}?"TypeImmune":action.Accuracy is{Hit:false}?"Miss":null;
        if(failure is null)return action;
        int actor=player?_attackerIndex:_defenderIndex,target=player?_defenderIndex:_attackerIndex;
        var user=_participants[actor];ushort before=user.Hp;
        if(before==0)return action;
        int requested=SourceCrashRules067.Damage(user.Pokemon.CalculateStats().Hp);
        bool immune=SourceCrashRules067.Immune(user.Pokemon.AbilityId);
        if(!immune)user.Hp=(ushort)Math.Max(0,before-requested);
        var outcome=CurrentHpOutcome();if(outcome!=BattleStatus.AwaitingAction)Status=outcome;
        return action with{Crash=new(actor,target,requested,before,user.Hp,immune?"MAGIC_GUARD":failure),RecoilHp=(ushort)(before-user.Hp)};
    }
}
