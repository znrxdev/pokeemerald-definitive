using System.Collections.ObjectModel;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Emerald.Core;

/// <summary>Read-only source data. Species identifiers, national numbers and the
/// configured regional order are deliberately distinct identities.</summary>
public sealed record PokedexSpecies002
{
    public ushort SpeciesId { get; init; }
    public string Symbol { get; init; } = "";
    public int NationalNumber { get; init; }
    public int? RegionalNumber { get; init; }
    public bool IsCanonical { get; init; }
    public string Name { get; init; } = "";
    public string Category { get; init; } = "";
    public string Description { get; init; } = "";
    public int HeightDecimeters { get; init; }
    public int WeightHectograms { get; init; }
    public string Color { get; init; } = "";
    public string[] Types { get; init; } = [];
    public int PokemonScale { get; init; }
    public int PokemonOffset { get; init; }
    public int TrainerScale { get; init; }
    public int TrainerOffset { get; init; }
}

public sealed class PokedexCatalog002
{
    public const string ResourceName = "Emerald.Core.Data.pokedex-catalog-002.json";
    private static readonly Lazy<PokedexCatalog002> Source = new(() =>
    {
        using var stream = typeof(PokedexCatalog002).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidDataException("The verified Pokédex projection is absent.");
        using var reader = new StreamReader(stream);
        return Parse(reader.ReadToEnd());
    });
    public static PokedexCatalog002 Original => Source.Value;
    public IReadOnlyDictionary<ushort, PokedexSpecies002> Species { get; }
    public IReadOnlyDictionary<int, PokedexSpecies002> National { get; }
    public IReadOnlyList<PokedexSpecies002> Regional { get; }
    public IReadOnlyDictionary<string, IReadOnlyList<int>> Orders { get; }
    public IReadOnlyDictionary<string, string> SourceHashes { get; }

    private PokedexCatalog002(Document document)
    {
        Species = new ReadOnlyDictionary<ushort, PokedexSpecies002>(document.Species.ToDictionary(x => x.SpeciesId));
        National = new ReadOnlyDictionary<int, PokedexSpecies002>(document.Species.Where(x => x.IsCanonical)
            .ToDictionary(x => x.NationalNumber));
        Regional = Array.AsReadOnly(National.Values.Where(x => x.RegionalNumber > 0)
            .OrderBy(x => x.RegionalNumber).ToArray());
        Orders = new ReadOnlyDictionary<string, IReadOnlyList<int>>(document.Orders.ToDictionary(
            x => x.Key, x => (IReadOnlyList<int>)Array.AsReadOnly(x.Value.ToArray()), StringComparer.Ordinal));
        SourceHashes = new ReadOnlyDictionary<string, string>(document.SourceHashes);
    }

    public bool TrySpecies(SpeciesId id, out PokedexSpecies002 entry) => Species.TryGetValue((ushort)id, out entry!);
    public PokedexSpecies002 Entry(int nationalNumber) => National.TryGetValue(nationalNumber, out var entry)
        ? entry : throw new ArgumentOutOfRangeException(nameof(nationalNumber));

    public static PokedexCatalog002 Parse(string json)
    {
        var document = JsonSerializer.Deserialize<Document>(json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidDataException("Empty Pokédex projection.");
        if (document.Schema != 1 || document.Species is null || document.Orders is null ||
            document.SourceHashes is null || document.Species.Length == 0 || document.SourceHashes.Count == 0 ||
            document.SourceHashes.Values.Any(hash => !Regex.IsMatch(hash, "\\A[0-9a-fA-F]{64}\\z")))
            throw new InvalidDataException("Invalid Pokédex schema or source provenance.");
        if (document.Species.Select(x => x.SpeciesId).Distinct().Count() != document.Species.Length ||
            document.Species.Any(x => x.SpeciesId == 0 || x.NationalNumber <= 0 ||
                string.IsNullOrWhiteSpace(x.Name) || string.IsNullOrWhiteSpace(x.Symbol) ||
                x.HeightDecimeters < 0 || x.WeightHectograms < 0 ||
                x.Types.Length is < 1 or > 2 || x.Types.Any(string.IsNullOrWhiteSpace) ||
                x.RegionalNumber is < 0 || x.IsCanonical &&
                (x.HeightDecimeters == 0 || x.WeightHectograms == 0 ||
                 string.IsNullOrWhiteSpace(x.Category) || string.IsNullOrWhiteSpace(x.Description))))
            throw new InvalidDataException("Invalid Pokédex species fields or duplicate species identity.");
        var canonical = document.Species.Where(x => x.IsCanonical).ToArray();
        if (canonical.Length == 0 || canonical.Select(x => x.NationalNumber).Distinct().Count() != canonical.Length ||
            !canonical.Select(x => x.NationalNumber).Order().SequenceEqual(Enumerable.Range(1, canonical.Length)))
            throw new InvalidDataException("Each configured national entry needs exactly one source canonical species.");
        var regional = canonical.Where(x => x.RegionalNumber > 0).OrderBy(x => x.RegionalNumber).ToArray();
        if (!regional.Select(x => x.RegionalNumber!.Value).SequenceEqual(Enumerable.Range(1, regional.Length)))
            throw new InvalidDataException("Regional order must be contiguous and must not contain its count sentinel.");
        foreach (string name in new[] { "Alphabetical", "Weight", "Height" })
        {
            if (!document.Orders.TryGetValue(name, out var order) || order.Length != canonical.Length ||
                !order.Order().SequenceEqual(Enumerable.Range(1, canonical.Length)))
                throw new InvalidDataException("Missing, duplicate or incomplete source order: " + name);
        }
        return new(document);
    }

    private sealed class Document
    {
        public int Schema { get; init; }
        public Dictionary<string, string> SourceHashes { get; init; } = [];
        public PokedexSpecies002[] Species { get; init; } = [];
        public Dictionary<string, int[]> Orders { get; init; } = [];
    }
}
