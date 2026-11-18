using Emerald.Core;

namespace Emerald.Battle;

public sealed partial class BattleState
{
    private IReadOnlyList<EndTurnAbility106>? ApplyEndTurnAbilities106(ref Sfc32Random random)
    {
        List<EndTurnAbility106>? checks = null;
        // HandleEndTurnOrder sorts stable by effective speed, independently of
        // action priority, Trick Room or the existing residual tie-index draw.
        var order = Enumerable.Range(0, _participants.Length)
            .OrderByDescending(BattlerSpeed).ThenBy(id => id);
        foreach (int id in order)
        {
            var participant = _participants[id];
            ushort ability = participant.Pokemon.AbilityId;
            var status = participant.Status.Persistent;
            EndTurnStatusCheck106? check;
            if (ability == HydrationAbility067 && participant.Hp > 0 &&
                status.Condition != PrimaryStatusCondition.None && RainAffectsBattle067)
            {
                var state = random.Capture();
                check = new(status, default, null, true, state, state);
            }
            else check = SourceShedSkinRules106.Check(participant.Hp, ability, status, ref random);
            if (check is null) continue;
            if (check.Cured) participant.Status.Clear();
            (checks ??= []).Add(new(id, ability, check));
        }
        return checks?.AsReadOnly();
    }
}
