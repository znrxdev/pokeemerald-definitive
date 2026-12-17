using Emerald.Core;

namespace Emerald.Battle;

public sealed partial class BattleState
{
    private SecondaryEffectResult ResolveStatEffect(SecondaryEffectData effect, bool player, byte roll, bool apply)
    {
        var recipient = effect.Self ? (player ? Player : Opponent) : (player ? Opponent : Player);
        var held = effect.Self ? (player ? PlayerHeldItem : OpponentHeldItem) : (player ? OpponentHeldItem : PlayerHeldItem);
        var stages = effect.Self ? (player ? PlayerStages : OpponentStages) : (player ? OpponentStages : PlayerStages);
        var accuracy = effect.Self ? (player ? PlayerAccuracyStages : OpponentAccuracyStages) : (player ? OpponentAccuracyStages : PlayerAccuracyStages);
        IReadOnlyList<SecondaryStatModifier> modifiers = effect.Kind switch
        {
            SecondaryEffectKind.StatGroup => effect.Changes!,
            SecondaryEffectKind.StatStage => [new(effect.Stat, effect.Delta)],
            _ => [new(null, effect.Delta, AccuracyStat.Accuracy)]
        };
        var changes = new List<SecondaryStatResult>();
        var reactions = new List<StatReaction>();
        int actor = player ? _attackerIndex : _defenderIndex;
        int target = effect.Self ? actor : player ? _defenderIndex : _attackerIndex;
        foreach (var change in modifiers)
        {
            byte before = change.Stat is { } stat ? stages[stat] : accuracy[change.Accuracy!.Value];
            var result = SourceStatRules.Resolve(change, before, recipient.AbilityId, held, effect.Self, availabilityCheck: !apply);
            changes.Add(result);
            if (apply)
            {
                if (change.Stat is { } changed)
                    stages[changed] = result.After;
                else
                    accuracy[change.Accuracy!.Value] = result.After;
                if (ResolveStatReaction(actor, target, result) is { } response)
                    reactions.AddRange(response);
            }
        }
        bool applied = changes.Any(c => c.Before != c.After);
        var failure = applied ? SecondaryEffectFailure.None : changes.Select(c => c.Failure).FirstOrDefault(f => f != SecondaryEffectFailure.StageAtLimit, SecondaryEffectFailure.StageAtLimit);
        return new(effect.Kind, applied, effect.Chance, roll, failure, effect.Kind == SecondaryEffectKind.StatStage ? effect.Stat : null,
            effect.Kind == SecondaryEffectKind.StatGroup ? (sbyte)0 : changes[0].Delta, effect.Kind == SecondaryEffectKind.StatGroup ? (byte)0 : changes[0].After, changes.AsReadOnly(), reactions.Count == 0 ? null : reactions.AsReadOnly());
    }

    private List<SecondaryEffectResult> ApplySecondaryEffects(MoveData data, bool player, ref Sfc32Random random, bool targetHasActed)
    {
        var results = new List<SecondaryEffectResult>();
        if (data.SecondaryEffects is null || AdditionalEffectMoves.SheerForceApplies(data.Id, (player ? Player : Opponent).AbilityId))
            return results;

        foreach (var effect in data.SecondaryEffects)
        {
            int chance = SourceSecondaryRules.Chance(effect.Chance, (player ? Player : Opponent).AbilityId);
            if (!SecondaryEffectRules.ChancePasses(chance, ref random, out var roll))
            {
                results.Add(new(effect.Kind, false, effect.Chance, roll, SecondaryEffectFailure.ChanceMiss, effect.Kind == SecondaryEffectKind.StatStage ? effect.Stat : null, effect.Delta, 0));
                continue;
            }
            var recipient = effect.Self ? (player ? Player : Opponent) : (player ? Opponent : Player);
            ItemId? held = effect.Self ? (player ? PlayerHeldItem : OpponentHeldItem) : (player ? OpponentHeldItem : PlayerHeldItem);
            SecondaryEffectFailure? blocked = null;
            if (effect.Chance != 0 && !effect.Self)
            {
                if (SourceSecondaryRules.ShieldDust(recipient.AbilityId))
                    blocked = SecondaryEffectFailure.AbilityBlocked;
                else if (SourceSecondaryRules.CovertCloak(held) && SourceEntryItemRules.Active(recipient.AbilityId))
                    blocked = SecondaryEffectFailure.ItemBlocked;
            }
            if (blocked is null && (effect.Self ? (player ? PlayerHp : OpponentHp) : (player ? OpponentHp : PlayerHp)) == 0)
                blocked = SecondaryEffectFailure.RecipientFainted;
            if (blocked is null && effect.Kind == SecondaryEffectKind.Flinch && SourceSecondaryRules.InnerFocus(recipient.AbilityId))
                blocked = SecondaryEffectFailure.AbilityBlocked;
            if (blocked is { } reason)
            {
                results.Add(new(effect.Kind, false, effect.Chance, roll, reason, effect.Kind == SecondaryEffectKind.StatStage ? effect.Stat : null, effect.Delta, 0));
                continue;
            }
            if (effect.Kind is SecondaryEffectKind.StatGroup or SecondaryEffectKind.StatStage or SecondaryEffectKind.AccuracyStage)
            {
                var result = ResolveStatEffect(effect, player, roll, true);
                if (result.Applied)
                    LastMessage = $"{recipient.Species}'s stats changed";
                results.Add(result);
                continue;
            }

            if (effect.Kind == SecondaryEffectKind.Confusion)
            {
                int id = effect.Self ? (player ? _attackerIndex : _defenderIndex) : (player ? _defenderIndex : _attackerIndex);
                var confusionFailure = ConfusionFailure(id, data.Id);
                byte turns = 0;
                if (confusionFailure is null)
                {
                    turns = (byte)(2 + ((4u * random.Next16()) >> 16));
                    _participants[id].Volatile.TryApplyConfusion(turns);
                }
                results.Add(new(effect.Kind, confusionFailure is null, effect.Chance, roll, confusionFailure ?? SecondaryEffectFailure.None, null, 0, turns));
                continue;
            }
            if (effect.Kind == SecondaryEffectKind.Binding)
            {
                int binder = player ? _attackerIndex : _defenderIndex;
                int bound = player ? _defenderIndex : _attackerIndex;
                results.Add(ApplyBinding(binder, bound, data.Id, ref random));
                continue;
            }
            if (effect.Kind == SecondaryEffectKind.Flinch)
            {
                var targetVolatile = effect.Self
                    ? (player ? PlayerVolatile : OpponentVolatile)
                    : (player ? OpponentVolatile : PlayerVolatile);
                var applied = targetVolatile.TryApplyFlinch(targetHasActed);
                var flinchFailure = applied ? SecondaryEffectFailure.None
                    : targetHasActed ? SecondaryEffectFailure.TargetAlreadyActed : SecondaryEffectFailure.AlreadyAffected;
                if (applied)
                    LastMessage = $"{(effect.Self ? (player ? Player : Opponent) : (player ? Opponent : Player)).Species} flinched";
                results.Add(new(effect.Kind, applied, effect.Chance, roll, flinchFailure, null, effect.Delta, 0));
                continue;
            }

            var requested = SecondaryEffectRules.ToPrimaryStatus(effect.Kind);
            if (requested is null)
            {
                results.Add(new(effect.Kind, false, effect.Chance, roll, SecondaryEffectFailure.Unsupported, null, effect.Delta, 0));
                continue;
            }

            var target = effect.Self ? (player ? Player : Opponent) : (player ? Opponent : Player);
            int source = player ? _attackerIndex : _defenderIndex;
            int recipientId = effect.Self ? source : player ? _defenderIndex : _attackerIndex;
            var status = ApplyNonvolatileStatus(source, recipientId, requested.Value, ref random, "Additional");
            var failure = status.Applied ? SecondaryEffectFailure.None : status.Failure switch
            {
                StatusApplicationFailure.AlreadyAffected => SecondaryEffectFailure.AlreadyAffected,
                StatusApplicationFailure.TypeImmune => SecondaryEffectFailure.TypeImmune,
                StatusApplicationFailure.AbilityImmune => SecondaryEffectFailure.AbilityBlocked,
                _ => SecondaryEffectFailure.Unsupported,
            };
            if (status.Applied)
                LastMessage = $"{target.Species} became {requested.Value}";
            results.Add(new(effect.Kind, status.Applied, effect.Chance, roll, failure, null, effect.Delta, 0));
        }

        LastSecondaryEffects = results;
        return results;
    }
}
