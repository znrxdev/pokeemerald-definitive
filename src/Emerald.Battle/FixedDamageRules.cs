using Emerald.Core;

namespace Emerald.Battle;

internal static class FixedDamageRules
{
    private enum Formula { None, Constant, Level, HalfCurrentHp, HpDifference, Psywave }

    internal static bool Applies(MoveData move) => Rule(move) != Formula.None;

    internal static bool FailsOnHp(MoveId move, ushort userHp, ushort targetHp) =>
        move == MoveId.Endeavor && userHp >= targetHp;

    internal static uint? Damage(MoveData move, ushort level, ushort? userHp, ushort? targetHp,
        bool randomize, ref Sfc32Random random)
    {
        return Rule(move) switch
        {
            Formula.Constant => move.FixedHpDamage,
            Formula.Level => level,
            Formula.HalfCurrentHp when targetHp is ushort hp => (uint)Math.Max(1, hp / 2),
            Formula.HpDifference when userHp is ushort user && targetHp is ushort target =>
                (uint)Math.Max(0, target - user),
            // The configured Gen 9 formula maps one source draw with modulo 101.
            // The deterministic damage preview uses the highest percentage.
            Formula.Psywave => (uint)Math.Max(1, level * (50 + (randomize ? random.Next16() % 101 : 100)) / 100),
            Formula.None => null,
            _ => throw new ArgumentException("This move's fixed damage needs current HP values."),
        };
    }

    private static Formula Rule(MoveData move) => move.FixedHpDamage > 0 ? Formula.Constant :
        SourceMoveSupplement107.Find(move.Id)?.PrimaryEffect switch
        {
            "EFFECT_LEVEL_DAMAGE" => Formula.Level,
            "EFFECT_FIXED_PERCENT_DAMAGE" => Formula.HalfCurrentHp,
            "EFFECT_ENDEAVOR" => Formula.HpDifference,
            "EFFECT_PSYWAVE" => Formula.Psywave,
            _ => Formula.None
        };
}
