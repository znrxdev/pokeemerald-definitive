using Emerald.Core;

namespace Emerald.Battle;

public enum BidePhase : byte { Setup, Storing, Released, NoEnergy }

public sealed record BideAction(BidePhase Phase, uint StoredDamage, int? Target = null,
    ushort? TargetHpBefore = null, int? Blocker = null, ushort? BlockingAbility = null);

internal readonly record struct BideCharge(byte Turns, uint Damage, int LastAttacker);

public sealed partial class BattleState
{
    private const ushort QueenlyMajesty = 214, Dazzling = 219, ArmorTail = 296;

    private static void PreflightBide067(int actor, MoveId move, IReadOnlyList<BattleParticipant067> members)
    {
        if (move != MoveId.Bide) return;
        // These combinations require effective ability suppression or bypass
        // across both sides. Reject before consuming PP, damage, or RNG.
        if (members[actor].Pokemon.AbilityId is 104 or 163 or 164 ||
            members.Any(p => p.Hp > 0 && p.Pokemon.AbilityId == SourceRecoilRules067.Gas))
            throw new NotSupportedException("Bide under ability suppression or bypass requires source review.");
    }

    // Only a landed move contributes. Indirect HP changes use their own
    // callbacks: residual damage, recoil, self-confusion and items stay out.
    private void ApplyDirectDamage067(int actor, int target, uint damage)
    {
        var recipient = _participants[target];
        ushort loss = (ushort)Math.Min(damage, recipient.Hp);
        recipient.Hp -= loss;
        if (loss != 0 && recipient.Volatile.Bide is { } charge)
            recipient.Volatile.Bide = charge with { Damage = charge.Damage + loss, LastAttacker = actor };
    }

    private ActionResult ResolveBide067(bool player, ref Sfc32Random random)
    {
        int actor = player ? _attackerIndex : _defenderIndex;
        var state = _participants[actor].Volatile;
        if (state.Bide is not { } charge)
        {
            state.Bide = new(2, 0, -1);
            return new(true, true, MoveId.Bide, null, null) { Bide = new(BidePhase.Setup, 0) };
        }
        if (charge.Turns > 1)
        {
            state.Bide = charge with { Turns = (byte)(charge.Turns - 1) };
            return new(true, true, MoveId.Bide, null, null) { Bide = new(BidePhase.Storing, charge.Damage) };
        }

        state.Bide = null;
        if (charge.Damage == 0)
            return new(true, false, MoveId.Bide, null, null) { Bide = new(BidePhase.NoEnergy, 0) };

        int target = BideTarget067(actor, charge.LastAttacker, ref random);
        var defender = _participants[target];
        var release = new BideAction(BidePhase.Released, charge.Damage, target, defender.Hp);
        var failed = new ActionResult(true, false, MoveId.Bide, null, null) { Bide = release };
        if ((target & 1) != (actor & 1))
        {
            for (int side = target & 1; side < _participants.Length; side += 2)
            {
                var partner = _participants[side];
                if (partner.Hp > 0 && partner.Pokemon.AbilityId is QueenlyMajesty or Dazzling or ArmorTail)
                    return failed with { Bide = release with { Blocker = side, BlockingAbility = partner.Pokemon.AbilityId } };
            }
        }
        if (IsProtectedTarget067(MoveId.Bide, actor, target, retargeted: true))
            return failed with { BlockedByProtection = true };
        if (TypeEffectiveness.Multiplier(PokemonType.Normal, defender.Types) == 0)
            return failed with { Hit = true, Damage = new(0, 100, false, 0, random.State) };

        int previousTarget = _defenderIndex;
        if (IsDoubleBattle) _defenderIndex = target;
        try
        {
            return ExecuteSelectedDamage067(MoveCatalog.Get(MoveId.Bide), player, null,
                false, ref random, fixedDamage: charge.Damage * 2) with { Bide = release };
        }
        finally
        {
            _defenderIndex = previousTarget;
        }
    }

    private int BideTarget067(int actor, int lastAttacker, ref Sfc32Random random)
    {
        if (_participants[lastAttacker].Hp > 0) return lastAttacker;
        int leftFoe = (actor & 1) ^ 1;
        if (!IsDoubleBattle) return leftFoe;
        int rightFoe = leftFoe ^ 2;
        int chosen = random.Next16() < 32768 ? leftFoe : rightFoe;
        return _participants[chosen].Hp != 0 ? chosen : chosen ^ 2;
    }

    private (DamageResult Damage, CriticalHitResult? Critical, DamageSurvival067? Survival)
        PrepareFixedBideDamage067(uint amount, int target, ref Sfc32Random random)
    {
        var defender = _participants[target];
        var survival = SourceDamagePhaseRules067.AdjustLethal(amount, defender.Hp,
            defender.Pokemon.CalculateStats().Hp, defender.Pokemon.AbilityId, ref random, defender.Volatile.Endured);
        return (new(survival?.Adjusted ?? amount, 100, false, 1, random.State), null, survival);
    }
}
