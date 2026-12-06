using Emerald.Core;

namespace Emerald.Battle;

public sealed partial class BattleState
{
    private ActionResult ExecuteYawn(int target, AccuracyResult accuracy)
    {
        var recipient = _participants[target];
        bool applied = recipient.Volatile.YawnTurns == 0 &&
            recipient.Status.Condition == PrimaryStatusCondition.None &&
            !StatusImmunity067(target, PrimaryStatusCondition.Sleep);
        if (applied) recipient.Volatile.YawnTurns = 2;
        LastMessage = applied ? $"{recipient.Pokemon.Species} grew drowsy!" : "But it failed!";
        return new(true, applied, MoveId.Yawn, null, accuracy) { YawnStarted = applied };
    }

    private IReadOnlyList<int>? ApplyEndTurnYawn(IEnumerable<int> order, ref Sfc32Random random)
    {
        List<int>? fellAsleep = null;
        foreach (int actor in order)
        {
            var member = _participants[actor];
            if (member.Hp == 0 || member.Volatile.YawnTurns == 0 ||
                --member.Volatile.YawnTurns != 0) continue;

            var types = member.Types;
            var sleep = member.Status.TryApply(PrimaryStatusCondition.Sleep, types[0], ref random,
                types.Count > 1 ? types[1] : null, StatusImmunity067(actor, PrimaryStatusCondition.Sleep));
            if (sleep.Applied) (fellAsleep ??= []).Add(actor);
        }
        return fellAsleep?.AsReadOnly();
    }
}
