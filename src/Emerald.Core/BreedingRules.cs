using System.Collections.Frozen;
using System.Text.Json;

namespace Emerald.Core;

public enum BreedingCompatibility { Unknown = -1, Incompatible = 0, Low = 20, Medium = 50, High = 70 }

public sealed record BreedingSpeciesProfile(IReadOnlyList<ushort> Groups, byte HatchCycles,
    SpeciesId? Offspring, IReadOnlyList<ushort> EggMoves);

/// <summary>Reglas reproductivas aplicables a las especies de campaña.</summary>
public static class BreedingRules
{
    private const ushort DittoGroup = 13;
    private const ushort UnbreedableGroup = 15;
    public const int CycleLength = 128;
    private sealed record Row(ushort Id, string Identifier, ushort[] Groups, byte HatchCycles,
        ushort? Offspring, ushort[] EggMoves, string Source);
    private sealed record Profile(int Schema, string SourceRevision, Dictionary<string, string> SourceHashes, Row[] Species);

    private static readonly FrozenDictionary<SpeciesId, BreedingSpeciesProfile> Species = Load();

    public static BreedingSpeciesProfile? Find(SpeciesId species) => Species.GetValueOrDefault(species);

    public static PartyPokemon? SpeciesParent(PartyPokemon first, PartyPokemon second)
    {
        if (Compatibility(first, second) <= BreedingCompatibility.Incompatible)
            return null;
        if (Find(first.Pokemon.Species)!.Groups.Contains(DittoGroup))
            return second;
        if (Find(second.Pokemon.Species)!.Groups.Contains(DittoGroup))
            return first;
        return Female(first) == true ? first : second;
    }

    public static IndividualValues InheritValues(IndividualValues initial, IndividualValues first,
        IndividualValues second, ref Sfc32Random random)
    {
        static byte[] Stats(IndividualValues values) =>
            [values.Hp, values.Attack, values.Defense, values.Speed, values.SpecialAttack, values.SpecialDefense];

        var stats = Stats(initial);
        byte[][] parents = [Stats(first), Stats(second)];
        Span<int> available = [0, 1, 2, 3, 4, 5];
        uint indices = random.Next32();
        uint choices = random.Next32();
        for (int remaining = 6; remaining > 3; remaining--)
        {
            int index = (int)(indices % remaining);
            indices /= (uint)remaining;
            int stat = available[index];
            stats[stat] = parents[choices & 1][stat];
            choices >>= 1;
            available[(index + 1)..remaining].CopyTo(available[index..]);
        }
        return new(stats[0], stats[1], stats[2], stats[3], stats[4], stats[5]);
    }

    // Escudo Magma, Cuerpo Llama y Combustible duplican el avance sin acumularse.
    public static int CyclesPerInterval(PartyState party) =>
        party.Slots.Any(member => member?.Pokemon.AbilityId is 40 or 49 or 243) ? 2 : 1;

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
        if (profile.Schema != 2 || profile.SourceRevision.Length != 40 || !profile.SourceRevision.All(char.IsAsciiHexDigit) ||
            profile.Species.Length == 0 || profile.SourceHashes.Values.Any(hash => hash.Length != 64 || !hash.All(char.IsAsciiHexDigit)))
            throw new InvalidDataException("Invalid breeding data provenance.");

        foreach (var row in profile.Species)
        {
            if (SpeciesCatalog.Get((SpeciesId)row.Id).Identifier != row.Identifier || !profile.SourceHashes.ContainsKey(row.Source) ||
                row.Groups.Length is < 1 or > 2 || row.Groups.Any(group => group is 0 or > UnbreedableGroup) || row.HatchCycles == 0 ||
                row.EggMoves is null || row.EggMoves.Contains((ushort)0) ||
                row.Offspring is { } child && !profile.Species.Any(baseRow => baseRow.Id == child && baseRow.Offspring == child))
                throw new InvalidDataException("Invalid breeding profile for " + row.Identifier);
        }
        return profile.Species.ToFrozenDictionary(row => (SpeciesId)row.Id,
            row => new BreedingSpeciesProfile(Array.AsReadOnly(row.Groups), row.HatchCycles,
                (SpeciesId?)row.Offspring, Array.AsReadOnly(row.EggMoves)));
    }
}
