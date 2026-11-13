using System.Collections.ObjectModel;
using System.Text.Json;

namespace Emerald.Core;

public sealed record SourceMartClerk002(string Symbol, int Id);

/// <summary>Effective questionnaire constants projected through the private Forge bundle.</summary>
public static class SourceQuestionnaireRules002
{
    private sealed record Document(int Schema, int Purpose, int Words, ushort[] MysteryGiftPhrase,
        Dictionary<string,SourceMartClerk002> Clerks, Dictionary<string,string> Strings,
        Dictionary<string,string> SourceHashes, string VocabularySHA256);
    private static readonly Document Data = Load();
    public static int Purpose => Data.Purpose;
    public static IReadOnlyList<ushort> MysteryGiftPhrase { get; } = Array.AsReadOnly(Data.MysteryGiftPhrase);
    public static IReadOnlyDictionary<string,SourceMartClerk002> Clerks { get; } =
        new ReadOnlyDictionary<string,SourceMartClerk002>(Data.Clerks);
    public static IReadOnlyDictionary<string,string> SourceHashes { get; } =
        new ReadOnlyDictionary<string,string>(Data.SourceHashes);
    public static string Text(string symbol) => Data.Strings[symbol];

    private static Document Load()
    {
        using var stream = typeof(SourceQuestionnaireRules002).Assembly.GetManifestResourceStream(
            "Emerald.Core.Data.questionnaire-rules-002.json")
            ?? throw new InvalidDataException("The source questionnaire projection is absent.");
        var data = JsonSerializer.Deserialize<Document>(stream);
        if (data is not { Schema:1, Purpose:20, Words:4, MysteryGiftPhrase.Length:4, Clerks.Count:12, Strings.Count:6,
                SourceHashes.Count:9, VocabularySHA256.Length:64 } ||
            data.Clerks.Any(row => !row.Key.StartsWith("MAP_",StringComparison.Ordinal) ||
                !row.Value.Symbol.StartsWith("LOCALID_",StringComparison.Ordinal) || row.Value.Id is <1 or >255) ||
            data.SourceHashes.Values.Any(hash => hash.Length != 64 || hash.Any(ch => !char.IsAsciiHexDigit(ch))) ||
            data.MysteryGiftPhrase.Any(id => !SourceEasyChatCatalog002.Original.Words.ContainsKey(id)))
            throw new InvalidDataException("Invalid source questionnaire contract.");
        return data;
    }
}
