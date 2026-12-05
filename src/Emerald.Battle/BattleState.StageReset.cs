using Emerald.Core;

namespace Emerald.Battle;

public sealed partial class BattleState
{
    private ActionResult ExecuteHaze()
    {
        var targets = new List<int>();
        for (int id = 0; id < _participants.Length; id++)
        {
            if (_participants[id].Hp == 0) continue;
            ResetStatStages(_participants[id]);
            targets.Add(id);
        }
        LastMessage = "All stat changes were cleared!";
        return new(true, true, MoveId.Haze, null, null) { ResetStageTargets = targets.AsReadOnly() };
    }

    private static void ResetStatStages(BattleParticipant067 participant)
    {
        foreach (var stat in Enum.GetValues<Stat>()) participant.Stages[stat] = BattleStages.Default;
        foreach (var stat in Enum.GetValues<AccuracyStat>()) participant.AccuracyStages[stat] = BattleStages.Default;
    }

    private static bool HasChangedStatStages(BattleParticipant067 participant) =>
        participant.Stages.Values.Concat(participant.AccuracyStages.Values).Any(stage => stage != BattleStages.Default);
}
