using System.Text.Json;

namespace Emerald.Core;

public sealed record ValidatedItemMetadata(
    ushort Id, string Identifier, string Name, uint Price,
    string? Pocket, string? UseType, string? BattleUsage, string Source)
{
    public string? Description { get; init; }
    public bool OrdinaryTransferReviewed { get; init; }
}

/// <summary>Source-backed item parameters. Effects remain owned by the
/// production item-use services and are not inferred from imported metadata.</summary>
public static class ItemCatalog
{
    private const string ResourceName = "Emerald.Core.Data.items-metadata-002a.json";
    private static readonly IReadOnlyDictionary<ushort, ValidatedItemMetadata> Entries = Load();
    public static IReadOnlyDictionary<ushort, ValidatedItemMetadata> ValidatedMetadata => Entries;
    public static bool TryGet(ushort id, out ValidatedItemMetadata metadata) => Entries.TryGetValue(id, out metadata!);
    public static ValidatedItemMetadata Get(ushort id) => Entries.TryGetValue(id, out var item)
        ? item
        : throw new KeyNotFoundException($"Item {id} is not in the generated safe catalog.");

    /// <summary>
    /// Resolves a source identifier to the small executable item identity
    /// boundary. The generated catalog is deliberately larger than the
    /// runtime enum, so metadata-only items fail closed instead of being
    /// silently treated as executable. A runtime enum entry may predate the
    /// generated metadata slice; that is still a valid identity join.
    /// </summary>
    public static bool TryResolveRuntimeId(string identifier, out ItemId item)
    {
        item = default;
        if (string.IsNullOrWhiteSpace(identifier)) return false;

        var normalized = NormalizeIdentifier(identifier);
        foreach (var candidate in Enum.GetValues<ItemId>())
        {
            if (NormalizeIdentifier(candidate.ToString()) != normalized) continue;
            item = candidate;
            return true;
        }

        return false;
    }

    public static ItemId ResolveRuntimeId(string identifier)
        => TryResolveRuntimeId(identifier, out var item)
            ? item
            : throw new NotSupportedException($"Item {identifier} has validated metadata but no executable C# item identity.");

    private static string NormalizeIdentifier(string identifier)
    {
        var normalized = identifier.Trim();
        if (normalized.StartsWith("ITEM_", StringComparison.OrdinalIgnoreCase))
            normalized = normalized[5..];
        return normalized.Replace("_", string.Empty, StringComparison.Ordinal)
            .Replace("-", string.Empty, StringComparison.Ordinal)
            .Replace(" ", string.Empty, StringComparison.Ordinal)
            .ToUpperInvariant();
    }

    private static IReadOnlyDictionary<ushort, ValidatedItemMetadata> Load()
    {
        using var stream = typeof(ItemCatalog).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Missing generated item metadata resource: {ResourceName}");
        var doc = JsonSerializer.Deserialize<Document>(stream, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidOperationException("Generated item metadata is empty.");
        return doc.Items.ToDictionary(x => checked((ushort)x.Id), x => new ValidatedItemMetadata(
            checked((ushort)x.Id), x.Identifier, x.Name, checked((uint)x.Price), x.Pocket, x.UseType, x.BattleUsage, x.Source)
        {
            Description = x.Description,
            OrdinaryTransferReviewed = x.OrdinaryTransferReviewed
        });
    }

    private sealed class Document { public List<Item> Items { get; set; } = []; }
    private sealed class Item
    {
        public int Id { get; set; }
        public string Identifier { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public int Price { get; set; }
        public string? Pocket { get; set; }
        public string? UseType { get; set; }
        public string? BattleUsage { get; set; }
        public string Source { get; set; } = string.Empty;
        public string? Description { get; set; }
        public bool OrdinaryTransferReviewed { get; set; }
    }
}
