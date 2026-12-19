using System.Security.Cryptography;
using System.Text.Json;
using Emerald.MapImport;
using Emerald.World;

try
{
    if (args is ["dialogues", ..])
    {
        if (args.Length < 4 || args[1].StartsWith("--", StringComparison.Ordinal) ||
            args[2].StartsWith("--", StringComparison.Ordinal))
            throw new ArgumentException("Usage: dialogues source-bundle new-output.json id [id...]");

        string root = Path.GetFullPath(args[1]);
        string output = NewOutput(root, args[2]);
        string[] ids = args[3..];
        if (ids.Distinct(StringComparer.Ordinal).Count() != ids.Length)
            throw new ArgumentException("Duplicate dialogue identifier.");

        var entries = ids.Select(id => SourceDialogueImporter.Import(id, root)).ToArray();
        WriteDocument(output, entries, EventContentCatalog.JsonOptions);
        Console.WriteLine($"SOURCE_DIALOGUES dialogues={entries.Length}");
        return 0;
    }

    if (args is ["map-callbacks", ..])
    {
        if (args.Length != 4)
            throw new ArgumentException("Usage: map-callbacks source-bundle map-name new-output.json");

        string root = Path.GetFullPath(args[1]);
        string name = EventImportOptions.MapName(args[2]);
        string output = NewOutput(root, args[3]);
        ImportPaths.RequireSourceFile(root, $"data/maps/{name}/map.json");
        ImportPaths.RequireSourceFile(root, $"data/maps/{name}/scripts.inc");
        var map = SourceMapScriptImporter.Import(root, name);
        WriteDocument(output, new[] { map });
        Console.WriteLine("SOURCE_MAP_CALLBACKS " + map.Map);
        return 0;
    }

    if (args.Length < 2 || args.Take(2).Any(value => value.StartsWith("--", StringComparison.Ordinal)))
        throw new ArgumentException("Usage: source-bundle new-output.json [maps...] [options...]");

    string source = Path.GetFullPath(args[0]);
    string target = NewOutput(source, args[1]);
    var options = EventImportOptions.Parse(args.AsSpan(2));
    var bundle = CompileBundle(source, options);
    var catalogue = new EventContentCatalog(bundle, movementEnabled: options.TimedMovement,
        trainerBattlesEnabled: options.TrainerBattles, sourceObjectsEnabled: options.SourceObjects,
        sceneServicesEnabled: options.SceneServices);

    int supported = 0;
    int guarded = 0;
    foreach (var entry in bundle.Events)
    {
        var context = DeclaredContext(entry.Program);
        if (context is not null)
            guarded++;
        try
        {
            catalogue.GetExecutable(entry.Id, context);
            supported++;
        }
        catch (NotSupportedException error)
        {
            if (options.RequireExecutable)
                Console.Error.WriteLine($"{entry.Id}: {error.Message}");
        }
    }

    if (options.RequireExecutable && supported != bundle.Events.Length)
        return 1;

    WriteDocument(target, bundle, EventContentCatalog.JsonOptions);
    Console.WriteLine($"SOURCE_EVENTS events={bundle.Events.Length} executable={supported} guarded={guarded} " +
        $"validation=HOST_CAPABILITIES_NOT_GAMEPLAY dialogues={bundle.Dialogues.Length} macro={bundle.MacroSourceSha256}");
    return 0;
}
catch (Exception error) when (error is ArgumentException or IOException or InvalidDataException or
    InvalidOperationException or UnauthorizedAccessException or NotSupportedException or
    KeyNotFoundException or FormatException or OverflowException or JsonException)
{
    Console.Error.WriteLine($"Event import failed: {error.Message}");
    return 1;
}

static SourceEventBundle CompileBundle(string root, EventImportOptions options)
{
    var entries = new List<SourceEventEntry>();
    var dialogues = new Dictionary<string, SourceDialogueEntry>(StringComparer.Ordinal);
    var shared = new Dictionary<string, SourceDialogueEntry>(StringComparer.Ordinal);
    foreach (var sharedPath in options.SharedDialogue)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(sharedPath));
        foreach (var row in doc.RootElement.GetProperty("dialogues").EnumerateArray())
        {
            var entry = row.Deserialize<SourceDialogueEntry>(new JsonSerializerOptions(JsonSerializerDefaults.Web))
                ?? throw new InvalidDataException("Invalid shared dialogue.");
            if (!entry.Id.StartsWith("gText_", StringComparison.Ordinal)) continue;
            if (!shared.TryAdd(entry.Id, entry) && (shared[entry.Id].SourceSha256 != entry.SourceSha256 ||
                shared[entry.Id].RawText != entry.RawText || shared[entry.Id].DisplayText != entry.DisplayText))
                throw new InvalidDataException("Conflicting shared dialogue " + entry.Id);
        }
    }
    void AddDialogue(string id)
    {
        if (dialogues.ContainsKey(id)) return;
        try { dialogues.Add(id, SourceDialogueImporter.Import(id, root)); }
        catch (KeyNotFoundException) when (shared.ContainsKey(id)) { dialogues.Add(id, shared[id]); }
    }

    // Una selección explícita sustituye a los scripts de los mapas.
    var ids = options.Events.Count > 0 ? options.Events : DiscoverEvents(root, options.Maps);
    foreach (string id in ids)
    {
        try
        {
            var program = NativeSourceScriptCompiler.Compile(id, root, timedMovements: options.TimedMovement,
                entryConditions: options.Conditions.Count > 0 ? options.Conditions : null,
                entryDomains: options.Domains.Count > 0 ? options.Domains : null);

            // El orden de inserción de los textos forma parte del documento generado.
            foreach (var operation in program.Operations.Where(op => op.Code == EventOpCode.Message))
                AddDialogue(operation.Argument);
            foreach (var battle in program.Operations.Where(op => op.Code == EventOpCode.StartTrainerBattle))
            {
                if (!string.IsNullOrEmpty(battle.Target))
                    AddDialogue(battle.Target);
                if (!string.IsNullOrEmpty(battle.Argument2))
                    AddDialogue(battle.Argument2);
            }
            string? reason = program.IsSupported ? null : string.Join(",", program.UnsupportedCommands);
            entries.Add(new(id, DataDrivenEventProgramCodec.FromCompiled(program), reason));
        }
        catch (Exception error) when (error is InvalidDataException or NotSupportedException or IOException or KeyNotFoundException)
        {
            string reason = error.Message.Replace(root, "<source>", StringComparison.Ordinal);
            entries.Add(new(id, null, $"{error.GetType().Name}: {reason}"));
        }
    }
    foreach (string id in options.Dialogues)
        AddDialogue(id);

    string path = ImportPaths.RequireSourceFile(root, "data/scripts/std_msgbox.inc");
    using var macro = File.OpenRead(path);
    return new(1, entries.ToArray(), dialogues.Values.ToArray(), Convert.ToHexString(SHA256.HashData(macro)));
}

static SortedSet<string> DiscoverEvents(string root, IEnumerable<string> maps)
{
    var ids = new SortedSet<string>(StringComparer.Ordinal);
    string[] fields = ["object_events", "coord_events", "bg_events"];
    foreach (string name in maps)
    {
        string path = ImportPaths.RequireSourceFile(root, $"data/maps/{name}/map.json");
        using var header = JsonDocument.Parse(File.ReadAllText(path));
        foreach (string field in fields)
        {
            foreach (var item in header.RootElement.GetProperty(field).EnumerateArray())
            {
                if (item.TryGetProperty("script", out var script) && script.GetString() is { } id && id is not ("0" or "0x0"))
                    ids.Add(id);
            }
        }
    }
    return ids;
}

static WorldState? DeclaredContext(DataDrivenEventProgram? program)
{
    if (program is null || (program.EntryConditions is null && program.EntryDomains is null))
        return null;

    // GetExecutable verifica también las restricciones de entrada y el contexto de TV.
    // La muestra declarada comprueba capacidades sin afirmar que el jugador pueda alcanzarla.
    var context = new WorldState("SOURCE_CAPABILITY_VALIDATION", 0, 0);
    if (program.EntryConditions is { } conditions)
    {
        foreach (var pair in conditions)
            Set(pair.Key, pair.Value);
    }
    if (program.EntryDomains is { } domains)
    {
        foreach (var pair in domains)
            Set(pair.Key, pair.Value[0]);
    }
    return context;

    void Set(string key, int value)
    {
        if (!key.StartsWith("FLAG_", StringComparison.Ordinal))
            context.SetVar(key, value);
        else if (value == 1)
            context.SetFlag(key);
    }
}

static string NewOutput(string root, string output)
{
    string path = ImportPaths.RequireExternalOutput(root, output);
    return Path.Exists(path) ? throw new IOException("Use a new output file.") : path;
}

static void WriteDocument<T>(string path, T document, JsonSerializerOptions? options = null)
{
    byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(document, options);
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
    file.Write(bytes);
    file.Flush(true);
}
