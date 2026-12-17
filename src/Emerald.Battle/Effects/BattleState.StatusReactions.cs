using Emerald.Core;
namespace Emerald.Battle;

public sealed record SynchronizeReaction(int Actor,int Target,PrimaryStatusCondition Condition,StatusApplicationResult Result,string Origin,bool RecipientFainted,Sfc32State Before,Sfc32State After);

public sealed partial class BattleState
{
    private readonly List<SynchronizeReaction> _synchronizeReactions=[];

    private bool StatusImmunity(int recipient,PrimaryStatusCondition condition)
    {
        var member=_participants[recipient];var types=member.Types;
        return SourceSecondaryRules.StatusImmune(condition,member.Pokemon.AbilityId)
            ||_participants.Where((p,id)=>p.Hp>0&&(id&1)==(recipient&1)).Any(p=>p.Pokemon.AbilityId==SourceHazardRules.Ability("ABILITY_FLOWER_VEIL")&&types.Contains(PokemonType.Grass)
                ||(condition is PrimaryStatusCondition.Poison or PrimaryStatusCondition.ToxicPoison)&&p.Pokemon.AbilityId==SourceHazardRules.Ability("ABILITY_PASTEL_VEIL"));
    }

    private StatusApplicationResult ApplyNonvolatileStatus(int source,int recipient,PrimaryStatusCondition condition,ref Sfc32Random random,string origin)
    {
        var member=_participants[recipient];var types=member.Types;
        var result=member.Status.TryApply(condition,types[0],ref random,types.Count>1?types[1]:null,StatusImmunity(recipient,condition),SourceSecondaryRules.BypassesPoisonType(_participants[source].Pokemon.AbilityId,condition));
        if (result.Applied && condition is PrimaryStatusCondition.Sleep or PrimaryStatusCondition.Freeze)
            member.Volatile.FuryCutterHits = 0;
        if(result.Applied&&source!=recipient&&SourceContactRules.Synchronizable(condition)
            &&member.Pokemon.AbilityId==SourceContactRules.Ability("ABILITY_SYNCHRONIZE"))
        {
            var reflected=_participants[source];var targetTypes=reflected.Types;var before=random.Capture();
            // Native SET_STATUS state suppresses recursive Synchronize. Do not
            // invent a life check: a just-fainted donor is cleared later by the
            // existing faint boundary, after this transient ability event.
            var status=reflected.Status.TryApply(condition,targetTypes[0],ref random,targetTypes.Count>1?targetTypes[1]:null,StatusImmunity(source,condition));
            _synchronizeReactions.Add(new(recipient,source,condition,status,origin,reflected.Hp==0,before,random.Capture()));
        }
        return result;
    }
}
