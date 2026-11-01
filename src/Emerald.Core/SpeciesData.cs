namespace Emerald.Core;

public enum SpeciesId : ushort
{
    Treecko = 252, Torchic = 255, Mudkip = 258, Zigzagoon = 263,
    Poochyena = 261, Wurmple = 265, Lotad = 270, Seedot = 273,
    Ralts = 280, Wingull = 278, Shroomish = 285, Taillow = 276, Nosepass = 299,
    Grovyle = 253, Combusken = 256, Marshtomp = 259, Lombre = 272, Slugma = 218,
    Zubat = 41, Carvanha = 318, Electrike = 309, Voltorb = 100,
    Magnemite = 81, Manectric = 310, Meditite = 307, Gulpin = 316, Volbeat = 313, Illumise = 314
}
public enum PokemonType : byte
{
    Normal,
    Fire,
    Water,
    Grass,
    Bug,
    Dark,
    Psychic,
    Flying,
    Ghost,
    Ground,
    Electric,
    Ice,
    Poison,
    Steel,
    Rock,
}
public enum GrowthRate : byte { MediumFast, MediumSlow, Slow, Fast, Erratic, Fluctuating }

public readonly record struct BaseStats(byte Hp, byte Attack, byte Defense, byte Speed, byte SpecialAttack, byte SpecialDefense);

/// <summary>Data-driven species facts copied from the active Expansion data tables.</summary>
public sealed record SpeciesData(
    SpeciesId Id,
    string Name,
    BaseStats BaseStats,
    PokemonType PrimaryType,
    byte CatchRate,
    byte ExperienceYield,
    GrowthRate GrowthRate,
    IReadOnlyList<int> Abilities)
{
    public byte GenderRatio { get; init; } = 127;
    public byte Friendship { get; init; } = 50;
    public byte PerfectIVCount { get; init; }
}

public static class SpeciesCatalog
{
    public static IReadOnlyDictionary<ushort, ValidatedSpeciesMetadata> ValidatedMetadata => GeneratedSpeciesMetadata.Entries;
    public static int ValidatedSpeciesCount => GeneratedSpeciesMetadata.SpeciesCount;
    public static int ValidatedLearnsetEntryCount => GeneratedSpeciesMetadata.LearnsetEntryCount;

    public static bool TryGetMetadata(ushort speciesId, out ValidatedSpeciesMetadata metadata)
        => GeneratedWildSpeciesMetadata.Entries.TryGetValue(speciesId, out metadata!)
            || GeneratedSpeciesMetadata.Entries.TryGetValue(speciesId, out metadata!);

    private static readonly IReadOnlyDictionary<SpeciesId, SpeciesData> Entries =
        new Dictionary<SpeciesId, SpeciesData>
        {
            [SpeciesId.Treecko] = new(SpeciesId.Treecko, "Treecko", new(40, 45, 35, 70, 65, 55), PokemonType.Grass, 45, 65, GrowthRate.MediumSlow, [65, 0, 84]),
            [SpeciesId.Torchic] = new(SpeciesId.Torchic, "Torchic", new(45, 60, 40, 45, 70, 50), PokemonType.Fire, 45, 65, GrowthRate.MediumSlow, [66, 0, 3]),
            [SpeciesId.Mudkip] = new(SpeciesId.Mudkip, "Mudkip", new(50, 70, 50, 40, 50, 50), PokemonType.Water, 45, 65, GrowthRate.MediumSlow, [67, 0, 6]),
            [SpeciesId.Zigzagoon] = new(SpeciesId.Zigzagoon, "Zigzagoon", new(38, 30, 41, 60, 30, 41), PokemonType.Normal, 255, 56, GrowthRate.MediumFast, [53, 82, 95]),
            [SpeciesId.Zubat] = new(SpeciesId.Zubat, "Zubat", new(40, 45, 35, 55, 30, 40), PokemonType.Poison, 255, 49, GrowthRate.MediumFast, [22, 0, 0]),
            [SpeciesId.Carvanha] = new(SpeciesId.Carvanha, "Carvanha", new(45, 90, 20, 65, 65, 20), PokemonType.Water, 225, 61, GrowthRate.MediumSlow, [24, 0, 3]),
            [SpeciesId.Wingull] = new(SpeciesId.Wingull, "Wingull", new(40, 30, 30, 85, 55, 30), PokemonType.Water, 190, 64, GrowthRate.MediumFast, [51, 0, 0]),
            [SpeciesId.Slugma] = new(SpeciesId.Slugma, "Slugma", new(40, 40, 40, 20, 70, 40), PokemonType.Fire, 190, 50, GrowthRate.MediumFast, [40, 0, 0]),
            [SpeciesId.Grovyle] = new(SpeciesId.Grovyle, "Grovyle", new(50, 65, 45, 95, 85, 65), PokemonType.Grass, 45, 142, GrowthRate.MediumSlow, [65, 0, 0]),
            [SpeciesId.Lombre] = new(SpeciesId.Lombre, "Lombre", new(60, 50, 50, 50, 60, 70), PokemonType.Water, 120, 141, GrowthRate.MediumSlow, [6, 0, 0]),
            [SpeciesId.Combusken] = new(SpeciesId.Combusken, "Combusken", new(60, 85, 60, 55, 85, 60), PokemonType.Fire, 45, 142, GrowthRate.MediumSlow, [10, 0, 0]),
            [SpeciesId.Marshtomp] = new(SpeciesId.Marshtomp, "Marshtomp", new(70, 85, 70, 50, 60, 70), PokemonType.Water, 45, 142, GrowthRate.MediumSlow, [33, 0, 0]),
            [SpeciesId.Electrike] = new(SpeciesId.Electrike, "Electrike", new(40, 45, 40, 65, 65, 40), PokemonType.Electric, 120, 121, GrowthRate.MediumFast, [9, 31, 0]),
            [SpeciesId.Voltorb] = new(SpeciesId.Voltorb, "Voltorb", new(40, 30, 50, 100, 55, 55), PokemonType.Electric, 190, 66, GrowthRate.MediumFast, [43, 9, 0]),
            [SpeciesId.Magnemite] = new(SpeciesId.Magnemite, "Magnemite", new(25, 35, 70, 45, 95, 55), PokemonType.Electric, 190, 89, GrowthRate.MediumFast, [42, 5, 0]),
            [SpeciesId.Manectric] = new(SpeciesId.Manectric, "Manectric", new(70, 75, 60, 105, 105, 60), PokemonType.Electric, 45, 166, GrowthRate.MediumSlow, [9, 31, 0]),
            [SpeciesId.Meditite] = new(SpeciesId.Meditite, "Meditite", new(30, 40, 55, 60, 40, 55), PokemonType.Psychic, 180, 91, GrowthRate.MediumFast, [74, 0, 0]),
            [SpeciesId.Gulpin] = new(SpeciesId.Gulpin, "Gulpin", new(70, 43, 53, 40, 43, 53), PokemonType.Poison, 225, 75, GrowthRate.MediumSlow, [64, 0, 0]),
            [SpeciesId.Volbeat] = new(SpeciesId.Volbeat, "Volbeat", new(65, 73, 55, 85, 47, 75), PokemonType.Bug, 150, 146, GrowthRate.MediumFast, [35, 68, 0]),
            [SpeciesId.Illumise] = new(SpeciesId.Illumise, "Illumise", new(65, 47, 55, 85, 73, 75), PokemonType.Bug, 150, 146, GrowthRate.Fast, [12, 0, 0]),
        };

    public static SpeciesData Get(SpeciesId species)
    {
        if (!GeneratedWildSpeciesMetadata.Entries.ContainsKey((ushort)species)
            && Entries.TryGetValue(species, out var value)) return value;
        if (!TryGetMetadata((ushort)species, out var metadata))
            throw new KeyNotFoundException($"Species {species} is not in the migrated catalog.");
        var primaryType = metadata.Types.FirstOrDefault() switch
        {
            "TYPE_FIRE" => PokemonType.Fire,
            "TYPE_WATER" => PokemonType.Water,
            "TYPE_GRASS" => PokemonType.Grass,
            "TYPE_BUG" => PokemonType.Bug,
            "TYPE_DARK" => PokemonType.Dark,
            "TYPE_PSYCHIC" => PokemonType.Psychic,
            "TYPE_FLYING" => PokemonType.Flying,
            "TYPE_GROUND" => PokemonType.Ground,
            "TYPE_ROCK" => PokemonType.Rock,
            _ => PokemonType.Normal,
        };
        var growth = metadata.GrowthRate switch
        {
            "GROWTH_MEDIUM_FAST" => GrowthRate.MediumFast,
            "GROWTH_SLOW" => GrowthRate.Slow,
            "GROWTH_FAST" => GrowthRate.Fast,
            "GROWTH_ERRATIC" => GrowthRate.Erratic,
            "GROWTH_FLUCTUATING" => GrowthRate.Fluctuating,
            _ => GrowthRate.MediumSlow,
        };
        return new SpeciesData(species, metadata.Name, metadata.BaseStats, primaryType, metadata.CatchRate,
            (byte)Math.Min(byte.MaxValue, metadata.ExperienceYield), growth, metadata.AbilityIds.Select(id => (int)id).ToArray())
        { GenderRatio = metadata.GenderRatio, Friendship = metadata.Friendship, PerfectIVCount = metadata.PerfectIVCount };
    }
}
