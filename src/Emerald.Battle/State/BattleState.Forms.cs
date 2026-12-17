using Emerald.Core;

namespace Emerald.Battle;

public sealed record BattleFormRule(SpeciesId BaseSpecies, ItemId RequiredItem, SpeciesId FormSpecies)
{
    // Optional data supplied by the scenario/content owner. A battle-only ID
    // does not become a legal persistent party species through this rule.
    public SpeciesData? FormData
    {
        get; init;
    }
}

public sealed record BattleFormChange(int Actor, uint Personality, SpeciesId BaseSpecies,
    SpeciesId FormSpecies, ushort FormAbility, EntryAbility? AbilityEvent = null,
    IReadOnlyList<StatItemEvent>? StatItems = null)
{
    [System.Text.Json.Serialization.JsonIgnore]
    internal SpeciesData FormData { get; init; } = null!;
    public string FormName { get; init; } = "";
}

public sealed class BattleFormTurnRejected(string message, Exception? cause = null) : InvalidOperationException(message, cause);

public sealed partial class BattleState
{
    private readonly BattleFormChange?[] _activatedBattleForms = new BattleFormChange?[2];
    private sealed record PreparedBattleForm(BattleFormChange Change, BattleParticipant Participant);

    public bool CanActivateBattleForm(int actor, BattleFormRule rule)
    {
        try
        {
            return PrepareBattleForm(actor, rule) is not null;
        }
        catch (NotSupportedException) { return false; }
    }

    /// <summary>Activates a form permitted by the battle owner after entry effects
    /// and before the next turn is resolved. An accepted activation uses the side's
    /// one form change for this battle. The owner supplies the rules enabled by campaign access.</summary>
    public BattleFormChange? TryActivateBattleForm(int actor, IReadOnlyList<BattleFormRule> allowedForms)
    {
        CheckBattler(actor);
        var member = _participants[actor];
        var rule = allowedForms.SingleOrDefault(rule => rule.BaseSpecies == member.OwnedPokemon.Species
            && rule.RequiredItem == member.HeldItem);
        return rule is not null && PrepareBattleForm(actor, rule) is { } form ? CommitBattleForm(form) : null;
    }

    private PreparedBattleForm? PrepareBattleForm(int actor, BattleFormRule rule)
    {
        CheckBattler(actor);
        int side = actor & 1;
        var member = _participants[actor];
        if (Status != BattleStatus.AwaitingAction || _pendingEntries.Count > 0 ||
            HasSuspendedDoublesTurn || RequiresDoublesReplacements ||
            member.Hp == 0 || RequiredMove(member) is not null || _activatedBattleForms[side] is not null ||
            rule.BaseSpecies != member.OwnedPokemon.Species || rule.RequiredItem != member.HeldItem)
            return null;

        var species = rule.FormData ?? SpeciesCatalog.Get(rule.FormSpecies);
        if (species.Id != rule.FormSpecies || rule.FormSpecies == rule.BaseSpecies ||
            species.BaseStats.Hp != member.OwnedPokemon.GetSpeciesFacts().BaseStats.Hp)
            throw new ArgumentException("A battle form must change species while preserving the base HP stat.", nameof(rule));
        ushort ability = checked((ushort)species.Abilities[0]);
        if (ability == SourceEntryRules.TraceAbility ||
            !(SourceEntryRules.SupportsOrdinarySwitchAbility(ability) || SourceEntryRules.SupportsTraceTarget(ability)))
            throw new NotSupportedException("The form's ability requires a reviewed activation callback.");

        var activation = new BattleFormChange(actor, member.Personality, rule.BaseSpecies, rule.FormSpecies, ability)
        {
            FormData = species,
            FormName = species.Name
        };
        var proposed = (BattleParticipant[])_participants.Clone();
        proposed[actor] = member.PreviewBattleForm(activation);
        PreflightContactStatusContext(proposed);
        PreflightEntry(proposed, []);
        if (ability == SourceEntryRules.IntimidateAbility &&
            proposed.Any(p => p.Hp > 0 && SourceEntryRules.HasUnsupportedReaction(p.Pokemon.AbilityId, p.HeldItem)))
            throw new NotSupportedException("The form's Intimidate activation requires a reviewed reaction.");

        return new(activation, proposed[actor]);
    }

    private BattleFormChange CommitBattleForm(PreparedBattleForm form)
    {
        var activation = form.Change;
        int actor = activation.Actor;
        var member = _participants[actor];
        member.ActivateBattleForm(activation);
        _activatedBattleForms[actor & 1] = activation;
        if (activation.FormAbility != SourceEntryRules.IntimidateAbility)
            return activation;

        bool orbActivated = false;
        var items = new List<StatItemEvent>();
        var abilityEvent = ApplyEntryIntimidate(actor, ref orbActivated, items);
        items.AddRange(RestoreWhiteHerbs(RawSpeedOrder(), "FormChange"));
        return activation with
        {
            AbilityEvent = abilityEvent,
            StatItems = items.Count > 0 ? items.AsReadOnly() : null
        };
    }

    private void PreflightSelectedMoves(MoveId playerMove, MoveId opponentMove, PreparedBattleForm? form)
    {
        var original = _participants[0];
        if (form is not null)
            _participants[0] = form.Participant;
        try
        {
            ValidateSelectedMove(playerMove, true);
            ValidateSelectedMove(opponentMove, false);
            PreflightEncoreSemantic(playerMove, opponentMove);
            foreach (var participant in _participants)
                _ = SourceTurnOrderRules.Parameter(participant.HeldItem);
        }
        finally { _participants[0] = original; }
    }

    private PreparedBattleForm? PrepareSinglesTurn(MoveId playerMove, MoveId opponentMove, BattleFormRule? rule)
    {
        if (rule is null)
        {
            PreflightSelectedMoves(playerMove, opponentMove, null);
            return null;
        }
        try
        {
            var form = PrepareBattleForm(0, rule)
                ?? throw new InvalidOperationException("The selected battle form is unavailable.");
            PreflightSelectedMoves(playerMove, opponentMove, form);
            return form;
        }
        catch (Exception error) when (error is NotSupportedException or InvalidOperationException)
        {
            throw new BattleFormTurnRejected(error.Message, error);
        }
    }

    private BattleFormChange? FindActivatedForm(int actor, PartyPokemon member)
    {
        var form = _activatedBattleForms[actor & 1];
        return form?.Personality == member.Personality && form.BaseSpecies == member.Pokemon.Species ? form : null;
    }

    private BattleParticipant CreateBattleParticipant(int actor, PartyPokemon member) =>
        new(member, FindActivatedForm(actor, member));
}
