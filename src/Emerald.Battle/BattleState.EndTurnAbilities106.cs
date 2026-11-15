using Emerald.Core;

namespace Emerald.Battle;

public sealed partial class BattleState
{
    private IReadOnlyList<EndTurnAbility106>? ApplyEndTurnShedSkin106(ref Sfc32Random random)
    {
        List<EndTurnAbility106>? checks = null;
        // HandleEndTurnOrder sorts stable by effective speed, independently of
        // action priority, Trick Room or the existing residual tie-index draw.
        var order = Enumerable.Range(0, _participants.Length)
            .OrderByDescending(BattlerSpeed).ThenBy(id => id);
        foreach (int id in order)
        {
            var participant = _participants[id];
            var check = SourceShedSkinRules106.Check(participant.Hp,
                participant.Pokemon.AbilityId, participant.Status.Persistent, ref random);
            if (check is null) continue;
            if (check.Cured) participant.Status.Clear();
            (checks ??= []).Add(new(id, SourceShedSkinRules106.Ability, check));
        }
        return checks?.AsReadOnly();
    }
}
