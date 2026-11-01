using Emerald.Core;

namespace Emerald.Application;

public enum BattleDisplayGender001 { Male, Female, Genderless }

/// <summary>Read-only card data; uses the existing growth tables and identity. Never generates identity or draws RNG.</summary>
public sealed record BattleExperienceView001(uint Total, uint LevelStart, uint NextLevelStart, bool AtLevelCap)
{
    public static BattleExperienceView001 From(PersistentPokemon pokemon)
    {
        var growth = SpeciesCatalog.Get(pokemon.Species).GrowthRate;
        uint start = ExperienceTables.For(growth, pokemon.Level);
        bool capped = pokemon.Level == 100;
        return new(pokemon.Experience, start, capped ? start : ExperienceTables.For(growth, (uint)pokemon.Level + 1), capped);
    }
}

public static class BattleCardData001
{
    // Existing source pokemon.c:GetGenderFromSpeciesAndPersonality; no OTID/CRC/native identity work.
    public static BattleDisplayGender001 Gender(uint personality, byte ratio) => ratio switch
    {
        0 => BattleDisplayGender001.Male,
        254 => BattleDisplayGender001.Female,
        255 => BattleDisplayGender001.Genderless,
        _ => (personality & 0xff) < ratio ? BattleDisplayGender001.Female : BattleDisplayGender001.Male
    };
}
