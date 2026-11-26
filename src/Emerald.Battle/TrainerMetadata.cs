using System.Text.Json;

namespace Emerald.Battle;

public sealed record ValidatedTrainerMonMetadata(string Species, ushort SpeciesId, byte Level, IReadOnlyList<string> Moves, string? HeldItem = null);
public sealed record ValidatedTrainerMetadata(
    string Symbol, string Name, string ClassName, string Ai, bool DoubleBattle,
    IReadOnlyList<ValidatedTrainerMonMetadata> Party);

/// <summary>Source-backed trainer metadata; it is intentionally not yet an AI or save model.</summary>
public static class TrainerCatalog
{
    private static readonly IReadOnlyDictionary<string, ValidatedTrainerMetadata> Entries = Load();
    private static readonly IReadOnlyDictionary<string, ValidatedTrainerMetadata> CompleteEntries = Load("Emerald.Battle.Data.trainer-metadata-002a.json");
    public static IReadOnlyDictionary<string, ValidatedTrainerMetadata> ValidatedMetadata => Entries;
    public static IReadOnlyDictionary<string, ValidatedTrainerMetadata> CompleteValidatedMetadata => CompleteEntries;

    public static ValidatedTrainerMetadata Get(string symbol)
        => Entries.TryGetValue(symbol, out var value)
            ? value
            : ProjectTrainerCatalog.Metadata(symbol) ?? throw new KeyNotFoundException($"Trainer {symbol} is not in the migrated catalog.");

    public static ValidatedTrainerMetadata GetComplete(string symbol)
        => CompleteEntries.TryGetValue(symbol, out var value)
            ? value
            : ProjectTrainerCatalog.Metadata(symbol) ?? throw new KeyNotFoundException($"Trainer {symbol} is not in the complete Expansion catalog.");

    private static IReadOnlyDictionary<string, ValidatedTrainerMetadata> Load(string resourceName = "Emerald.Battle.Data.trainer-metadata-015a.json")
    {
        using var stream = typeof(TrainerCatalog).Assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException("Missing generated trainer metadata resource.");
        var document = JsonSerializer.Deserialize<TrainerDocument>(stream, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidOperationException("Generated trainer metadata is empty.");
        return document.Records.ToDictionary(record => record.Symbol, StringComparer.Ordinal);
    }

    private sealed class TrainerDocument
    {
        public List<ValidatedTrainerMetadata> Records { get; set; } = [];
    }
}
