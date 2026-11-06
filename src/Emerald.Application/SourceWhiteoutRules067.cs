using System.Text.Json;
using Emerald.Core;
using Emerald.World;
namespace Emerald.Application;

public sealed record HealPosition067(string Map,ushort X,ushort Y);
public sealed record WhiteoutDestination067(string Id,HealPosition067 SavedLocation,HealPosition067 Arrival,string? Healer)
{
    internal bool IsPokemonCenter => Arrival.Map.EndsWith("_POKEMON_CENTER_1F", StringComparison.Ordinal);
}

/// <summary>Reviewed GEN9 rules. This catalog does not certify map resources or a recovery scene.</summary>
public static class SourceWhiteoutRules067
{
    private sealed record Rules(int Schema,uint InitialMoney,uint MaxMoney,string[] BadgeFlags,uint[] BadgeCoefficients,WhiteoutDestination067[] Destinations);
    private static readonly Rules Data=Load();
    private static Rules Load()
    {
        using var stream=typeof(SourceWhiteoutRules067).Assembly.GetManifestResourceStream("Emerald.Application.Data.whiteout-rules-067.json")??throw new InvalidDataException("Whiteout rules missing.");
        var rules=JsonSerializer.Deserialize<Rules>(stream)??throw new InvalidDataException("Empty whiteout rules.");
        if(rules.Schema!=1||rules.MaxMoney!=WalletState.MaxMoney||rules.BadgeFlags.Length!=8||rules.BadgeCoefficients.Length!=9)throw new InvalidDataException("Unreviewed whiteout rules.");
        return rules;
    }
    public static uint InitialMoney=>Data.InitialMoney;
    public static WhiteoutDestination067 Destination(string id)=>Data.Destinations.SingleOrDefault(d=>d.Id==id)??throw new NotSupportedException("Unknown original heal location: "+id);
    internal static bool IsStandardCenter(WorldMap map)
    {
        using var header = JsonDocument.Parse(map.OriginalHeaderJson);
        return header.RootElement.TryGetProperty("layout", out var layout) &&
            layout.GetString() == "LAYOUT_POKEMON_CENTER_1F";
    }
    /// <summary>PartyPokemon currently represents non-egg members only; no egg/partner/facility claim.</summary>
    public static uint MoneyLoss(PartyState party,IReadOnlySet<string> flags,uint available)
    {
        int highest=party.Slots.Where(m=>m is not null).Select(m=>(int)m!.Pokemon.Level).DefaultIfEmpty(1).Max();
        int badges=Data.BadgeFlags.Count(flags.Contains);
        return Math.Min(available,checked((uint)highest*Data.BadgeCoefficients[badges]));
    }
}
