using System.Text.Json;

namespace Emerald.Core;

public sealed record ValidatedLevelUpMove(ushort Level, ushort MoveId, string MoveIdentifier);

public sealed record ValidatedSpeciesMetadata(
    ushort Id,
    string Identifier,
    string Name,
    BaseStats BaseStats,
    IReadOnlyList<string> Types,
    IReadOnlyList<ushort> TypeIds,
    string GrowthRate,
    IReadOnlyList<string> Abilities,
    IReadOnlyList<ushort> AbilityIds,
    string Source,
    string LearnsetSource,
    IReadOnlyList<ValidatedLevelUpMove> Learnset,
    byte CatchRate = 45,
    ushort ExperienceYield = 50,
    byte GenderRatio = 127,
    byte Friendship = 50,
    byte PerfectIVCount = 0);

/// <summary>The full catalogue has independent coverage from the playable subset.</summary>
public static class CompleteSpeciesCatalog
{
    internal static readonly SpeciesMetadataTable Table = SpeciesMetadataTable.LoadCatalog();
    public static IReadOnlyDictionary<ushort, ValidatedSpeciesMetadata> ValidatedMetadata => Table.Entries;
    public static int ValidatedSpeciesCount => ValidatedMetadata.Count;
    public static int ValidatedLearnsetEntryCount => Table.LearnsetEntries;
    public static bool TryGet(ushort id, out ValidatedSpeciesMetadata metadata)
        => ValidatedMetadata.TryGetValue(id, out metadata!);
}

internal sealed class SpeciesMetadataTable
{
    internal IReadOnlyDictionary<ushort, ValidatedSpeciesMetadata> Entries { get; }
    internal IReadOnlyDictionary<ushort, ValidatedSpeciesMetadata> Selection { get; }
    internal int LearnsetEntries { get; }

    internal static SpeciesMetadataTable LoadCatalog() => new(Load("Emerald.Core.Data.species-metadata.json"), false);
    internal static SpeciesMetadataTable LoadEncounters() => new(Load("Emerald.Core.Data.wild-species.json"), true);

    private SpeciesMetadataTable(DocumentModel data, bool wild)
    {
        if (wild) ValidateEncounters(data);
        else if (data.SchemaVersion != 3 || data.Selection is null || data.Selection.SchemaVersion != 2)
            throw new InvalidDataException("Missing species selection or invalid metadata schema.");

        // Keep source order, including multiple learnset blocks for the same species.
        var learnsets = data.Learnsets.ToLookup(row => row.SpeciesId);
        Entries = data.Species.ToDictionary(row => checked((ushort)row.Id), row =>
        {
            if (wild && row.UseCatalog)
            {
                if (learnsets.Contains(row.Id) || !CompleteSpeciesCatalog.TryGet(checked((ushort)row.Id), out var shared))
                    throw new InvalidDataException($"Invalid encounter catalogue reference {row.Id}.");
                // The encounter projection owns acquisition facts and its own extraction paths.
                return WithEncounterFacts(shared with { Source = row.Source, LearnsetSource = row.LearnsetSource }, row);
            }
            var moves = learnsets[row.Id].SelectMany(group => group.Moves)
                .Select(move => new ValidatedLevelUpMove(checked((ushort)move.Level),
                    checked((ushort)move.MoveId), move.MoveIdentifier)).ToArray();
            var stats = row.BaseStats;
            var types = row.TypeIds.Select(ConvertId);
            var entry = new ValidatedSpeciesMetadata(checked((ushort)row.Id), row.Identifier, row.Name,
                new(checked((byte)stats.Hp), checked((byte)stats.Attack), checked((byte)stats.Defense),
                    checked((byte)stats.Speed), checked((byte)stats.SpecialAttack), checked((byte)stats.SpecialDefense)),
                row.Types, types.Where(id => !wild || id != ushort.MaxValue).ToArray(), row.GrowthRate,
                row.Abilities, row.AbilityIds.Select(ConvertId).ToArray(), row.Source, row.LearnsetSource, moves);
            return wild ? WithEncounterFacts(entry, row) : entry;
        });
        LearnsetEntries = Entries.Values.Sum(entry => entry.Learnset.Count);
        Selection = wild ? Entries : Select(data.Selection!, data.Coverage);

        ushort ConvertId(int id) => wild && id < 0 ? ushort.MaxValue : checked((ushort)id);
    }

    private static ValidatedSpeciesMetadata WithEncounterFacts(ValidatedSpeciesMetadata entry, SpeciesModel row) =>
        entry with
        {
            CatchRate = checked((byte)row.CatchRate),
            ExperienceYield = checked((ushort)row.ExperienceYield),
            GenderRatio = checked((byte)row.GenderRatio),
            Friendship = checked((byte)row.Friendship),
            PerfectIVCount = checked((byte)row.PerfectIVCount)
        };

    private IReadOnlyDictionary<ushort, ValidatedSpeciesMetadata> Select(SelectionModel selection, CoverageModel full)
    {
        var selected = new Dictionary<ushort, ValidatedSpeciesMetadata>();
        foreach (ushort id in selection.Ids)
            if (!Entries.TryGetValue(id, out var entry) || !selected.TryAdd(id, entry))
                throw new InvalidDataException($"Unknown or duplicate species in selection: {id}.");
        if (full.SelectedSpecies != Entries.Count || full.LearnsetEntries != LearnsetEntries ||
            selection.Coverage.SelectedSpecies != selected.Count ||
            selection.Coverage.LearnsetEntries != selected.Values.Sum(entry => entry.Learnset.Count))
            throw new InvalidDataException("Species coverage differs from its declared profile.");
        return selected;
    }

    private static DocumentModel Load(string resource)
    {
        using var stream = typeof(SpeciesMetadataTable).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"Missing generated species metadata resource: {resource}");
        return JsonSerializer.Deserialize<DocumentModel>(stream, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidOperationException("Generated species metadata is empty.");
    }

    private static void ValidateEncounters(DocumentModel data)
    {
        var ids = data.WaterIds.ToHashSet();
        var hashes = data.Provenance?.WaterSourceHashes;
        var water = data.Species.Where(row => ids.Contains(row.Id)).ToArray();
        var local = data.Species.Where(row => !row.UseCatalog).Select(row => row.Id).ToHashSet();
        if (data.SchemaVersion != 2 || ids.Count != 4 || data.WaterIds.Length != ids.Count ||
            water.Length != ids.Count || !ids.IsSubsetOf(local) ||
            hashes is null || hashes.Count < 10 || hashes.Values.Any(h => h.Length != 64 || !h.All(char.IsAsciiHexDigit)) ||
            !local.SetEquals(data.Learnsets.Select(l => l.SpeciesId)) || data.Learnsets.Count != local.Count ||
            data.Learnsets.Any(l => l.Moves.Count == 0 ||
                l.Moves.Any(m => m.Level < 0 || m.Level > 100 || m.MoveId <= 0 || string.IsNullOrWhiteSpace(m.MoveIdentifier))) ||
            water.Any(s => s.Id <= 0 || s.Id > ushort.MaxValue || string.IsNullOrWhiteSpace(s.Identifier) ||
                string.IsNullOrWhiteSpace(s.Name) || s.Types.Count is < 1 or > 2 || s.TypeIds.Count != s.Types.Count ||
                s.Abilities.Count != 3 || s.AbilityIds.Count != 3 || s.PerfectIVCount != 0 ||
                !hashes.ContainsKey(s.Source) || !hashes.ContainsKey(s.LearnsetSource)))
            throw new InvalidDataException("Invalid encounter metadata or water coverage.");
    }

    private sealed record SelectionModel(int SchemaVersion, ushort[] Ids, CoverageModel Coverage);
    private sealed record Extraction(Dictionary<string, string> WaterSourceHashes);

    private sealed class CoverageModel
    {
        public int SelectedSpecies { get; set; }
        public int LearnsetEntries { get; set; }
    }

    private sealed class DocumentModel
    {
        public CoverageModel Coverage { get; set; } = new();
        public int SchemaVersion { get; set; }
        public SelectionModel? Selection { get; set; }
        public int[] WaterIds { get; set; } = [];
        public Extraction? Provenance { get; set; }
        public List<SpeciesModel> Species { get; set; } = [];
        public List<LearnsetModel> Learnsets { get; set; } = [];
    }
    private sealed class SpeciesModel
    {
        public bool UseCatalog { get; set; }
        public int Id { get; set; }
        public string Identifier { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public BaseStatsModel BaseStats { get; set; } = new();
        public List<string> Types { get; set; } = [];
        public List<int> TypeIds { get; set; } = [];
        public int CatchRate { get; set; }
        public int ExpYield { get; set; }
        public int ExperienceYield
        {
            get => ExpYield; set => ExpYield = value;
        }
        public int GenderRatio { get; set; }
        public int Friendship { get; set; }
        public string GrowthRate { get; set; } = string.Empty;
        public List<string> Abilities { get; set; } = [];
        public List<int> AbilityIds { get; set; } = [];
        public int PerfectIVCount { get; set; }
        public string Source { get; set; } = string.Empty;
        public string LearnsetSource { get; set; } = string.Empty;
    }
    private sealed class BaseStatsModel
    {
        public int Hp { get; set; }
        public int Attack { get; set; }
        public int Defense { get; set; }
        public int Speed { get; set; }
        public int SpecialAttack { get; set; }
        public int SpecialDefense { get; set; }
    }
    private sealed class LearnsetModel
    {
        public int SpeciesId { get; set; }
        public List<LearnsetMoveModel> Moves { get; set; } = [];
    }
    private sealed class LearnsetMoveModel
    {
        public int Level { get; set; }
        public int MoveId { get; set; }
        public string MoveIdentifier { get; set; } = string.Empty;
    }
}
