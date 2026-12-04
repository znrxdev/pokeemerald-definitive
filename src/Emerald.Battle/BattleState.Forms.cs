using Emerald.Core;

namespace Emerald.Battle;

public sealed record BattleFormRule(SpeciesId BaseSpecies, ItemId RequiredItem, SpeciesId FormSpecies);

public sealed record BattleFormChange(int Actor, uint Personality, SpeciesId BaseSpecies,
    SpeciesId FormSpecies, ushort FormAbility, EntryAbility067? AbilityEvent = null,
    IReadOnlyList<StatItemEvent067>? StatItems = null);

public sealed partial class BattleState
{
    private readonly BattleFormChange?[] _activatedBattleForms = new BattleFormChange?[2];

    /// <summary>Activates a form permitted by the battle owner after entry effects
    /// and before the next turn is resolved. An accepted activation uses the side's
    /// one form change for this battle. The owner supplies the rules enabled by campaign access.</summary>
    public BattleFormChange? TryActivateBattleForm(int actor, IReadOnlyList<BattleFormRule> allowedForms)
    {
        CheckBattler(actor);
        int side = actor & 1;
        var member = _participants[actor];
        if (Status != BattleStatus.AwaitingAction || _pendingEntries.Count > 0 ||
            HasSuspendedDoublesTurn067 || RequiresDoublesReplacements ||
            member.Hp == 0 || RequiredMove(member) is not null || _activatedBattleForms[side] is not null)
            return null;

        var rule = allowedForms.SingleOrDefault(rule => rule.BaseSpecies == member.OwnedPokemon.Species
            && rule.RequiredItem == member.HeldItem);
        if (rule is null) return null;

        var species = SpeciesCatalog.Get(rule.FormSpecies);
        if (rule.FormSpecies == rule.BaseSpecies || species.BaseStats.Hp != SpeciesCatalog.Get(rule.BaseSpecies).BaseStats.Hp)
            throw new ArgumentException("A battle form must change species while preserving the base HP stat.", nameof(allowedForms));
        ushort ability = checked((ushort)species.Abilities[0]);
        if (ability == SourceEntryRules067.TraceAbility ||
            !(SourceEntryRules067.SupportsOrdinarySwitchAbility067(ability) || SourceEntryRules067.SupportsTraceTarget(ability)))
            throw new NotSupportedException("The form's ability requires a reviewed activation callback.");

        var activation = new BattleFormChange(actor, member.Personality, rule.BaseSpecies, rule.FormSpecies, ability);
        var proposed = (BattleParticipant067[])_participants.Clone();
        proposed[actor] = member.PreviewBattleForm(activation);
        PreflightContactStatusContext067(proposed);
        PreflightEntry067(proposed, []);
        if (ability == SourceEntryRules067.IntimidateAbility &&
            proposed.Any(p => p.Hp > 0 && SourceEntryRules067.HasUnsupportedReaction(p.Pokemon.AbilityId, p.HeldItem)))
            throw new NotSupportedException("The form's Intimidate activation requires a reviewed reaction.");

        member.ActivateBattleForm(activation);
        _activatedBattleForms[side] = activation;
        if (ability != SourceEntryRules067.IntimidateAbility) return activation;

        bool orbActivated = false;
        var items = new List<StatItemEvent067>();
        var abilityEvent = ApplyEntryIntimidate067(actor, ref orbActivated, items);
        items.AddRange(RestoreWhiteHerbs067(RawSpeedOrder067(), "FormChange"));
        return activation with { AbilityEvent = abilityEvent, StatItems = items.Count > 0 ? items.AsReadOnly() : null };
    }

    private BattleFormChange? FindActivatedForm(int actor, PartyPokemon member)
    {
        var form = _activatedBattleForms[actor & 1];
        return form?.Personality == member.Personality && form.BaseSpecies == member.Pokemon.Species ? form : null;
    }

    private BattleParticipant067 CreateBattleParticipant(int actor, PartyPokemon member) =>
        new(member, FindActivatedForm(actor, member));
}
