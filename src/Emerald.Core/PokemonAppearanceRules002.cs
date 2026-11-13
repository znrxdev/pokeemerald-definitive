namespace Emerald.Core;

/// <summary>MON_DATA_IS_SHINY from the effective Expansion source. Pure presentation
/// identity: no random draws and no inferred values for absent legacy provenance.</summary>
public static class PokemonAppearanceRules002
{
    public static bool IsShiny(uint personality, uint originalTrainerId, bool modifier) =>
        (((personality >> 16) ^ (personality & 0xFFFF) ^
          (originalTrainerId >> 16) ^ (originalTrainerId & 0xFFFF)) < 8) ^ modifier;

    public static bool? IsShiny(PartyPokemon member) =>
        member.OriginalTrainerId is { } otid && member.Origin005 is { } origin
            ? IsShiny(member.Personality, otid, origin.ShinyModifier) : null;
}
