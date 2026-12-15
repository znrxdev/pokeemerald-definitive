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
    private static readonly SpeciesMetadataTable Table = new("Emerald.Core.Data.species-metadata-002a.json");
    public static IReadOnlyDictionary<ushort, ValidatedSpeciesMetadata> ValidatedMetadata => Table.Entries;
    public static int ValidatedSpeciesCount => ValidatedMetadata.Count;
    public static int ValidatedLearnsetEntryCount => Table.LearnsetEntries;
    public static bool TryGet(ushort id, out ValidatedSpeciesMetadata metadata)
        => ValidatedMetadata.TryGetValue(id, out metadata!);
}

internal sealed class SpeciesMetadataTable
{
    private const string WildResource = "Emerald.Core.Data.wild-species-020b.json";
    internal IReadOnlyDictionary<ushort, ValidatedSpeciesMetadata> Entries
    {
        get;
    }
    internal int SelectedSpecies
    {
        get;
    }
    internal int LearnsetEntries
    {
        get;
    }

    internal SpeciesMetadataTable(string resource) : this(Load(resource), false) { }
    internal static SpeciesMetadataTable LoadEncounters() => new(LoadWild(), true);

    private SpeciesMetadataTable(DocumentModel data, bool wild)
    {
        SelectedSpecies = data.Coverage.SelectedSpecies;
        LearnsetEntries = data.Coverage.LearnsetEntries;
        // Keep source order, including multiple learnset blocks for the same species.
        var learnsets = data.Learnsets.ToLookup(row => row.SpeciesId);
        Entries = data.Species.ToDictionary(row => checked((ushort)row.Id), row =>
        {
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
            return wild ? entry with
            {
                CatchRate = checked((byte)row.CatchRate),
                ExperienceYield = checked((ushort)row.ExperienceYield),
                GenderRatio = checked((byte)row.GenderRatio),
                Friendship = checked((byte)row.Friendship),
                PerfectIVCount = checked((byte)row.PerfectIVCount)
            } : entry;
        });

        ushort ConvertId(int id) => wild && id < 0 ? ushort.MaxValue : checked((ushort)id);
    }

    private static DocumentModel Load(string resource)
    {
        using var stream = typeof(SpeciesMetadataTable).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"Missing generated species metadata resource: {resource}");
        return JsonSerializer.Deserialize<DocumentModel>(stream, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidOperationException("Generated species metadata is empty.");
    }

    private static DocumentModel LoadWild()
    {
        using var stream = typeof(SpeciesMetadataTable).Assembly.GetManifestResourceStream(WildResource)
            ?? throw new InvalidOperationException($"Missing generated wild species resource: {WildResource}");
        using var original = new MemoryStream();
        stream.CopyTo(original);
        var bytes = original.ToArray();
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var data = JsonSerializer.Deserialize<DocumentModel>(bytes, options)
            ?? throw new InvalidOperationException("Generated wild species metadata is empty.");
        using var waterStream = typeof(SpeciesMetadataTable).Assembly.GetManifestResourceStream("Emerald.Core.Data.water-species-002.json")
            ?? throw new InvalidDataException("The source water species supplement is missing.");
        var water = JsonSerializer.Deserialize<DocumentModel>(waterStream, options)
            ?? throw new InvalidDataException("The source water species supplement is empty.");
        var ids = water.Species.Select(s => s.Id).ToHashSet();
        if (water.SchemaVersion != 1 || water.Species.Count != 4 || ids.Count != 4 ||
            !string.Equals(water.BaseSha256, Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)), StringComparison.OrdinalIgnoreCase) ||
            water.SourceHashes.Count < 10 || water.SourceHashes.Values.Any(h => h.Length != 64 || !h.All(char.IsAsciiHexDigit)) ||
            data.Species.Any(s => ids.Contains(s.Id)) || !ids.SetEquals(water.Learnsets.Select(l => l.SpeciesId)) ||
            water.Learnsets.Count != ids.Count || water.Learnsets.Any(l => l.Moves.Count == 0 ||
                l.Moves.Any(m => m.Level < 0 || m.Level > 100 || m.MoveId <= 0 || string.IsNullOrWhiteSpace(m.MoveIdentifier))) ||
            water.Species.Any(s => s.Id <= 0 || s.Id > ushort.MaxValue || string.IsNullOrWhiteSpace(s.Identifier) ||
                string.IsNullOrWhiteSpace(s.Name) || s.Types.Count is < 1 or > 2 || s.TypeIds.Count != s.Types.Count ||
                s.Abilities.Count != 3 || s.AbilityIds.Count != 3 || s.PerfectIVCount != 0 ||
                !water.SourceHashes.ContainsKey(s.Source) || !water.SourceHashes.ContainsKey(s.LearnsetSource)))
            throw new InvalidDataException("The water species supplement requires source review.");
        data.Species.AddRange(water.Species);
        data.Learnsets.AddRange(water.Learnsets);
        return data;
    }

    private sealed class CoverageModel
    {
        public int SelectedSpecies
        {
            get; set;
        }
        public int LearnsetEntries
        {
            get; set;
        }
    }

    private sealed class DocumentModel
    {
        public CoverageModel Coverage { get; set; } = new();
        public int SchemaVersion
        {
            get; set;
        }
        public string BaseSha256 { get; set; } = "";
        public Dictionary<string, string> SourceHashes { get; set; } = [];
        public List<SpeciesModel> Species { get; set; } = [];
        public List<LearnsetModel> Learnsets { get; set; } = [];
    }
    private sealed class SpeciesModel
    {
        public int Id
        {
            get; set;
        }
        public string Identifier { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public BaseStatsModel BaseStats { get; set; } = new();
        public List<string> Types { get; set; } = [];
        public List<int> TypeIds { get; set; } = [];
        public int CatchRate
        {
            get; set;
        }
        public int ExpYield
        {
            get; set;
        }
        public int ExperienceYield
        {
            get => ExpYield; set => ExpYield = value;
        }
        public int GenderRatio
        {
            get; set;
        }
        public int Friendship
        {
            get; set;
        }
        public string GrowthRate { get; set; } = string.Empty;
        public List<string> Abilities { get; set; } = [];
        public List<int> AbilityIds { get; set; } = [];
        public int PerfectIVCount
        {
            get; set;
        }
        public string Source { get; set; } = string.Empty;
        public string LearnsetSource { get; set; } = string.Empty;
    }
    private sealed class BaseStatsModel
    {
        public int Hp
        {
            get; set;
        }
        public int Attack
        {
            get; set;
        }
        public int Defense
        {
            get; set;
        }
        public int Speed
        {
            get; set;
        }
        public int SpecialAttack
        {
            get; set;
        }
        public int SpecialDefense
        {
            get; set;
        }
    }
    private sealed class LearnsetModel
    {
        public int SpeciesId
        {
            get; set;
        }
        public List<LearnsetMoveModel> Moves { get; set; } = [];
    }
    private sealed class LearnsetMoveModel
    {
        public int Level
        {
            get; set;
        }
        public int MoveId
        {
            get; set;
        }
        public string MoveIdentifier { get; set; } = string.Empty;
    }
}
