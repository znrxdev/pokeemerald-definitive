using Emerald.Battle;
using Emerald.Core;

namespace Emerald.Application;

public sealed partial class ApplicationGameState
{
    public const ItemId MegaRing = ItemId.MegaRing;
    private IReadOnlyList<BattleFormRule> _battleForms = [];
    private Func<PartyPokemon, SpeciesId, bool>? _canPresentBattleForm;

    /// <summary>Installs forms whose battle presentation is available on this host. The save does not own these data.</summary>
    public void ConfigureBattleForms(IReadOnlyList<BattleFormRule> rules,
        Func<PartyPokemon, SpeciesId, bool>? canPresent = null)
    {
        var copy = rules.ToArray();
        if (copy.Select(rule => (rule.BaseSpecies, rule.RequiredItem)).Distinct().Count() != copy.Length)
            throw new InvalidDataException("Each species and stone must identify one battle form.");
        _battleForms = copy;
        _canPresentBattleForm = canPresent;
    }

    internal BattleFormRule? AvailableBattleForm(BattleState battle)
    {
        if (_battleForms.Count == 0 || Inventory.Count(MegaRing) == 0 ||
            battle.PlayerHeldItem is not { } item || Party.Active is not { } active)
            return null;
        var rule = _battleForms.FirstOrDefault(entry => entry.RequiredItem == item &&
            entry.BaseSpecies == active.Pokemon.Species);
        return rule is not null && (_canPresentBattleForm?.Invoke(active, rule.FormSpecies) ?? true) &&
            battle.CanActivateBattleForm(0, rule) ? rule : null;
    }
}
