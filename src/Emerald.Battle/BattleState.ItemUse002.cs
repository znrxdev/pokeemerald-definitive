using Emerald.Core;

namespace Emerald.Battle;

public sealed partial class BattleState
{
    internal SecondaryStatResult PreparePlayerStatItem002(ItemId item)
    {
        RequireSingles();
        if(Status!=BattleStatus.AwaitingAction)throw new InvalidOperationException("No item action is available.");
        var participant=_participants[0];
        Stat stat=BattleItemEffects.StatBoost(item)??throw new ArgumentException("No stat effect for this item.",nameof(item));
        var preview=SourceStatRules067.Resolve(new(stat,2),participant.Stages[stat],
            participant.Pokemon.AbilityId,participant.HeldItem,self:true,availabilityCheck:true);
        if(preview.Delta<0 && participant.HeldItem==ItemId.WhiteHerb &&
            SourceEntryItemRules067.Active(participant.Pokemon.AbilityId))
            throw new NotSupportedException("The X-item and White Herb reaction requires its own verified continuation; no item committed.");
        return preview;
    }

    internal void ApplyPlayerStatItem002(SecondaryStatResult prepared)
    {
        var participant=_participants[0];
        if(prepared.Stat is not {} stat || prepared.Failure!=SecondaryEffectFailure.None ||
            participant.Stages[stat]!=prepared.Before)
            throw new InvalidOperationException("The active stat changed after item preflight.");
        participant.Stages[stat]=prepared.After;
    }
}
