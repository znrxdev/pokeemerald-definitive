namespace Emerald.Core;

/// <summary>Persistent source acquisition data. OTID remains on PartyPokemon.</summary>
public sealed record PokemonOrigin005(
    string TrainerName, byte TrainerGender, byte MetLevel, ushort MetLocationId,
    byte MetGameVersion, byte BallId, byte Friendship, byte Markings,
    ushort RibbonCount, bool IsEgg, bool ShinyModifier)
{
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(TrainerName) || TrainerName.Length > 7 ||
            TrainerName.Any(c => !char.IsLetterOrDigit(c)) || TrainerGender > 1 ||
            MetLevel is < 1 or > 100 || MetGameVersion != 3 || BallId == 0 ||
            Markings > 15 || IsEgg)
            throw new InvalidDataException("Invalid opening campaign Pokémon origin.");
    }
}