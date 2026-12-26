using System.Collections.Frozen;
using System.Text.Json;

namespace Emerald.Core;

public enum BreedingCompatibility { Unknown = -1, Incompatible = 0, Low = 20, Medium = 50, High = 70 }

public sealed record BreedingSpeciesProfile(IReadOnlyList<ushort> Groups, byte HatchCycles);

/// <summary>Compatibility and hatch-cycle data independent of egg generation and combat.</summary>
public static class BreedingRules
{
    private const ushort DittoGroup = 13;
    private const ushort UnbreedableGroup = 15;
    private sealed record Row(ushort Id, string Identifier, ushort[] Groups, byte HatchCycles, string Source);
    private sealed record Profile(int Schema, string SourceRevision, Dictionary<string, string> SourceHashes, Row[] Species);

    private static readonly FrozenDictionary<SpeciesId, BreedingSpeciesProfile> Species = Load();

    public static BreedingSpeciesProfile? Find(SpeciesId species) => Species.GetValueOrDefault(species);

    public static BreedingCompatibility Compatibility(PartyPokemon first, PartyPokemon second)
    {
        if (Find(first.Pokemon.Species) is not { } left || Find(second.Pokemon.Species) is not { } right)
            return BreedingCompatibility.Unknown;
        if (first.Origin005?.IsEgg == true || second.Origin005?.IsEgg == true ||
            left.Groups.Contains(UnbreedableGroup) || right.Groups.Contains(UnbreedableGroup))
            return BreedingCompatibility.Incompatible;

        bool leftDitto = left.Groups.Contains(DittoGroup);
        bool rightDitto = right.Groups.Contains(DittoGroup);
        if (leftDitto && rightDitto) return BreedingCompatibility.Incompatible;
        if (!leftDitto && !rightDitto)
        {
            bool? leftFemale = Female(first);
            bool? rightFemale = Female(second);
            if (leftFemale is null || rightFemale is null || leftFemale == rightFemale || !left.Groups.Intersect(right.Groups).Any())
                return BreedingCompatibility.Incompatible;
        }

        if (first.OriginalTrainerId is not uint leftTrainer || second.OriginalTrainerId is not uint rightTrainer)
            return BreedingCompatibility.Unknown;
        bool sameTrainer = leftTrainer == rightTrainer;
        if (first.Pokemon.Species == second.Pokemon.Species)
            return sameTrainer ? BreedingCompatibility.Medium : BreedingCompatibility.High;
        return sameTrainer ? BreedingCompatibility.Low : BreedingCompatibility.Medium;
    }

    // El sexo se deriva de la identidad persistente y la proporción de la especie.
    private static bool? Female(PartyPokemon member) => SpeciesCatalog.Get(member.Pokemon.Species).GenderRatio switch
    {
        0 => false,
        254 => true,
        255 => null,
        byte ratio => (member.Personality & 255) < ratio
    };

    private static FrozenDictionary<SpeciesId, BreedingSpeciesProfile> Load()
    {
        using var stream = typeof(BreedingRules).Assembly.GetManifestResourceStream("Emerald.Core.Data.breeding-rules.json")
            ?? throw new InvalidDataException("Missing breeding data.");
        var profile = JsonSerializer.Deserialize<Profile>(stream) ?? throw new InvalidDataException("Empty breeding data.");
        if (profile.Schema != 1 || profile.SourceRevision.Length != 40 || !profile.SourceRevision.All(char.IsAsciiHexDigit) ||
            profile.Species.Length == 0 || profile.SourceHashes.Values.Any(hash => hash.Length != 64 || !hash.All(char.IsAsciiHexDigit)))
            throw new InvalidDataException("Invalid breeding data provenance.");

        foreach (var row in profile.Species)
        {
            if (SpeciesCatalog.Get((SpeciesId)row.Id).Identifier != row.Identifier || !profile.SourceHashes.ContainsKey(row.Source) ||
                row.Groups.Length is < 1 or > 2 || row.Groups.Any(group => group is 0 or > UnbreedableGroup) || row.HatchCycles == 0)
                throw new InvalidDataException("Invalid breeding profile for " + row.Identifier);
        }
        return profile.Species.ToFrozenDictionary(row => (SpeciesId)row.Id,
            row => new BreedingSpeciesProfile(Array.AsReadOnly(row.Groups), row.HatchCycles));
    }
}
