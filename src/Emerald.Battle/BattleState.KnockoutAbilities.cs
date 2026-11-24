using Emerald.Core;

namespace Emerald.Battle;

public sealed record KnockoutAbilityBoost(int Actor, ushort Ability, SecondaryStatResult Change);

public sealed partial class BattleState
{
    private ActionResult CompleteKnockoutAbility(ActionResult result, int actor, int target, ushort targetHpBefore)
    {
        var user = _participants[actor];
        if (!result.Executed || !result.Hit || user.Hp == 0 || user.Pokemon.AbilityId != SourceSpeciesAbilityRules110.Moxie)
            return result;

        // Count each battler hit by this move once, including an ally hit by spread damage.
        int knockouts = 0;
        if (result.SpreadTargets is { } spread)
            knockouts = spread.Count(hit => hit.HpBefore > 0 && hit.HpAfter == 0);
        else if (targetHpBefore > 0 && target != actor && _participants[target].Hp == 0 &&
            (result.Damage is { Damage: > 0 } || result.FixedStrikes is { HpDamage: > 0 }))
            knockouts = 1;
        if (knockouts == 0 || (IsDoubleBattle
            ? DoublesHpOutcome() != BattleStatus.AwaitingAction : IsTerminalKnockout067(target)))
            return result;

        var change = SourceStatRules067.Resolve(new(Stat.Attack, (sbyte)knockouts),
            user.Stages[Stat.Attack], user.Pokemon.AbilityId, user.HeldItem, self: true);
        if (change.After == change.Before) return result;

        user.Stages[Stat.Attack] = change.After;
        return result with { KnockoutBoost = new(actor, user.Pokemon.AbilityId, change) };
    }
}
