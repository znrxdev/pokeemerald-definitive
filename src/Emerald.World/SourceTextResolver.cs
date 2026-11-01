using System.Text;
using System.Text.RegularExpressions;

namespace Emerald.World;

public sealed record ResolvedSourceText(string Id, string Text, string SourcePath, int StartLine, IReadOnlyList<string> ControlCodes);

public interface IResolvedDialogueService
{
    void Show(ResolvedSourceText content);
}

/// <summary>Resolves the original Expansion `.string` definition without
/// embedding game text in a production adapter. Supported source controls are
/// converted explicitly; unknown controls fail closed.</summary>
public sealed class SourceTextResolver
{
    private static readonly Regex Control = new("\\{(?<name>[A-Z0-9_]+)\\}", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly IReadOnlyDictionary<string, string> SupportedControls =
        new Dictionary<string, string>(StringComparer.Ordinal) { ["RIGHT_ARROW"] = "→", ["LEFT_ARROW"] = "←" };

    public string RepositoryRoot { get; }
    public SourceTextResolver(string repositoryRoot)
        => RepositoryRoot = Path.GetFullPath(repositoryRoot ?? throw new ArgumentNullException(nameof(repositoryRoot)));

    public ResolvedSourceText Resolve(string relativeSourcePath, string label)
    {
        if (string.IsNullOrWhiteSpace(relativeSourcePath)) throw new ArgumentException("Source path is required.", nameof(relativeSourcePath));
        if (string.IsNullOrWhiteSpace(label)) throw new ArgumentException("Text label is required.", nameof(label));
        var relative = relativeSourcePath.Replace('/', Path.DirectorySeparatorChar);
        var path = Path.Combine(RepositoryRoot, relative);
        if (!File.Exists(path)) throw new FileNotFoundException("Source text file is unavailable.", path);
        var lines = File.ReadAllLines(path);
        var start = Array.FindIndex(lines, line => line.Trim() == label + ":");
        if (start < 0) throw new InvalidDataException($"Source text label '{label}' was not found in '{relativeSourcePath}'.");
        var raw = new StringBuilder();
        var firstStringLine = -1;
        for (var i = start + 1; i < lines.Length; i++)
        {
            var line = lines[i].Trim();
            if (line.EndsWith(":", StringComparison.Ordinal) && !line.StartsWith(".string", StringComparison.Ordinal)) break;
            if (!line.StartsWith(".string", StringComparison.Ordinal)) continue;
            var firstQuote = line.IndexOf('"');
            var lastQuote = line.LastIndexOf('"');
            if (firstQuote < 0 || lastQuote <= firstQuote) throw new InvalidDataException($"Malformed .string at {relativeSourcePath}:{i + 1}.");
            firstStringLine = firstStringLine < 0 ? i + 1 : firstStringLine;
            raw.Append(line[(firstQuote + 1)..lastQuote]);
            if (raw[^1] == '$') break;
        }
        if (firstStringLine < 0 || raw.Length == 0 || raw[^1] != '$')
            throw new InvalidDataException($"Text label '{label}' has no terminated .string definition.");
        raw.Length--;
        var controls = Control.Matches(raw.ToString()).Select(match => match.Groups["name"].Value).Distinct(StringComparer.Ordinal).ToArray();
        var unsupported = controls.Where(code => !SupportedControls.ContainsKey(code)).ToArray();
        if (unsupported.Length != 0)
            throw new NotSupportedException($"Unsupported source text controls in '{label}': {string.Join(", ", unsupported)}.");
        var text = raw.ToString().Replace("\\n", "\n", StringComparison.Ordinal);
        foreach (var code in controls) text = text.Replace("{" + code + "}", SupportedControls[code], StringComparison.Ordinal);
        return new ResolvedSourceText(label, text, relativeSourcePath.Replace('\\', '/'), firstStringLine, controls);
    }

    public static string FindRepositoryRoot(string startDirectory)
    {
        var root = Path.GetFullPath(startDirectory);
        // Solo el bundle explícito: nunca buscar un checkout histórico subiendo directorios.
        if (!File.Exists(Path.Combine(root,"data/maps/LittlerootTown/scripts.inc")))
            throw new DirectoryNotFoundException("Selected source bundle is unavailable.");
        return root;
    }
}
