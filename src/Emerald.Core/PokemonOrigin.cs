using System.Text.Json.Serialization;

namespace Emerald.Core;

/// <summary>Persistent source acquisition data. OTID remains on PartyPokemon.</summary>
public sealed record PokemonOrigin(
    string TrainerName, byte TrainerGender, byte MetLevel, ushort MetLocationId,
    byte MetGameVersion, byte BallId, byte Friendship, byte Markings,
    ushort RibbonCount, bool IsEgg, bool ShinyModifier)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Hatched { get; init; }

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(TrainerName) || TrainerName.Length > 7 ||
            TrainerName.Any(c => !char.IsLetterOrDigit(c)) || TrainerGender > 1 ||
            MetLevel is < 1 or > 100 || MetGameVersion != 3 || BallId == 0 ||
            Markings > 15 || IsEgg || Hatched && MetLevel != 1)
            throw new InvalidDataException("Invalid opening campaign Pokémon origin.");
    }
}
