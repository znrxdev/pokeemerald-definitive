using Emerald.Battle;

namespace Emerald.Application;

public sealed partial class BattleVisualPlayback
{
    private sealed record AbilityTail(long Sequence, int Actor, string Name, string Ability, long Epoch);
    private readonly List<AbilityTail> _abilityTails = [];
    public GameOptions TextOptions { get; set; } = new();

    private IReadOnlyList<AbilityPopupView>? AbilityViews(BattleVisualEvent? clip)
    {
        List<AbilityPopupView>? views = null;
        foreach (var tail in _abilityTails)
            (views ??= []).Add(new(tail.Sequence, tail.Actor, tail.Name, tail.Ability,
                checked((int)(_sceneClock - tail.Epoch))));
        if (clip is not null && PopupDetails(clip) is { } popup)
            (views ??= []).Add(new(clip.Id, clip.Actor, popup.Name, popup.Ability, _tick));
        return views?.AsReadOnly();
    }

    private static (string Name, string Ability)? PopupDetails(BattleVisualEvent clip)
    {
        if (clip.AbilityCure is { } cure) return (cure.Name, cure.Ability);
        return clip.AbilityPopupName is { } ability ? (Name(clip.Before, clip.Actor), ability) : null;
    }

    private void AddKnockoutBoost(KnockoutAbilityBoost boost, CampaignBattleSnapshot current)
    {
        string ability = CampaignSummaryMetadata.Instance.Ability(boost.Ability).Name;
        var change = boost.Change;
        var animation = new SourceStatItemPresentation(change.Stat!.Value, change.After - change.Before);
        _pending.Enqueue(new(++_nextId, BattleVisualKind.Outcome, boost.Actor,
            SourceAbilityPopup.IntroPause, current, current) { AbilityPopupName = ability });
        _pending.Enqueue(new(++_nextId, BattleVisualKind.StatChange, boost.Actor,
            animation.Duration, current, current) { StatChange = animation });
        Message("KnockoutAbilityBoost", boost.Actor, current, animation.Message(Name(current, boost.Actor)));
    }

    private CampaignBattleSnapshot AddBattleFormChange(BattleFormChange form, CampaignBattleSnapshot current,
        CampaignBattleSnapshot final)
    {
        string before = Name(current, form.Actor);
        var transformed = Visual(current with { Player = form.FormSpecies,
            PlayerName = final.Player == form.FormSpecies ? final.PlayerName ?? form.FormName : form.FormName },
            $"{before} Mega Evolved!");
        Add(BattleVisualKind.FormChange, form.Actor, _battleScenes ? 24 : 1, transformed);
        Message("MegaEvolution", form.Actor, transformed, transformed.Message, automatic: true);
        if (form.AbilityEvent is { } ability)
        {
            string abilityName = CampaignSummaryMetadata.Instance.Ability(ability.Ability).Name;
            _pending.Enqueue(new(++_nextId, BattleVisualKind.Outcome, form.Actor,
                SourceAbilityPopup.IntroPause, transformed, transformed) { AbilityPopupName = abilityName });
            foreach (var target in ability.Targets)
                if (target.Change.Stat is { } stat && target.Change.Before != target.Change.After)
                {
                    var animation = new SourceStatItemPresentation(stat, target.Change.After - target.Change.Before);
                    Message("MegaAbilityStat", target.Target, transformed, animation.Message(Name(transformed, target.Target)));
                }
        }
        foreach (var item in form.StatItems ?? [])
            Message("MegaStatItem", item.Actor, transformed,
                $"{Name(transformed, item.Actor)} used its {CampaignItemServices.Describe(item.Item).Name}!");
        return transformed;
    }

    private void AddEndTurnAbilities(IReadOnlyList<EndTurnAbility106>? results,
        ref CampaignBattleSnapshot current)
    {
        if (results is null) return;
        foreach (var result in results.Where(row => row.Check.Cured))
        {
            current = result.Actor == 0 ? current with { PlayerStatus = result.Check.Before.Condition }
                : current with { OpponentStatus = result.Check.Before.Condition };
            string prefix = result.Actor == 0 ? "" : TrainerSymbol is null ? "Wild " : "Foe ";
            var cure = new AbilityCurePresentation(result, Name(current, result.Actor), prefix, TextOptions);
            var after = result.Actor == 0 ? current with { PlayerStatus = result.Check.After.Condition, Message = cure.Message }
                : current with { OpponentStatus = result.Check.After.Condition, Message = cure.Message };
            _pending.Enqueue(new(++_nextId, BattleVisualKind.AbilityCure, result.Actor,
                cure.Duration, current, after) { AbilityCure = cure });
            current = after;
        }
    }
}
