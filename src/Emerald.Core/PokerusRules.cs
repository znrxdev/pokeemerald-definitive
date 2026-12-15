using System.Text.Json;
namespace Emerald.Core;

/// <summary>Logical packed byte from explicit persistent ownership; no infection RNG or native save layout.</summary>
public static class PokerusRules
{
    private sealed record Rules(int Schema, bool DefaultEnabled, int StorageBits, int DaysMask, int StrainMask, int StrainShift, int EffortMultiplier);
    private static readonly Rules Data = Load();
    private static Rules Load()
    {
        using var stream = typeof(PokerusRules).Assembly.GetManifestResourceStream("Emerald.Core.Data.pokerus-121.json")!;
        var data = JsonSerializer.Deserialize<Rules>(stream) ?? throw new InvalidDataException("Missing Pokerus source profile.");
        if (data.Schema != 1 || data.StorageBits != 8 || data.DaysMask != 15 || data.StrainMask != 240 || data.StrainShift != 4 || data.EffortMultiplier != 2)
            throw new InvalidDataException("Unreviewed Pokerus byte contract.");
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
