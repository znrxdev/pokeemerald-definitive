using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Emerald.World;

public sealed record SourceDialogueEntry(
    int SchemaVersion,
    string Id,
    string SourcePath,
    int SourceLine,
    string SourceSha256,
    string RawText,
    string DisplayText,
    IReadOnlyList<string> Controls);

public sealed record SourceDialogueCatalog(int SchemaVersion, IReadOnlyList<SourceDialogueEntry> Entries);

public static class SourceDialogueImporter
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    public static SourceDialogueEntry Import(string id, string? repositoryRoot = null)
    {
        var root = SourceTextResolver.FindRepositoryRoot(repositoryRoot ?? Directory.GetCurrentDirectory());
        var sharedTrainerText=Path.Combine(root,"data","text","trainers.inc");
        var paths=Directory.EnumerateFiles(Path.Combine(root,"data","maps"),"scripts.inc",SearchOption.AllDirectories)
            .Concat(File.Exists(sharedTrainerText)?[sharedTrainerText]:Array.Empty<string>());
        foreach (var sourcePath in paths)
        {
            var lines = File.ReadAllLines(sourcePath);
            for (var index = 0; index < lines.Length; index++)
            {
                if (!string.Equals(lines[index].TrimEnd(), id + ":", StringComparison.Ordinal)) continue;
                var raw = new StringBuilder();
                var controls = new List<string>();
                var line = index + 1;
                for (; line < lines.Length; line++)
                {
                    var trimmed = lines[line].Trim();
                    if (!trimmed.StartsWith(".string ", StringComparison.Ordinal)) break;
                    var literal = ParseStringLiteral(trimmed, sourcePath, line + 1);
                    raw.Append(literal);
                    CollectControls(literal, controls);
                }
                if (raw.Length == 0) throw new InvalidDataException($"Dialogue '{id}' has no .string payload in {sourcePath}:{index + 1}.");
                if (raw[^1] == '$') raw.Length--;
                var relative = Path.GetRelativePath(root, sourcePath).Replace(Path.DirectorySeparatorChar, '/');
                var hash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(sourcePath)));
                return new(1, id, relative, index + 1, hash, raw.ToString(), ToDisplayText(raw.ToString()), controls.Distinct().ToArray());
            }
        }
        throw new KeyNotFoundException($"Dialogue source label '{id}' was not found in map scripts or the shared trainer text corpus.");
    }

    public static SourceDialogueCatalog ImportAll(string? repositoryRoot = null)
    {
        var root = SourceTextResolver.FindRepositoryRoot(repositoryRoot ?? Directory.GetCurrentDirectory());
        var labels = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var path in Directory.EnumerateFiles(Path.Combine(root, "data", "maps"), "scripts.inc", SearchOption.AllDirectories))
        {
            var lines = File.ReadAllLines(path);
            for (var i = 0; i < lines.Length; i++)
            {
                var trimmed = lines[i].Trim();
                if (trimmed.EndsWith(":", StringComparison.Ordinal) && !trimmed.StartsWith(".", StringComparison.Ordinal)
                    && !trimmed.Contains(' ', StringComparison.Ordinal) && !trimmed.Contains("::", StringComparison.Ordinal)
                    && i + 1 < lines.Length && lines[i + 1].Trim().StartsWith(".string ", StringComparison.Ordinal))
                    labels.Add(trimmed[..^1]);
            }
        }
        return new(1, labels.Select(label => Import(label, root)).ToArray());
    }

    public static void Write(string path, SourceDialogueEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (entry.SchemaVersion != 1 || string.IsNullOrWhiteSpace(entry.Id) || string.IsNullOrWhiteSpace(entry.SourceSha256) || entry.SourceSha256.Length != 64)
            throw new InvalidDataException("Dialogue provenance or schema is invalid.");
        var fullPath = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        File.WriteAllText(fullPath, JsonSerializer.Serialize(entry, JsonOptions));
    }

    public static SourceDialogueEntry Read(string path)
    {
        var entry = JsonSerializer.Deserialize<SourceDialogueEntry>(File.ReadAllText(path), JsonOptions)
            ?? throw new InvalidDataException($"Dialogue file '{path}' is empty.");
        if (entry.SchemaVersion != 1 || entry.Controls is null || entry.RawText is null || entry.DisplayText is null)
            throw new InvalidDataException($"Dialogue file '{path}' is incomplete.");
        return entry;
    }

    private static string ParseStringLiteral(string line, string sourcePath, int lineNumber)
    {
        var firstQuote = line.IndexOf('"');
        var lastQuote = line.LastIndexOf('"');
        if (firstQuote < 0 || lastQuote <= firstQuote) throw new InvalidDataException($"Malformed .string at {sourcePath}:{lineNumber}.");
        var value = line[(firstQuote + 1)..lastQuote];
        return value.Replace("\\\"", "\"").Replace("\\\\", "\\");
    }

    private static void CollectControls(string text, List<string> controls)
    {
        for (var i = 0; i + 1 < text.Length; i++)
            if (text[i] == '\\' && text[i + 1] is 'n' or 'p' or 'l') controls.Add($"\\{text[++i]}");
    }

    private static string ToDisplayText(string raw) => raw
        .Replace("\\n", "\n", StringComparison.Ordinal)
        .Replace("\\p", "\f", StringComparison.Ordinal)
        .Replace("\\l", "\u001B", StringComparison.Ordinal);
}
