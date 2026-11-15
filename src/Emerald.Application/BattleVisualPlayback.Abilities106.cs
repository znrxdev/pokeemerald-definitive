using Emerald.Battle;

namespace Emerald.Application;

public sealed partial class BattleVisualPlayback003
{
    private sealed record AbilityTail106(long Sequence, int Actor, string Name, string Ability, long Epoch);
    private readonly List<AbilityTail106> _abilityTails106 = [];
    public GameOptions TextOptions106 { get; set; } = new();

    private IReadOnlyList<AbilityPopupView106>? AbilityViews106(BattleVisualEvent003? clip)
    {
        List<AbilityPopupView106>? views = null;
        foreach (var tail in _abilityTails106)
            (views ??= []).Add(new(tail.Sequence, tail.Actor, tail.Name, tail.Ability,
                checked((int)(_sceneClock002 - tail.Epoch))));
        if (clip?.AbilityCure106 is { } cure)
            (views ??= []).Add(new(clip.Id, clip.Actor, cure.Name, cure.Ability, _tick));
        return views?.AsReadOnly();
    }

    private void AddEndTurnAbilities106(IReadOnlyList<EndTurnAbility106>? results,
        ref CampaignBattleSnapshot current)
    {
        if (results is null) return;
        foreach (var result in results.Where(row => row.Check.Cured))
        {
            current = result.Actor == 0 ? current with { PlayerStatus = result.Check.Before.Condition }
                : current with { OpponentStatus = result.Check.Before.Condition };
            string prefix = result.Actor == 0 ? "" : TrainerSymbol is null ? "Wild " : "Foe ";
            var cure = new AbilityCurePresentation106(result, Name(current, result.Actor), prefix, TextOptions106);
            var after = result.Actor == 0 ? current with { PlayerStatus = result.Check.After.Condition, Message = cure.Message }
                : current with { OpponentStatus = result.Check.After.Condition, Message = cure.Message };
            _pending.Enqueue(new(++_nextId, BattleVisualKind003.AbilityCure106, result.Actor,
                cure.Duration, current, after) { AbilityCure106 = cure });
            current = after;
        }
    }
}
