using System.Text.Json;
using System.Text.Json.Serialization;

namespace Emerald.Core;

public sealed record ShopInventory(string Label, string? RequiredFlag, IReadOnlyList<string> Items);

/// <summary>Registered shops share stock, progression conditions and their shopping record location.</summary>
public static class SourceShopCatalog
{
    private sealed record Shop(string Map, [property: JsonRequired] byte Section, ShopInventory[] Stock);
    private sealed record Document(int Schema, Shop[] Shops);
    private static readonly IReadOnlyDictionary<string, Shop> Shops = Load();
    private static readonly IReadOnlyDictionary<string, ShopInventory> Inventories = Shops.Values
        .SelectMany(shop => shop.Stock).ToDictionary(inventory => inventory.Label, StringComparer.Ordinal);

    public static ShopInventory Select(string map, Func<string, bool> hasFlag) =>
        GetShop(map).Stock.First(inventory => inventory.RequiredFlag is null || hasFlag(inventory.RequiredFlag));

    public static ShopInventory GetInventory(string label) => Inventories.TryGetValue(label, out var inventory)
        ? inventory : throw new NotSupportedException("Unregistered shop inventory: " + label);

    public static byte RegionSection(string map) => GetShop(map).Section;

    // El conversor necesita todas las fases en orden, no solo la visible para la partida actual.
    public static IReadOnlyList<ShopInventory>? StockForMap(string map) =>
        Shops.TryGetValue(map, out var shop) ? Array.AsReadOnly(shop.Stock) : null;

    public static IReadOnlyList<string> ReviewedItems { get; } = Array.AsReadOnly(Inventories.Values
        .SelectMany(inventory => inventory.Items).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray());

    private static Shop GetShop(string map) => Shops.TryGetValue(map, out var shop)
        ? shop : throw new NotSupportedException("No registered shop in " + map);

    private static IReadOnlyDictionary<string, Shop> Load()
    {
        using var stream = typeof(SourceShopCatalog).Assembly.GetManifestResourceStream(
            "Emerald.Core.Data.campaign-shop-catalog.json") ??
            throw new InvalidDataException("The campaign shop catalog is missing.");
        if (JsonSerializer.Deserialize<Document>(stream) is not { Schema: 1, Shops.Length: > 0 } document)
            throw new InvalidDataException("Invalid campaign shop catalog.");

        var shops = new Dictionary<string, Shop>(StringComparer.Ordinal);
        var labels = new HashSet<string>(StringComparer.Ordinal);
        foreach (var shop in document.Shops)
        {
            if (string.IsNullOrWhiteSpace(shop.Map) || shop.Stock is not { Length: > 0 }
                || shop.Stock[^1].RequiredFlag is not null
                || shop.Stock.Take(shop.Stock.Length - 1).Any(stock => string.IsNullOrWhiteSpace(stock.RequiredFlag))
                || shop.Stock.Select(stock => stock.RequiredFlag).Distinct(StringComparer.Ordinal).Count() != shop.Stock.Length)
                throw new InvalidDataException("A shop needs unique conditions and one final default inventory.");

            var inventories = new List<ShopInventory>();
            foreach (var inventory in shop.Stock)
            {
                if (string.IsNullOrWhiteSpace(inventory.Label) || !labels.Add(inventory.Label)
                    || inventory.Items is not { Count: > 0 }
                    || inventory.Items.Distinct(StringComparer.Ordinal).Count() != inventory.Items.Count
                    || inventory.Items.Any(item => !ItemCatalog.TryResolveRuntimeId(item, out _)))
                    throw new InvalidDataException("Invalid or duplicate shop inventory: " + inventory.Label);
                inventories.Add(inventory with { Items = Array.AsReadOnly(inventory.Items.ToArray()) });
            }
            if (!shops.TryAdd(shop.Map, shop with { Stock = inventories.ToArray() }))
                throw new InvalidDataException("Duplicate shop map: " + shop.Map);
        }
        return shops;
    }
}
