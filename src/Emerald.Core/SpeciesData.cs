namespace Emerald.Core;

public enum SpeciesId : ushort
{
    Treecko = 252, Torchic = 255, Mudkip = 258, Zigzagoon = 263,
    Poochyena = 261, Wurmple = 265, Lotad = 270, Seedot = 273,
    Ralts = 280, Wingull = 278, Shroomish = 285, Taillow = 276, Nosepass = 299,
    Grovyle = 253, Combusken = 256, Marshtomp = 259, Lombre = 271, Slugma = 218,
    Zubat = 41, Carvanha = 318, Electrike = 309, Voltorb = 100,
    Magnemite = 81, Manectric = 310, Meditite = 307, Gulpin = 316, Volbeat = 313, Illumise = 314, Duskull = 355,
    Slakoth = 287, Vigoroth = 288, Slaking = 289, Magikarp = 129, Gyarados = 130,
    Nincada = 290, Ninjask = 291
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
    Fighting,
    Dragon,
    Fairy,
    Mystery,
    Stellar,
    None,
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
    ushort ExperienceYield,
    GrowthRate GrowthRate,
    IReadOnlyList<int> Abilities)
{
    public IReadOnlyList<PokemonType> Types { get; init; } = Array.AsReadOnly(new[]{PrimaryType});
    public string Identifier { get; init; } = "";
    public string Source { get; init; } = "legacy bounded literal catalog";
    public byte GenderRatio { get; init; } = 127;
    public byte Friendship { get; init; } = 50;
    public byte PerfectIVCount { get; init; }
}

public static class SpeciesCatalog
{
    // Availability is explicit. A new catalogue entry alone never enables gameplay.
    private static readonly Lazy<SpeciesMetadataTable> Encounters = new(SpeciesMetadataTable.LoadEncounters);

    public static IReadOnlyDictionary<ushort, ValidatedSpeciesMetadata> ValidatedMetadata => CompleteSpeciesCatalog.Table.Selection;
    public static int ValidatedSpeciesCount => ValidatedMetadata.Count;
    public static int ValidatedLearnsetEntryCount => ValidatedMetadata.Values.Sum(entry => entry.Learnset.Count);

    public static bool TryGetMetadata(ushort speciesId, out ValidatedSpeciesMetadata metadata)
        => Encounters.Value.Entries.TryGetValue(speciesId, out metadata!)
            || ValidatedMetadata.TryGetValue(speciesId, out metadata!)
            || EvolutionRules.TryGetMetadata(speciesId, out metadata!)
            || TryGetTrainerMetadata(speciesId, out metadata!);

    private static bool TryGetTrainerMetadata(ushort id, out ValidatedSpeciesMetadata metadata)
    {
        // A catalogue row lacks acquisition and EXP facts. Use the reviewed campaign profile.
        if (id == (ushort)SpeciesId.Meditite && CompleteSpeciesCatalog.TryGet(id, out var entry))
        {
            var facts = SourceSpeciesFacts.Entries[(SpeciesId)id];
            metadata = entry with { CatchRate = facts.CatchRate, ExperienceYield = facts.ExperienceYield,
                GenderRatio = facts.GenderRatio, Friendship = facts.Friendship, PerfectIVCount = facts.PerfectIVCount };
            return true;
        }
        metadata = null!;
        return false;
    }

    public static SpeciesData Get(SpeciesId species)
    {
        if(SourceSpeciesFacts.Entries.TryGetValue(species,out var verified))return verified;
        if(EvolutionRules.TryGetMetadata((ushort)species,out var evolution))return FromMetadata(evolution,(ushort)species);
        if(TryGetMetadata((ushort)species,out var metadata))return FromMetadata(metadata,(ushort)species);
        throw new KeyNotFoundException($"Unknown source species ID {(ushort)species}.");
    }
    public static SpeciesData FromMetadata(ValidatedSpeciesMetadata metadata,ushort? expectedId=null)
    {
        if(expectedId.HasValue&&metadata.Id!=expectedId.Value)throw new SpeciesDataException("SPECIES_ID_MISMATCH",metadata.Identifier);
        if(string.IsNullOrWhiteSpace(metadata.Identifier)||metadata.Types.Count is <1 or >2)throw new SpeciesDataException("SPECIES_METADATA_INVALID",metadata.Identifier);
        var types=metadata.Types.Select(SourcePokemonData.ParseType).Distinct().ToArray();
        var growth=SourcePokemonData.ParseGrowth(metadata.GrowthRate);
        return new((SpeciesId)metadata.Id,metadata.Name,metadata.BaseStats,types[0],metadata.CatchRate,metadata.ExperienceYield,growth,metadata.AbilityIds.Select(id=>(int)id).ToArray())
        {Types=Array.AsReadOnly(types),Identifier=metadata.Identifier,Source=metadata.Source,GenderRatio=metadata.GenderRatio,Friendship=metadata.Friendship,PerfectIVCount=metadata.PerfectIVCount};
    }
}
public sealed class SpeciesDataException(string code,string? identifier) : Exception(code+": "+identifier)
{public string Code{get;}=code;}
public static class SourcePokemonData
{
    public static PokemonType ParseType(string source)=>source switch
    {
        "TYPE_NORMAL"=>PokemonType.Normal,"TYPE_FIGHTING"=>PokemonType.Fighting,"TYPE_FLYING"=>PokemonType.Flying,
        "TYPE_POISON"=>PokemonType.Poison,"TYPE_GROUND"=>PokemonType.Ground,"TYPE_ROCK"=>PokemonType.Rock,
        "TYPE_BUG"=>PokemonType.Bug,"TYPE_GHOST"=>PokemonType.Ghost,"TYPE_STEEL"=>PokemonType.Steel,"TYPE_MYSTERY"=>PokemonType.Mystery,
        "TYPE_FIRE"=>PokemonType.Fire,"TYPE_WATER"=>PokemonType.Water,"TYPE_GRASS"=>PokemonType.Grass,
        "TYPE_ELECTRIC"=>PokemonType.Electric,"TYPE_PSYCHIC"=>PokemonType.Psychic,"TYPE_ICE"=>PokemonType.Ice,
        "TYPE_DRAGON"=>PokemonType.Dragon,"TYPE_DARK"=>PokemonType.Dark,"TYPE_FAIRY"=>PokemonType.Fairy,
        "TYPE_STELLAR"=>PokemonType.Stellar,"TYPE_NONE"=>PokemonType.None,
        _=>throw new SpeciesDataException("UNKNOWN_TYPE",source)
    };
    public static GrowthRate ParseGrowth(string source)=>source switch
    {
        "GROWTH_MEDIUM_FAST"=>GrowthRate.MediumFast,"GROWTH_MEDIUM_SLOW"=>GrowthRate.MediumSlow,
        "GROWTH_FAST"=>GrowthRate.Fast,"GROWTH_SLOW"=>GrowthRate.Slow,"GROWTH_ERRATIC"=>GrowthRate.Erratic,"GROWTH_FLUCTUATING"=>GrowthRate.Fluctuating,
        _=>throw new SpeciesDataException("UNKNOWN_GROWTH",source)
    };
}
