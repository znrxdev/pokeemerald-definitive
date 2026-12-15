using System.Text.Json;
using Emerald.Core;
using Emerald.World;
namespace Emerald.Application;

public sealed record HealPosition(string Map,ushort X,ushort Y);
public sealed record WhiteoutDestination(string Id,HealPosition SavedLocation,HealPosition Arrival,string? Healer)
{
    internal bool IsPokemonCenter => Arrival.Map.EndsWith("_POKEMON_CENTER_1F", StringComparison.Ordinal);
}

/// <summary>Reviewed GEN9 rules. This catalog does not certify map resources or a recovery scene.</summary>
public static class SourceWhiteoutRules
{
    private sealed record Rules(int Schema,uint InitialMoney,uint MaxMoney,string[] BadgeFlags,uint[] BadgeCoefficients,WhiteoutDestination[] Destinations);
    private static readonly Rules Data=Load();
    private static Rules Load()
    {
        var rules = ApplicationData.Read<Rules>("whiteout-rules.json");
        if(rules.Schema!=1||rules.MaxMoney!=WalletState.MaxMoney||rules.BadgeFlags.Length!=8||rules.BadgeCoefficients.Length!=9)throw new InvalidDataException("Unreviewed whiteout rules.");
        return rules;
    }
    public static uint InitialMoney=>Data.InitialMoney;
    public static WhiteoutDestination Destination(string id)=>Data.Destinations.SingleOrDefault(d=>d.Id==id)??throw new NotSupportedException("Unknown original heal location: "+id);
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
