using Emerald.Core;

namespace Emerald.Battle;

public sealed partial class BattleState
{
    private static void PreflightSoak067(MoveId move, IReadOnlyList<BattleParticipant067> members)
    {
        if (move != MoveId.Soak && !members.Any(p => p.Volatile.Soaked)) return;
        // Reflection, suppression and form/type callbacks require their own
        // reviewed phase before changing a participant's effective battle types.
        if (members.Any(p => p.Hp > 0 && p.Pokemon.AbilityId is 16 or 59 or 87 or 114 or 122 or 156
                or 161 or 168 or 176 or 197 or 208 or 209 or 236 or 248 or 256))
            throw new NotSupportedException("Soak with reflection, redirection, type change or suppression requires source review; no command committed.");
    }

    private ActionResult ExecuteSoak067(bool player, AccuracyResult accuracy)
    {
        var target = player ? Target : Acting;
        bool applied = target.Pokemon.AbilityId is not (121 or 225)
            && !target.Types.All(type => type == PokemonType.Water);
        if (applied) target.Volatile.Soaked = true;
        return new(true,applied,MoveId.Soak,null,accuracy,SoakApplied:applied);
    }
}
