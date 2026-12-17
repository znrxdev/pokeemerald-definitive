using Emerald.Core;

namespace Emerald.Battle;

public sealed partial class BattleState
{
    private IReadOnlyList<MoveRecovery>? ApplyEndTurnResiduals(
        ref Sfc32Random random, out IReadOnlyList<BindingTurn>? bindingResiduals,
        out RainEndTurn? rainEndTurn, out IReadOnlyList<EndTurnAbility>? endTurnAbilities,
        out IReadOnlyList<int>? yawnSleep)
    {
        bool playerFirst = ActionOrderResolver.PlayerFirst(0, 0, BattlerSpeed(0), BattlerSpeed(1), _nextTieIndex ?? CurrentTurnTieIndex ?? 0);
        int[] order = playerFirst ? [0, 1] : [1, 0];
        rainEndTurn = ApplyEndTurnRain(order);
        endTurnAbilities = ApplyEndTurnAbilities(ref random);
        var aquaRingRecovery = ApplyEndTurnAquaRing(order);
        // Native residual dispatch is phase-first (poison then burn), and
        // speed-ordered inside each phase. A terminal team KO stops dispatch.
        bool terminal = false;
        foreach (bool poison in new[] { true, false })
        {
            foreach (int id in order)
            {
                var p = _participants[id];
                bool isPoison = p.Status.Condition is PrimaryStatusCondition.Poison or PrimaryStatusCondition.ToxicPoison;
                if (p.Hp == 0 || isPoison != poison || !poison && p.Status.Condition != PrimaryStatusCondition.Burn)
                    continue;
                ApplyStatusResidual(id);
                if (IsTerminalKnockout(id))
                {
                    terminal = true;
                    break;
                }
            }
            if (terminal)
                break;
        }
        bindingResiduals = terminal ? null : ApplyEndTurnBinding(order);
        yawnSleep = CurrentHpOutcome() == BattleStatus.AwaitingAction ? ApplyEndTurnYawn(order, ref random) : null;
        PlayerVolatile.ClearTurnEnd(PlayerMoves, PlayerPp);
        OpponentVolatile.ClearTurnEnd(OpponentPp.Keys, OpponentPp);
        ClearProtectionTurn();
        return aquaRingRecovery;
    }

    private void ApplyStatusResidual(int actor)
    {
        var p = _participants[actor];
        ushort maxHp = p.Pokemon.CalculateStats().Hp;
        int damage = p.Status.ProcessEndTurnAndAdvance(maxHp);
        if (damage == 0 || p.Pokemon.AbilityId == SourceHazardRules.Ability("ABILITY_MAGIC_GUARD"))
            return;
        if (p.Status.Condition is PrimaryStatusCondition.Poison or PrimaryStatusCondition.ToxicPoison
            && p.Pokemon.AbilityId == SourceHazardRules.Ability("ABILITY_POISON_HEAL"))
        {
            p.Hp = (ushort)Math.Min(maxHp, p.Hp + Math.Max(1, maxHp / 8));
            return;
        }
        if (p.Status.Condition == PrimaryStatusCondition.Burn && p.Pokemon.AbilityId == SourceHazardRules.Ability("ABILITY_HEATPROOF"))
            damage = Math.Max(1, damage / 2);
        p.Hp = (ushort)Math.Max(0, p.Hp - damage);
        p.ClearPrimaryStatusOnFaint();
        if (p.Hp == 0)
            ClearBindingOnExit(actor);
        ResolveHpItem(actor, "Residual");
    }
}
