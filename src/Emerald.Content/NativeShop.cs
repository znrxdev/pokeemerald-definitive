using Emerald.Core;

namespace Emerald.Content;

public sealed record NativeShopStock(string[] Items, string? RequiredFlag = null);

/// <summary>El primer surtido cuya condición se cumpla gana. El último es el surtido inicial.</summary>
public sealed record NativeShop(NativeShopStock[] Stock)
{
    // El catálogo de objetos también contiene artículos que el motor aún no puede vender.
    public static IReadOnlyList<string> AvailableItems => SourceShopCatalog.ReviewedItems;

    public static NativeShop? FromCampaign(string map) =>
        SourceShopCatalog.StockForMap(map) is { } rows
            ? new(rows.Select(row => new NativeShopStock(row.Items.ToArray(), row.RequiredFlag)).ToArray())
            : null;

    public string? Validate(string? mapId = null)
    {
        if (Stock is not { Length: > 0 })
            return "Provide at least one shop inventory.";

        var registered = mapId is null ? null : SourceShopCatalog.StockForMap(mapId);
        if (mapId is not null && registered is null)
            return $"No campaign clerk or purchase record section is registered for '{mapId}'.";
        if (registered is not null && registered.Count != Stock.Length)
            return $"Keep all {registered.Count} inventory stages of '{mapId}'.";

        var conditions = new HashSet<string>(StringComparer.Ordinal);
        for (int index = 0; index < Stock.Length; index++)
        {
            var row = Stock[index];
            if (row?.Items is not { Length: > 0 })
                return $"stock/{index}: Provide at least one item.";
            if (index == Stock.Length - 1)
            {
                if (row.RequiredFlag is not null)
                    return $"stock/{index}: Leave the final inventory unconditional.";
            }
            else if (row.RequiredFlag is not { } flag || !flag.StartsWith("FLAG_", StringComparison.Ordinal) ||
                flag.Length == 5 || !NativeContentValidation.IsId(flag) || !conditions.Add(flag))
                return $"stock/{index}: Choose a unique campaign flag.";

            if (registered is not null && row.RequiredFlag != registered[index].RequiredFlag)
                return $"stock/{index}: Preserve the campaign flag '{registered[index].RequiredFlag}' for '{mapId}'.";

            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int item = 0; item < row.Items.Length; item++)
            {
                string id = row.Items[item];
                if (!AvailableItems.Contains(id, StringComparer.Ordinal))
                    return $"stock/{index}/items/{item}: Unsupported shop item '{id}'.";
                if (!seen.Add(id))
                    return $"stock/{index}/items/{item}: Duplicate shop item '{id}'.";
            }
        }
        return null;
    }
}
