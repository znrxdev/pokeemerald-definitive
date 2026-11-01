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

internal static class GeneratedSpeciesMetadata
{
    private const string ResourceName = "Emerald.Core.Data.species-metadata-013b.json";
    private static readonly DocumentModel Document = Load();

    internal static IReadOnlyDictionary<ushort, ValidatedSpeciesMetadata> Entries { get; } =
        Document.Species.ToDictionary(x => checked((ushort)x.Id), ToMetadata);

    internal static int SpeciesCount => Document.Coverage.SelectedSpecies;
    internal static int LearnsetEntryCount => Document.Coverage.LearnsetEntries;

    private static ValidatedSpeciesMetadata ToMetadata(SpeciesModel species)
    {
        var learnset = Document.Learnsets
            .Where(x => x.SpeciesId == species.Id)
            .SelectMany(x => x.Moves)
            .Select(x => new ValidatedLevelUpMove(checked((ushort)x.Level), checked((ushort)x.MoveId), x.MoveIdentifier))
            .ToArray();
        return new ValidatedSpeciesMetadata(
            checked((ushort)species.Id), species.Identifier, species.Name,
            new(
                checked((byte)species.BaseStats.Hp), checked((byte)species.BaseStats.Attack),
                checked((byte)species.BaseStats.Defense), checked((byte)species.BaseStats.Speed),
                checked((byte)species.BaseStats.SpecialAttack), checked((byte)species.BaseStats.SpecialDefense)),
            species.Types, species.TypeIds.Select(checkedCast).ToArray(), species.GrowthRate,
            species.Abilities, species.AbilityIds.Select(checkedCast).ToArray(), species.Source,
            species.LearnsetSource, learnset);
    }

    private static ushort checkedCast(int value) => checked((ushort)value);

    private static DocumentModel Load()
    {
        using var stream = typeof(GeneratedSpeciesMetadata).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Missing generated species metadata resource: {ResourceName}");
        return JsonSerializer.Deserialize<DocumentModel>(stream, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
        }) ?? throw new InvalidOperationException("Generated species metadata is empty.");
    }

    private sealed class DocumentModel
    {
        public CoverageModel Coverage { get; set; } = new();
        public List<SpeciesModel> Species { get; set; } = [];
        public List<LearnsetModel> Learnsets { get; set; } = [];
    }

    private sealed class CoverageModel
    {
        public int SelectedSpecies { get; set; }
        public int LearnsetEntries { get; set; }
    }

    private sealed class SpeciesModel
    {
        public int Id { get; set; }
        public string Identifier { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public BaseStatsModel BaseStats { get; set; } = new();
        public List<string> Types { get; set; } = [];
        public List<int> TypeIds { get; set; } = [];
        public string GrowthRate { get; set; } = string.Empty;
        public List<string> Abilities { get; set; } = [];
        public List<int> AbilityIds { get; set; } = [];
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

/// <summary>Additional source-backed metadata for every species present in the
/// supported Route 101/102/103 land tables. It is kept separate from the
/// earlier migration subset so expanding wild encounters cannot silently
/// change the established catalog coverage.</summary>
internal static class GeneratedWildSpeciesMetadata
{
    private const string ResourceName = "Emerald.Core.Data.wild-species-020b.json";
    private static readonly DocumentModel Document = Load();

    internal static IReadOnlyDictionary<ushort, ValidatedSpeciesMetadata> Entries { get; } =
        Document.Species.ToDictionary(x => checked((ushort)x.Id), ToMetadata);

    private static ValidatedSpeciesMetadata ToMetadata(SpeciesModel species)
    {
        var learnset = Document.Learnsets
            .Where(x => x.SpeciesId == species.Id)
            .SelectMany(x => x.Moves)
            .Select(x => new ValidatedLevelUpMove(checked((ushort)x.Level), checked((ushort)x.MoveId), x.MoveIdentifier))
            .ToArray();
        return new ValidatedSpeciesMetadata(
            checked((ushort)species.Id), species.Identifier, species.Name,
            new(checked((byte)species.BaseStats.Hp), checked((byte)species.BaseStats.Attack),
                checked((byte)species.BaseStats.Defense), checked((byte)species.BaseStats.Speed),
                checked((byte)species.BaseStats.SpecialAttack), checked((byte)species.BaseStats.SpecialDefense)),
            species.Types, species.TypeIds.Select(checkedCast).Where(id => id != ushort.MaxValue).ToArray(), species.GrowthRate,
            species.Abilities, species.AbilityIds.Select(checkedCast).ToArray(), species.Source,
            species.LearnsetSource, learnset, checked((byte)species.CatchRate), checked((ushort)species.ExperienceYield),
            checked((byte)species.GenderRatio), checked((byte)species.Friendship), checked((byte)species.PerfectIVCount));
    }

    private static ushort checkedCast(int value) => value < 0 ? ushort.MaxValue : checked((ushort)value);

    private static DocumentModel Load()
    {
        using var stream = typeof(GeneratedWildSpeciesMetadata).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Missing generated wild species resource: {ResourceName}");
        return JsonSerializer.Deserialize<DocumentModel>(stream, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidOperationException("Generated wild species metadata is empty.");
    }

    private sealed class DocumentModel
    {
        public List<SpeciesModel> Species { get; set; } = [];
        public List<LearnsetModel> Learnsets { get; set; } = [];
    }
    private sealed class SpeciesModel
    {
        public int Id { get; set; }
        public string Identifier { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public BaseStatsModel BaseStats { get; set; } = new();
        public List<string> Types { get; set; } = [];
        public List<int> TypeIds { get; set; } = [];
        public int CatchRate { get; set; }
        public int ExpYield { get; set; }
        public int ExperienceYield { get => ExpYield; set => ExpYield = value; }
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
