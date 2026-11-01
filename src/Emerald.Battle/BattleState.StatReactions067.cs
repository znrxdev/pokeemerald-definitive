using Emerald.Core;
namespace Emerald.Battle;

public sealed record StatReaction067(int Actor,int Target,ushort Ability,Stat? TriggerStat,AccuracyStat? TriggerAccuracy,byte TriggerBefore,byte TriggerAfter,SecondaryStatResult Change);
public sealed partial class BattleState
{
    private IReadOnlyList<StatReaction067>? ResolveStatReaction067(int actor,int target,SecondaryStatResult trigger,bool intimidate=false,bool stickyWeb=false)
    {
        if((actor&1)==(target&1)&&!stickyWeb||_participants[target].Hp==0)return null;
        var recipient=_participants[target];
        bool guardDog=intimidate&&recipient.Pokemon.AbilityId==SourceEntryRules067.GuardDogAbility&&trigger.Failure==SecondaryEffectFailure.AbilityBlocked&&trigger.Before>BattleStages.Min;
        if(!guardDog&&trigger.After>=trigger.Before)return null;
        var rule=SourceStatReactionRules067.Lookup(recipient.Pokemon.AbilityId,intimidate);if(!guardDog&&rule is null)return null;
        var stat=guardDog?Stat.Attack:Enum.Parse<Stat>(rule!.Stat);byte before=recipient.Stages[stat];
        if(!guardDog&&rule!.SkipAtCap&&before==BattleStages.Max)return null;
        // Source second stat queue. This is a self increase and cannot recursively
        // become another opponent loss, action, PP cost or random selector.
        var change=SourceStatRules067.Resolve(new(stat,guardDog?(sbyte)-trigger.Delta:rule!.Delta),before,recipient.Pokemon.AbilityId,recipient.HeldItem,true);
        recipient.Stages[stat]=change.After;
        return Array.AsReadOnly(new[]{new StatReaction067(actor,target,recipient.Pokemon.AbilityId,trigger.Stat,trigger.Accuracy,trigger.Before,trigger.After,change)});
    }
}
