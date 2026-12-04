using System.Text.Json;

namespace Emerald.Battle;

/// <summary>Deterministic audit of generated Expansion move metadata against the
/// executable C# boundary. It is diagnostic infrastructure; it does not alter
/// battle state or promote data-only moves to executable mechanics.</summary>
public static class MoveParityAuditScenario
{
    public static string RunJson()
    {
        var entries = MoveParityCatalog.Entries;
        var byEffect = entries
            .SelectMany(entry => entry.Metadata.EffectIds.Distinct(StringComparer.Ordinal)
                .Select(effect => new { effect, entry.HasExecutableMechanic }))
            .GroupBy(entry => entry.effect, StringComparer.Ordinal)
            .Select(group => new
            {
                effect = group.Key,
                executable = group.Count(entry => entry.HasExecutableMechanic),
                dataOnly = group.Count(entry => !entry.HasExecutableMechanic),
            })
            .OrderByDescending(group => group.dataOnly)
            .ThenBy(group => group.effect, StringComparer.Ordinal)
            .ToArray();
        var result = new
        {
            schemaVersion = 1,
            source = MoveCatalog.MetadataSource,
            configurationSha256 = MoveCatalog.MetadataConfigurationSha256,
            total = entries.Count,
            sourceParityTested = entries.Count(x => x.Classification == MoveParityClassification.SourceParityTested),
            sourceExecutable = entries.Count(x => x.Classification == MoveParityClassification.SourceExecutable),
            manualExecutableUnverified = entries.Count(x => x.Classification == MoveParityClassification.ManualExecutableUnverified),
            dataValidatedOnly = entries.Count(x => x.Classification == MoveParityClassification.DataValidatedOnly),
            untaggedDataOnly = entries.Count(x => !x.HasExecutableMechanic && x.Metadata.EffectIds.Count == 0),
            effectFamilies = byEffect,
            failClosedExample = new { id = 663, throws = ThrowsUnsupported(663) },
            battleExamples = new[]
            {
                Describe(127),
                Describe(247),
            }
        };
        return JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true });
    }

    private static object Describe(ushort id)
    {
        var entry = MoveParityCatalog.Entries.Single(x => x.Metadata.Id == id);
        return new { id, entry.Metadata.Identifier, entry.Metadata.Category, entry.Metadata.Type, classification = entry.Classification.ToString(), entry.HasExecutableMechanic };
    }

    private static bool ThrowsUnsupported(ushort id)
    {
        try { _ = MoveCatalog.Get((MoveId)id); return false; }
        catch (NotSupportedException) { return true; }
    }
}
