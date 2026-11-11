using Emerald.Core;

namespace Emerald.Battle;

public sealed record BindingTurn067(int Actor, MoveId Move, ushort HpBefore, ushort HpAfter,
    bool Released = false, HpItemEvent097? Item = null);

public sealed partial class BattleState
{
    private SecondaryEffectResult ApplyBinding067(int binder, int bound, MoveId move, ref Sfc32Random random)
    {
        var target = _participants[bound];
        if (target.Volatile.Binding is not null)
            return new(SecondaryEffectKind.Binding, false, 0, 0, SecondaryEffectFailure.AlreadyAffected, null, 0, 0);

        // Effective B_BINDING_TURNS uses one RandomUniform(RNG_WRAP, 4, 5).
        byte turns = (byte)(4 + (random.Next16() >> 15));
        target.Volatile.Binding = (binder, move, turns);
        return new(SecondaryEffectKind.Binding, true, 0, 0, SecondaryEffectFailure.None, null, 0, turns);
    }

    private static bool BindingBlocksSwitch067(BattleParticipant067 participant) =>
        participant.Volatile.Binding is not null
        && !SpeciesCatalog.Get(participant.Pokemon.Species).Types.Contains(PokemonType.Ghost)
        && !((ushort?)participant.HeldItem == 490 && SourceEntryItemRules067.Active(participant.Pokemon.AbilityId));

    private void ClearBindingOnExit067(int actor)
    {
        _participants[actor].Volatile.Binding = null;
        foreach (var participant in _participants)
            if (participant.Volatile.Binding is { } binding && binding.Binder == actor)
                participant.Volatile.Binding = null;
    }

    private bool IsTerminalResidualKo067(int actor) => _participants[actor].Hp == 0
        && (IsDoubleBattle ? DoublesHpOutcome() != BattleStatus.AwaitingAction
            : !(ReserveAvailable002?.Invoke(actor == 0) ?? false));

    private IReadOnlyList<BindingTurn067>? ApplyEndTurnBinding067(IReadOnlyList<int> order)
    {
        List<BindingTurn067>? events = null;
        foreach (int actor in order)
        {
            var target = _participants[actor];
            if (target.Hp == 0 || target.Volatile.Binding is not { } binding) continue;
            ushort before = target.Hp;
            if (binding.Turns == 0)
            {
                target.Volatile.Binding = null;
                (events ??= []).Add(new(actor, binding.Move, before, before, Released: true));
                continue;
            }

            // The final damage tick still traps the battler until the next end turn.
            target.Volatile.Binding = (binding.Binder, binding.Move, (byte)(binding.Turns - 1));
            if (target.Pokemon.AbilityId == SourceHazardRules067.Ability("ABILITY_MAGIC_GUARD")) continue;

            int damage = Math.Max(1, target.Pokemon.CalculateStats().Hp / 8);
            target.Hp = (ushort)Math.Max(0, before - damage);
            ushort after = target.Hp;
            if (after == 0)
            {
                target.ClearPrimaryStatusOnFaint();
                ClearBindingOnExit067(actor);
            }

            bool terminal = IsTerminalResidualKo067(actor);
            var item = terminal ? null : ResolveHpItem097(actor, "BindingResidual");
            (events ??= []).Add(new(actor, binding.Move, before, after, Item: item));
            if (terminal) break;
        }
        return events?.AsReadOnly();
    }
}
