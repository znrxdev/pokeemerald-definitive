using System.Text.Json;
namespace Emerald.Core;

public sealed record PokerusDraw(string Tag, ushort Sample, int Value, Sfc32State Before, Sfc32State After);
public sealed record PostBattlePokerusResult(Sfc32State Before, Sfc32State After, IReadOnlyList<PokerusDraw> Draws, int? InfectedSlot, IReadOnlyList<int> ChangedSlots);

/// <summary>Explicit default non-link return callbacks. No calendar, eggs or unknown legacy ownership is inferred.</summary>
public static class PostBattlePokerus
{
    private sealed record Profile(int Schema, bool DefaultEnabled, int InfectionOdds, int SpreadOdds, int[] StrainWeights);
    private static readonly Profile Data = Load();
    private static Profile Load()
    {
        using var stream = typeof(PostBattlePokerus).Assembly.GetManifestResourceStream("Emerald.Core.Data.pokerus-exit-122.json")!;
        var p = JsonSerializer.Deserialize<Profile>(stream) ?? throw new InvalidDataException("Missing Pokerus exit profile.");
        if (p.Schema != 1 || !p.DefaultEnabled || p.InfectionOdds != 3 || p.SpreadOdds != 21846 || !p.StrainWeights.SequenceEqual(new[] { 0, 31, 31, 31, 31, 31, 31, 31, 0, 1, 1, 1, 1, 1, 1, 1 }))
            throw new InvalidDataException("Unreviewed Pokerus exit profile.");
        return p;
    }
    public static void ValidateParty(PartyState party)
    {
        if (party.Slots.OfType<PartyPokemon>().Any(m => !m.Pokerus.HasValue))
            throw new NotSupportedException("Postbattle Pokerus requires explicit persistent bytes for every party member.");
    }
    public static PostBattlePokerusResult CompleteNormalBattle(PartyState party, ref Sfc32Random random)
    {
        ValidateParty(party);
        if (random.Capture().Stream != 1)
            throw new NotSupportedException("Source Pokerus callbacks require the owned STREAM1.");
        var before = random.Capture();
        var trial = random;
        var draws = new List<PokerusDraw>();
        var members = party.Slots.ToArray();
        var bytes = members.Select(m => m?.Pokerus ?? 0).ToArray();
        int? infected = null;
        int Draw(string tag, int maximum)
        {
            var previous = trial.Capture();
            ushort sample = trial.Next16();
            int value = (int)((uint)(maximum + 1) * sample >> 16);
            draws.Add(new(tag, sample, value, previous, trial.Capture()));
            return value;
        }
        if (!PokerusRules.HasContagiousMember(party) && Draw("RNG_POKERUS_INFECTION", 65535) < Data.InfectionOdds)
        {
            var candidates = Enumerable.Range(0, PartyState.MaxPartySize).Where(i => members[i] is not null && bytes[i] == 0).ToArray();
            if (candidates.Length > 0)
            {
                int slot = candidates[Draw("RNG_POKERUS_PARTY_MEMBER", candidates.Length - 1)];
                int bucket = Draw("RNG_POKERUS_STRAIN_DISTRIBUTION", Data.StrainWeights.Sum() - 1), strain = 0;
                while (strain < Data.StrainWeights.Length - 1 && bucket >= Data.StrainWeights[strain])
                    bucket -= Data.StrainWeights[strain++];
                bytes[slot] = (byte)((strain << 4) | ((strain % 4) + 1));
                infected = slot;
            }
        }
        if (Draw("RNG_POKERUS_SPREAD", 65535) < Data.SpreadOdds)
        {
            for (int i = 0; i < PartyState.MaxPartySize; i++)
            {
                if (members[i] is null || !PokerusRules.IsContagious(bytes[i]))
                    continue;
                byte donor = bytes[i];
                if (i > 0 && bytes[i - 1] == 0)
                    bytes[i - 1] = donor;
                if (i < PartyState.MaxPartySize - 1 && bytes[i + 1] == 0)
                {
                    bytes[i + 1] = donor;
                    i++;
                }
            }
        }
        var changes = Enumerable.Range(0, PartyState.MaxPartySize).Where(i => members[i] is not null && members[i]!.Pokerus != bytes[i]).ToArray();
        var replacements = changes.ToDictionary(i => i, i => members[i]! with { Pokerus = bytes[i] });
        foreach (var member in replacements.Values)
            member.Validate();
        foreach (int slot in changes)
            party.UpdateSlot(slot, _ => replacements[slot]);
        random = trial;
        return new(before, trial.Capture(), draws.AsReadOnly(), infected, Array.AsReadOnly(changes));
    }
}
