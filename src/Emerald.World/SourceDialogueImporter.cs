using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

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
        if (!Regex.IsMatch(id, @"^[A-Za-z_][A-Za-z0-9_]*$")) throw new ArgumentException("Invalid source dialogue symbol.", nameof(id));
        var labelPattern = new Regex(@"^\s*" + Regex.Escape(id) + @":{1,2}\s*(?:@.*)?$", RegexOptions.CultureInvariant);
        var candidates = new List<(string Path, string[] Lines, int Index)>();
        foreach (var sourcePath in EnumerateDialogueFiles(root))
        {
            var lines = File.ReadAllLines(sourcePath);
            if (id.StartsWith("BerryTree_Text_", StringComparison.Ordinal) &&
                Path.GetRelativePath(root,sourcePath).Replace(Path.DirectorySeparatorChar,'/')==SourceBerryLowering002.PathInSource)
                SourceBerryLowering002.Project(root, lines);
            for (var index = 0; index < lines.Length; index++)
            {
                if (labelPattern.IsMatch(lines[index]))
                    candidates.Add((sourcePath, lines, index));
            }
        }
        if (candidates.Count == 0) throw new KeyNotFoundException($"Dialogue source label '{id}' was not found in the selected map/shared text corpus.");
        if (candidates.Count != 1) throw new InvalidDataException($"Ambiguous source dialogue label '{id}'.");
        foreach (var candidate in candidates)
        {
            string sourcePath = candidate.Path;
            string[] lines = candidate.Lines;
            int index = candidate.Index;
            int depth = 0;
            for (int i = 0; i < index; i++)
                if (SourceCampaignServiceLowering001.IsConditionalDirective(lines[i]))
                    depth = Math.Max(0, depth + SourceCampaignServiceLowering001.ConditionalDepthDelta(lines[i]));
            if (depth > 0) throw new NotSupportedException("Dialogue is under an unresolved source condition: " + id);
            {
                var raw = new StringBuilder();
                var controls = new List<string>();
                var line = index + 1;
                for (; line < lines.Length; line++)
                {
                    var trimmed = lines[line].Trim();
                    if (trimmed.Length==0 && id.StartsWith("BerryTree_Text_",StringComparison.Ordinal)) continue;
                    if (!trimmed.StartsWith(".string ", StringComparison.Ordinal)) break;
                    var literal = ParseStringLiteral(trimmed, sourcePath, line + 1);
                    raw.Append(literal);
                    CollectControls(literal, controls);
                }
                if (raw.Length == 0 || raw[^1] != '$') throw new InvalidDataException($"Dialogue '{id}' has no terminated .string payload in {sourcePath}:{index + 1}.");
                raw.Length--;
                var relative = Path.GetRelativePath(root, sourcePath).Replace(Path.DirectorySeparatorChar, '/');
                var hash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(sourcePath)));
                return new(1, id, relative, index + 1, hash, raw.ToString(), ToDisplayText(raw.ToString()), controls.Distinct().ToArray());
            }
        }
        throw new InvalidOperationException("Source dialogue selection was empty after validation.");
    }

    private static IEnumerable<string> EnumerateDialogueFiles(string root)
    {
        string shared = Path.Combine(root, "data/event_scripts.s");
        if (File.Exists(shared)) yield return shared;
        foreach (string directory in new[] { "data/maps", "data/scripts", "data/text" })
        {
            string path = Path.Combine(root, directory);
            if (!Directory.Exists(path)) continue;
            foreach (string file in Directory.EnumerateFiles(path, "*.inc", SearchOption.AllDirectories))
                yield return file;
        }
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

    internal static SourceDialogueEntry WithText(SourceDialogueEntry entry, string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            throw new InvalidDataException($"Empty dialogue '{entry.Id}'.");

        // El editor puede entregar saltos reales o los escapes del texto de origen.
        string raw = text.Replace("\r\n", "\n").Replace("\n", @"\n").Replace("\f", @"\p").Replace("\u001B", @"\l");
        if (raw == entry.RawText)
            return entry;

        var controls = new List<string>();
        CollectControls(raw, controls);
        return entry with
        {
            RawText = raw,
            DisplayText = ToDisplayText(raw),
            Controls = controls.Distinct().ToArray()
        };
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
