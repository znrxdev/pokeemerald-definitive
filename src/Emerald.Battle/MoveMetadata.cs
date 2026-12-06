using System.Text.Json;

namespace Emerald.Battle;

public enum MoveSupportStatus : byte
{
    DataValidated,
    Executable,
    ParityTested,
    UnsupportedEffect,
}

public sealed record ValidatedMoveMetadata(
    ushort Id,
    string Identifier,
    string Name,
    ushort Power,
    byte Accuracy,
    byte Pp,
    string Type,
    string Category,
    IReadOnlyList<string> EffectIds,
    MoveSupportStatus SupportStatus);

public enum MoveParityClassification : byte
{
    SourceParityTested,
    SourceExecutable,
    ManualExecutableUnverified,
    DataValidatedOnly,
}

public sealed record MoveParityEntry(ValidatedMoveMetadata Metadata, MoveParityClassification Classification, bool HasExecutableMechanic);

/// <summary>Source-vs-runtime boundary for generated move data. Data can be
/// imported at scale without silently making an unimplemented effect executable.</summary>
public static class MoveParityCatalog
{
    public static IReadOnlyList<MoveParityEntry> Entries { get; } = GeneratedMoveMetadata.Entries.Values
        .OrderBy(x => x.Id)
        .Select(metadata =>
        {
            var hasMechanic = BattleState.HasPrimaryHandler((MoveId)metadata.Id);
            var classification = metadata.SupportStatus switch
            {
                MoveSupportStatus.ParityTested when hasMechanic => MoveParityClassification.SourceParityTested,
                MoveSupportStatus.Executable when hasMechanic => MoveParityClassification.SourceExecutable,
                _ when hasMechanic => MoveParityClassification.ManualExecutableUnverified,
                _ => MoveParityClassification.DataValidatedOnly,
            };
            return new MoveParityEntry(metadata, classification, hasMechanic);
        }).ToArray();

    public static MoveData RequireExecutable(MoveId move) => MoveCatalog.Get(move);
}

internal static class GeneratedMoveMetadata
{
    private const string ResourceName = "Emerald.Battle.Data.move-metadata-012d.json";
    private static readonly MetadataDocument Document = Load();

    internal static IReadOnlyDictionary<ushort, ValidatedMoveMetadata> Entries { get; } =
        Document.Records.ToDictionary(x => checked((ushort)x.Id), ToMetadata);

    internal static string Source => Document.Source;
    internal static string ConfigurationSha256 => Document.ConfigurationSha256;

    private static ValidatedMoveMetadata ToMetadata(MetadataRecord record) => new(
        checked((ushort)record.Id), record.Identifier, record.Name, checked((ushort)record.Power),
        checked((byte)record.Accuracy), checked((byte)record.Pp), record.Type, record.Category,
        record.EffectIds, ParseStatus(record.SupportStatus));

    private static MoveSupportStatus ParseStatus(string value) => value switch
    {
        "DATA_VALIDATED" => MoveSupportStatus.DataValidated,
        "EXECUTABLE" => MoveSupportStatus.Executable,
        "PARITY_TESTED" => MoveSupportStatus.ParityTested,
        "UNSUPPORTED_EFFECT" => MoveSupportStatus.UnsupportedEffect,
        _ => throw new InvalidOperationException($"Unknown generated move support status: {value}"),
    };

    private static MetadataDocument Load()
    {
        using var stream = typeof(GeneratedMoveMetadata).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Missing generated move metadata resource: {ResourceName}");
        return JsonSerializer.Deserialize<MetadataDocument>(stream, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
        }) ?? throw new InvalidOperationException("Generated move metadata is empty.");
    }

    private sealed class MetadataDocument
    {
        public string Source { get; set; } = string.Empty;
        public string ConfigurationSha256 { get; set; } = string.Empty;
        public List<MetadataRecord> Records { get; set; } = [];
    }

    private sealed class MetadataRecord
    {
        public int Id { get; set; }
        public string Identifier { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public int Power { get; set; }
        public int Accuracy { get; set; }
        public int Pp { get; set; }
        public string Type { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public List<string> EffectIds { get; set; } = [];
        public string SupportStatus { get; set; } = string.Empty;
    }
}
