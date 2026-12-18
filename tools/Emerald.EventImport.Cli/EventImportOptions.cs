using System.Globalization;

internal sealed class EventImportOptions
{
    public List<string> Maps { get; } = [];
    public SortedSet<string> Events { get; } = new(StringComparer.Ordinal);
    public List<string> Dialogues { get; } = [];
    public Dictionary<string, int> Conditions { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, int[]> Domains { get; } = new(StringComparer.Ordinal);
    public bool TimedMovement { get; private set; }
    public bool TrainerBattles { get; private set; }
    public bool SourceObjects { get; private set; }
    public bool SceneServices { get; private set; }
    public List<string> SharedDialogue { get; } = [];
    public bool RequireExecutable { get; private set; }

    public static EventImportOptions Parse(ReadOnlySpan<string> arguments)
    {
        var options = new EventImportOptions();
        // La invocación sin argumentos opcionales usa los tres mapas históricos.
        // Una selección solo de textos o eventos debe poder omitir todos los mapas.
        if (arguments.IsEmpty)
            options.Maps.AddRange(["LittlerootTown", "Route101", "OldaleTown"]);

        var flags = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (string argument in arguments)
        {
            if (!argument.StartsWith("--", StringComparison.Ordinal))
            {
                options.Maps.Add(MapName(argument));
                continue;
            }

            string[] option = argument.Split('=', 2);
            switch (option)
            {
                case ["--timed-movement"]:
                    options.TimedMovement = true;
                    break;
                case ["--trainer-battles"]:
                    options.TrainerBattles = true;
                    break;
                case ["--source-objects"]:
                    options.SourceObjects = true;
                    break;
                case ["--scene-services"]:
                    options.SceneServices = true;
                    break;
                case ["--shared-dialogue", var path] when !string.IsNullOrWhiteSpace(path):
                    options.SharedDialogue.Add(path);
                    break;
                case ["--require-executable"]:
                    options.RequireExecutable = true;
                    break;
                case ["--event", var id] when !string.IsNullOrWhiteSpace(id):
                    options.Events.Add(id);
                    break;
                case ["--dialogue", var text] when !string.IsNullOrWhiteSpace(text):
                    options.Dialogues.Add(text);
                    break;
                case ["--entry-var" or "--entry-flag" or "--entry-domain", var assignment]:
                    if (assignment.Split('=', 2) is not [var key, var value] ||
                        string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(value))
                        throw new ArgumentException($"Expected NAME=VALUE in {argument}.");
                    if (option[0] == "--entry-domain")
                    {
                        options.Domains.Add(key, value.Split(',').Select(ParseNumber).ToArray());
                    }
                    else
                    {
                        var conditions = option[0] == "--entry-flag" ? flags : options.Conditions;
                        conditions.Add(key, ParseNumber(value));
                    }
                    break;
                default:
                    throw new ArgumentException($"Unknown or incomplete option: {argument}");
            }
        }

        // El documento anterior serializaba primero las variables y luego las banderas.
        foreach (var flag in flags)
            options.Conditions.Add(flag.Key, flag.Value);
        if (options.Domains.Count != 0 && options.Conditions.Count != 0)
            throw new ArgumentException("Use either entry domains or fixed entry conditions.");
        return options;
    }

    internal static string MapName(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name is "." or ".." ||
            name.IndexOfAny(['/', '\\', ':']) >= 0 || name.StartsWith("--", StringComparison.Ordinal))
            throw new ArgumentException($"Expected a map directory name: {name}");
        return name;
    }

    private static int ParseNumber(string value) => int.Parse(value, CultureInfo.InvariantCulture);
}
