using Emerald.Core;

namespace Emerald.Battle;

public static class ReviewedMegaForms
{
    // Expansion: gen_3_families.h and form_change_tables.h, Manectric.
    public static IReadOnlyList<BattleFormRule> Rules { get; } = Array.AsReadOnly(new[]
    {
        Manectric()
    });

    private static BattleFormRule Manectric()
    {
        const SpeciesId form = (SpeciesId)935;
        var data = SpeciesCatalog.Get(SpeciesId.Manectric) with
        {
            Id = form,
            Name = "Mega Manectric",
            Identifier = "SPECIES_MANECTRIC_MEGA",
            BaseStats = new(70, 75, 80, 135, 135, 80),
            Abilities = Array.AsReadOnly(new[] { (int)SourceEntryRules067.IntimidateAbility }),
            Source = "pokeemerald-expansion/src/data/pokemon/species_info/gen_3_families.h"
        };
        return new(SpeciesId.Manectric, ItemId.Manectite, form) { FormData = data };
    }
}
