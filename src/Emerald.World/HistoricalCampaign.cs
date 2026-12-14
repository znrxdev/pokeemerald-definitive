using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Emerald.World;

/// <summary>Contenido importado de una campaña antes de añadir servicios y paquetes de Forge.</summary>
public sealed class HistoricalCampaign
{
    public const string ManifestName = "campaign.json";

    private record Resource(string File, string Sha256);

    private sealed record Bundle(string File, string Sha256) : Resource(File, Sha256)
    {
        public Dictionary<string, string> ReplacesEvents { get; init; } = [];
        public Dictionary<string, string> ReplacesDialogues { get; init; } = [];
        public string? FallbackForStory { get; init; }
    }

    private sealed record Lifecycle(string File, string Sha256) : Resource(File, Sha256)
    {
        public string[] PendingConditions { get; init; } = [];
    }

    private sealed record Manifest(int SchemaVersion, Bundle[] Bundles, Lifecycle[] Scripts, Resource CenterBindings);

    private static readonly JsonSerializerOptions ManifestOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    public SourceEventBundle[] Bundles { get; }
    public SourceEventBundle Merged { get; }
    public SourceMapScriptDefinition[] Scripts { get; }
    public string CenterBindings { get; }

    private HistoricalCampaign(SourceEventBundle[] bundles, SourceEventBundle merged,
        SourceMapScriptDefinition[] scripts, string centerBindings)
    {
        Bundles = bundles;
        Merged = merged;
        Scripts = scripts;
        CenterBindings = centerBindings;
    }

    /// <summary>El lector recibe solo nombres locales dentro de Events, tanto en disco como en el PCK.</summary>
    public static HistoricalCampaign Load(Func<string, byte[]> read, IReadOnlySet<string>? nativeStories = null)
    {
        var manifest = Parse<Manifest>(ReadFile(read, ManifestName), ManifestName, ManifestOptions);
        if (manifest is not { SchemaVersion: 1, Bundles.Length: > 0, Scripts: not null, CenterBindings: not null })
            throw new InvalidDataException($"{ManifestName}: expected a version 1 campaign with bundles, scripts and Center bindings.");

        var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ManifestName };
        var bundles = new List<SourceEventBundle>();
        var events = new Definitions<SourceEventEntry>("event", entry => entry.Id);
        var dialogues = new Definitions<SourceDialogueEntry>("dialogue", entry => entry.Id);
        var skipped = new Dictionary<string, Bundle>(StringComparer.Ordinal);
        foreach (var reference in manifest.Bundles)
        {
            // Las herramientas y los proyectos antiguos siguen leyendo el adaptador de respaldo.
            // Cuando el paquete aporta la escena, ni siquiera se abre su programa histórico.
            if (reference.FallbackForStory is { } label && nativeStories?.Contains(label) == true)
            {
                if (reference.ReplacesEvents.Count != 1 || !reference.ReplacesEvents.ContainsKey(label))
                    throw new InvalidDataException($"Invalid story fallback: {reference.File}.");
                skipped.Add(reference.File, reference);
                continue;
            }
            foreach (var (id, owner) in reference.ReplacesDialogues.ToArray())
            {
                if (!skipped.TryGetValue(owner, out var fallback)) continue;
                if (fallback.ReplacesDialogues.TryGetValue(id, out var previous))
                    reference.ReplacesDialogues[id] = previous;
                else
                    reference.ReplacesDialogues.Remove(id);
            }
            var bytes = ReadResource(reference);
            var bundle = ReadBundle(bytes, reference.File);
            events.Add(reference.File, bundle.Events, reference.ReplacesEvents);
            dialogues.Add(reference.File, bundle.Dialogues, reference.ReplacesDialogues);
            bundles.Add(bundle);
        }

        var merged = new SourceEventBundle(1, events.ToArray(), dialogues.ToArray(), bundles[0].MacroSourceSha256);
        var labels = merged.Events.Select(entry => entry.Id).ToHashSet(StringComparer.Ordinal);
        var maps = new HashSet<string>(StringComparer.Ordinal);
        var scripts = new List<SourceMapScriptDefinition>();
        foreach (var reference in manifest.Scripts)
        {
            var entries = Parse<SourceMapScriptDefinition[]>(ReadResource(reference), reference.File);
            ValidateScripts(reference, entries, labels, maps);
            scripts.AddRange(entries);
        }

        // Los lotes compartidos aún aportan textos y otros guiones. Validamos la procedencia
        // completa antes de excluir los programas que sustituye el paquete instalado.
        if (nativeStories is { Count: > 0 })
        {
            // El arranque también conserva los lotes para el reinicio y los centros.
            // Descarta las operaciones sustituidas de ambas vistas tras validar sus referencias.
            SourceEventBundle WithoutReplacedPrograms(SourceEventBundle source) =>
                source.Events.Any(item => nativeStories.Contains(item.Id))
                    ? source with { Events = source.Events.Where(item => !nativeStories.Contains(item.Id)).ToArray() }
                    : source;
            merged = WithoutReplacedPrograms(merged);
            for (int i = 0; i < bundles.Count; i++)
                bundles[i] = WithoutReplacedPrograms(bundles[i]);
        }

        string centers = Encoding.UTF8.GetString(ReadResource(manifest.CenterBindings));
        return new(bundles.ToArray(), merged, scripts.ToArray(), centers);

        byte[] ReadResource(Resource reference)
        {
            string? file = reference?.File;
            if (file is not { Length: > 5 and <= 96 } || !file.EndsWith(".json", StringComparison.Ordinal) ||
                !file[..^5].All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_') || !files.Add(file))
                throw new InvalidDataException($"{ManifestName}: invalid or duplicate resource '{file}'.");

            byte[] bytes = ReadFile(read, file);
            // Git y los editores de Windows pueden cambiar los saltos de línea sin editar ningún dato.
            byte[] normalized = bytes.AsSpan().Contains((byte)'\r')
                ? Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(bytes).Replace("\r\n", "\n"))
                : bytes;
            string digest = Convert.ToHexString(SHA256.HashData(normalized));
            if (!digest.Equals(reference!.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"{ManifestName}: SHA-256 mismatch for '{file}'.");
            return bytes;
        }
    }

    private static byte[] ReadFile(Func<string, byte[]> read, string file)
    {
        try
        {
            byte[] bytes = read(file);
            if (bytes is not { Length: > 0 })
                throw new InvalidDataException($"{ManifestName}: missing or empty resource '{file}'.");
            return bytes;
        }
        catch (Exception error) when (error is IOException or KeyNotFoundException or UnauthorizedAccessException)
        {
            throw new InvalidDataException($"{ManifestName}: cannot read '{file}': {error.Message}", error);
        }
    }

    private static T Parse<T>(byte[] bytes, string file, JsonSerializerOptions? options = null) where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(bytes, options) ?? throw new InvalidDataException($"Empty document: {file}.");
        }
        catch (JsonException error)
        {
            throw new InvalidDataException($"{file}: {error.Message}", error);
        }
    }

    // Las repeticiones históricas independientes también pueden necesitar solo un lote.
    public static SourceEventBundle ReadBundle(byte[] bytes, string file)
    {
        var bundle = Parse<SourceEventBundle>(bytes, file, EventContentCatalog.JsonOptions);
        if (bundle is not { SchemaVersion: 1, Events: not null, Dialogues: not null, MacroSourceSha256.Length: 64 } ||
            !bundle.MacroSourceSha256.All(char.IsAsciiHexDigit))
            throw new InvalidDataException($"{file}: invalid event bundle or provenance.");
        return bundle;
    }

    private static void ValidateScripts(Lifecycle source, SourceMapScriptDefinition[] scripts,
        HashSet<string> labels, HashSet<string> maps)
    {
        if (source.PendingConditions is null)
            throw new InvalidDataException($"{source.File}: invalid pending conditions.");

        var missing = new HashSet<string>(StringComparer.Ordinal);
        foreach (var script in scripts)
        {
            if (script is not { Map.Length: > 0, SourceSha256.Length: 64, Callbacks: not null, Conditions: not null } ||
                !maps.Add(script.Map))
                throw new InvalidDataException($"{source.File}: invalid or duplicate map script '{script?.Map}'.");
            foreach (var callback in script.Callbacks)
            {
                if (callback is null || !labels.Contains(callback.Label))
                    throw new InvalidDataException($"{source.File}: {script.Map} has unknown callback '{callback?.Label}'.");
            }

            // El original incluye condiciones de etapas futuras. Solo se conservan referencias
            // pendientes ya revisadas. Nunca convertimos su ejecución en un éxito silencioso.
            foreach (var condition in script.Conditions)
            {
                if (condition is null || string.IsNullOrWhiteSpace(condition.Label))
                    throw new InvalidDataException($"{source.File}: invalid condition in '{script.Map}'.");
                if (labels.Contains(condition.Label))
                    continue;
                if (!source.PendingConditions.Contains(condition.Label, StringComparer.Ordinal))
                    throw new InvalidDataException($"{source.File}: {script.Map} has unknown condition target '{condition.Label}'.");
                missing.Add(condition.Label);
            }
        }
        if (missing.Count != source.PendingConditions.Length || !missing.SetEquals(source.PendingConditions))
            throw new InvalidDataException($"{source.File}: duplicate or stale pending conditions in {ManifestName}.");
    }

    /// <summary>Los servicios generados pueden añadir definiciones, nunca sustituir la campaña.</summary>
    public EventContentCatalog CreateCatalog(params SourceEventBundle[] supplements)
    {
        var events = Merged.Events.ToList();
        var dialogues = Merged.Dialogues.ToList();
        var eventIds = events.Select(item => item.Id).ToHashSet(StringComparer.Ordinal);
        var dialogueIds = dialogues.Select(item => item.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var bundle in supplements)
        {
            foreach (var entry in bundle.Events)
            {
                if (!eventIds.Add(entry.Id))
                    throw new InvalidDataException($"A campaign service would replace event '{entry.Id}'.");
                events.Add(entry);
            }
            foreach (var entry in bundle.Dialogues)
            {
                if (!dialogueIds.Add(entry.Id))
                    throw new InvalidDataException($"A campaign service would replace dialogue '{entry.Id}'.");
                dialogues.Add(entry);
            }
        }
        var result = Merged with { Events = events.ToArray(), Dialogues = dialogues.ToArray() };
        return new(result, movementEnabled: true, trainerBattlesEnabled: true,
            sourceObjectsEnabled: true, sceneServicesEnabled: true);
    }

    // La primera aparición fija el orden histórico. Solo cambia el valor en esa posición
    // si el manifiesto identifica exactamente al proveedor que se está sustituyendo.
    private sealed class Definitions<T>(string kind, Func<T, string> identity) where T : class
    {
        private readonly List<T> _entries = [];
        private readonly Dictionary<string, (string File, int Index)> _owners = new(StringComparer.Ordinal);

        public T[] ToArray() => _entries.ToArray();

        public void Add(string file, T[] entries, Dictionary<string, string> replacements)
        {
            if (replacements is null)
                throw new InvalidDataException($"{file}: invalid {kind} replacements.");
            foreach (var entry in entries)
            {
                if (entry is null || string.IsNullOrWhiteSpace(identity(entry)))
                    throw new InvalidDataException($"{file}: missing {kind} identity.");
                string id = identity(entry);
                if (_owners.TryGetValue(id, out var owner))
                {
                    if (file == owner.File || !replacements.Remove(id, out var expected) || owner.File != expected)
                        throw new InvalidDataException($"{file}: undeclared replacement of {kind} '{id}' from {owner.File}.");
                    _entries[owner.Index] = entry;
                    _owners[id] = (file, owner.Index);
                }
                else
                {
                    _owners.Add(id, (file, _entries.Count));
                    _entries.Add(entry);
                }
            }
            if (replacements.Count != 0)
                throw new InvalidDataException($"{file}: missing {kind} replacement target '{replacements.Keys.First()}'.");
        }
    }
}
