using System.Text.Json;
using Emerald.Core;

namespace Emerald.Content;

public sealed record UnlockPokedexAction : NativeAction;
public sealed record FanfareAction(string Track) : NativeAction;
public sealed record WaitFanfareAction : NativeAction;

public static class FanfareCatalog
{
    private sealed record Rules(int Schema, Dictionary<string, int> Durations);
    private static readonly Rules Data = Load();

    private static Rules Load()
    {
        using var stream = typeof(FanfareCatalog).Assembly.GetManifestResourceStream("Emerald.Content.Data.fanfare-rules-067.json")
            ?? throw new InvalidDataException("Fanfare source rules missing.");
        var rules = JsonSerializer.Deserialize<Rules>(stream) ?? throw new InvalidDataException("Empty fanfare rules.");
        if (rules.Schema != 1 || rules.Durations.Values.Any(v => v <= 0))
            throw new InvalidDataException("Invalid fanfare duration catalog.");
        return rules;
    }
    public static IEnumerable<string> Tracks => Data.Durations.Keys;
    public static bool Supports(string? track) => track is not null && Data.Durations.ContainsKey(track);
    public static bool TryGetDuration(string track, out int ticks) => Data.Durations.TryGetValue(track, out ticks);
}

public static class GiftItemNames
{
    public static string? Plural(ItemId item, string name)
    {
        if (SourceBerryItemCatalog002.TryGet(item, out var berry)) return berry.Plural;
        return item is ItemId.Potion or ItemId.PokeBall or ItemId.GreatBall or ItemId.PremierBall or
            ItemId.SuperPotion or ItemId.Repel or ItemId.ParalyzeHeal || (ushort)item is 43 or 47 ? name + "s" : null;
    }
}
