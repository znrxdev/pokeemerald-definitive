using System.Text.Json;

namespace Emerald.Core;

/// <summary>Expanded source-backed species catalog. It is additive: the
/// bounded catalog remains the default gameplay contract until each mechanic
/// has an executable parity vector.</summary>
public static class CompleteSpeciesCatalog
{
    private const string ResourceName = "Emerald.Core.Data.species-metadata-002a.json";
    private static readonly Document Data = Load();
    public static IReadOnlyDictionary<ushort, ValidatedSpeciesMetadata> ValidatedMetadata { get; } = Data.Species
        .ToDictionary(x => checked((ushort)x.Id), ToMetadata);
    public static int ValidatedSpeciesCount => ValidatedMetadata.Count;
    public static int ValidatedLearnsetEntryCount => Data.Coverage.LearnsetEntries;
    public static bool TryGet(ushort id, out ValidatedSpeciesMetadata metadata)
        => ValidatedMetadata.TryGetValue(id, out metadata!);

    private static ValidatedSpeciesMetadata ToMetadata(Species x)
    {
        var moves = Data.Learnsets.Where(l => l.SpeciesId == x.Id).SelectMany(l => l.Moves)
            .Select(m => new ValidatedLevelUpMove(checked((ushort)m.Level), checked((ushort)m.MoveId), m.MoveIdentifier)).ToArray();
        return new ValidatedSpeciesMetadata(checked((ushort)x.Id), x.Identifier, x.Name,
            new(checked((byte)x.BaseStats.Hp), checked((byte)x.BaseStats.Attack), checked((byte)x.BaseStats.Defense), checked((byte)x.BaseStats.Speed), checked((byte)x.BaseStats.SpecialAttack), checked((byte)x.BaseStats.SpecialDefense)),
            x.Types, x.TypeIds.Select(checkedCast).ToArray(), x.GrowthRate, x.Abilities, x.AbilityIds.Select(checkedCast).ToArray(), x.Source, x.LearnsetSource, moves);
    }
    private static ushort checkedCast(int value) => checked((ushort)value);
    private static Document Load()
    {
        using var stream = typeof(CompleteSpeciesCatalog).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Missing generated species metadata resource: {ResourceName}");
        return JsonSerializer.Deserialize<Document>(stream, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidOperationException("Complete generated species metadata is empty.");
    }
    private sealed class Document { public Coverage Coverage { get; set; } = new(); public List<Species> Species { get; set; } = []; public List<Learnset> Learnsets { get; set; } = []; }
    private sealed class Coverage { public int LearnsetEntries { get; set; } }
    private sealed class Species { public int Id { get; set; } public string Identifier { get; set; } = string.Empty; public string Name { get; set; } = string.Empty; public Stats BaseStats { get; set; } = new(); public List<string> Types { get; set; } = []; public List<int> TypeIds { get; set; } = []; public string GrowthRate { get; set; } = string.Empty; public List<string> Abilities { get; set; } = []; public List<int> AbilityIds { get; set; } = []; public string Source { get; set; } = string.Empty; public string LearnsetSource { get; set; } = string.Empty; }
    private sealed class Stats { public int Hp { get; set; } public int Attack { get; set; } public int Defense { get; set; } public int Speed { get; set; } public int SpecialAttack { get; set; } public int SpecialDefense { get; set; } }
    private sealed class Learnset { public int SpeciesId { get; set; } public List<LearnsetMove> Moves { get; set; } = []; }
    private sealed class LearnsetMove { public int Level { get; set; } public int MoveId { get; set; } public string MoveIdentifier { get; set; } = string.Empty; }
}
