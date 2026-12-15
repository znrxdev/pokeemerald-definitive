using System.Text.Json;
namespace Emerald.Core;

/// <summary>Logical packed byte from explicit persistent ownership; no infection RNG or native save layout.</summary>
public static class PokerusRules
{
    private sealed record Rules(int Schema, bool DefaultEnabled, int StorageBits, int DaysMask,
        int StrainMask, int StrainShift, int EffortMultiplier, int InfectionOdds, int SpreadOdds,
        int[] StrainWeights);

    private static readonly Rules Data = Load();

    internal static int InfectionOdds => Data.InfectionOdds;
    internal static int SpreadOdds => Data.SpreadOdds;
    internal static ReadOnlySpan<int> StrainWeights => Data.StrainWeights;
    internal static int TotalWeight { get; } = Data.StrainWeights.Sum();

    private static Rules Load()
    {
        using var stream = typeof(PokerusRules).Assembly.GetManifestResourceStream("Emerald.Core.Data.pokerus-rules.json")
            ?? throw new InvalidDataException("Missing Pokerus rules.");
        var data = JsonSerializer.Deserialize<Rules>(stream);
        if (data is not { Schema: 1, DefaultEnabled: true, StorageBits: 8, DaysMask: 15,
            StrainMask: 240, StrainShift: 4, EffortMultiplier: 2, InfectionOdds: 3, SpreadOdds: 21846,
            StrainWeights: [0, 31, 31, 31, 31, 31, 31, 31, 0, 1, 1, 1, 1, 1, 1, 1] })
            throw new InvalidDataException("Unreviewed Pokerus profile.");
        return data;
    }

    public static bool IsContagious(byte? value) => (value.GetValueOrDefault() & Data.DaysMask) != 0;

    public static byte AdvanceDays(byte value, ushort days)
    {
        if (!IsContagious(value))
            return value;
        int left = Math.Max(0, (value & Data.DaysMask) - days);
        int strain = value & Data.StrainMask;
        if (left == 0 && strain == 0)
            strain = 1 << Data.StrainShift;
        return (byte)(strain | left);
    }

    public static bool HasContagiousMember(PartyState party) =>
        party.Slots.Any(member => IsContagious(member?.Pokerus));

    // Unknown legacy metadata keeps the existing ordinary reward profile; it
    // is not converted to a known clean byte or certified as source-conformant.
    public static int ExplicitEffortMultiplier(byte? raw) => Data.DefaultEnabled && raw is > 0 ? Data.EffortMultiplier : 1;
}
