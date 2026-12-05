using Emerald.Core;
namespace Emerald.Battle;

public sealed record PrimaryStatTarget067(int Target,AccuracyResult? Accuracy,IReadOnlyList<SecondaryEffectResult> Effects,bool Protected=false,
    [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    StatusApplicationFailure PowderFailure=StatusApplicationFailure.None);

public sealed partial class BattleState
{
    private static bool IsGroupStatMove(MoveId move)=>SourceDirectMoveCatalog067.IsPrimaryStatChange(move)
        &&BattleSourceRules.Target(move) is "TARGET_BOTH" or "TARGET_USER_AND_ALLY";

    private StatusApplicationFailure StatPowderFailure(MoveId move, int target)
    {
        if (!SourceMoveSupplement107.Flag(move, "powderMove")) return StatusApplicationFailure.None;
        var recipient = _participants[target];
        return SourcePrimaryStatusRules067.PowderFailure(recipient.Pokemon, recipient.HeldItem, recipient.Types);
    }

    // Execute has already handled the actor's cancelers, PP and last-move once.
    // Source stat phases: preflight every recipient, accuracy in absolute battler
    // order, then application in attacker-relative slot order (self/ally/left/right).
    private ActionResult ExecuteGroupStatAction(MoveData data,ref Sfc32Random random)
    {
        int actor=_attackerIndex,previousTarget=_defenderIndex;
        bool allies=BattleSourceRules.Target(data.Id)=="TARGET_USER_AND_ALLY";
        int leftFoe=(actor&1)^1;
        int[] targets=new[]{actor,actor^2,leftFoe,leftFoe^2}.Where(id=>_participants[id].Hp>0&&((id&1)==(actor&1))==allies).ToArray();
        var previews=new Dictionary<int,SecondaryEffectResult[]>();
        var accuracy=new Dictionary<int,AccuracyResult>();
        var results=new List<PrimaryStatTarget067>();
        var protectedTargets=new HashSet<int>();
        var powderBlocked = new Dictionary<int, StatusApplicationFailure>();
        SecondaryEffectData Effect(SecondaryEffectData effect,int recipient)=>effect with{Self=recipient==actor};
        try
        {
            foreach(int id in targets)
            {
                _defenderIndex=id;
                if(IsProtectedTarget067(data.Id,actor,id)){protectedTargets.Add(id);continue;}
                if (StatPowderFailure(data.Id, id) is var powder && powder != StatusApplicationFailure.None)
                {
                    powderBlocked.Add(id, powder);
                    continue;
                }
                previews.Add(id,data.SecondaryEffects!.Select(e=>ResolveStatEffect(Effect(e,id),true,0,false)).ToArray());
            }
            foreach(int id in targets.Order())
            {
                if(protectedTargets.Contains(id) || powderBlocked.ContainsKey(id))continue;
                if(!previews[id].Any(e=>e.Applied))continue;
                accuracy.Add(id,RollAccuracy067(data,actor,id,ref random,id==actor));
            }
            foreach(int id in targets)
            {
                _defenderIndex=id;
                if(protectedTargets.Contains(id)){results.Add(new(id,null,[],true));continue;}
                if (powderBlocked.TryGetValue(id, out var powder))
                {
                    results.Add(new(id, null, [], PowderFailure: powder));
                    continue;
                }
                bool attempted=accuracy.TryGetValue(id,out var check);
                var effects=attempted&&!check.Hit?[]:data.SecondaryEffects!.Select(e=>ResolveStatEffect(Effect(e,id),true,0,true)).ToArray();
                results.Add(new(id,attempted?check:null,Array.AsReadOnly(effects)));
            }
        }
        finally{_defenderIndex=previousTarget;}
        LastSecondaryEffects=Array.AsReadOnly(results.SelectMany(r=>r.Effects).ToArray());
        LastMessage=LastSecondaryEffects.Any(e=>e.Applied)?$"{data.Name} changed stats":$"{data.Name} failed";
        return new(true,results.Any(r=>!r.Protected&&r.PowderFailure==StatusApplicationFailure.None&&
            (r.Accuracy is null||r.Accuracy.Value.Hit)),data.Id,null,null,SecondaryEffects:LastSecondaryEffects,PrimaryStatTargets:results.AsReadOnly(),BlockedByProtection:results.All(r=>r.Protected));
    }
}
