using Emerald.MapImport;
using System.Globalization;
using System.Text.Json;

try
{
    if (args is ["first-frame", ..])
        ImportFrame(args);
    else
        ImportMap(args);
    return 0;
}
catch (Exception error) when (error is ArgumentException or IOException or InvalidDataException or
    InvalidOperationException or UnauthorizedAccessException or NotSupportedException or
    KeyNotFoundException or FormatException or OverflowException or JsonException)
{
    Console.Error.WriteLine($"Map import failed: {error.Message}");
    return 1;
}

static void ImportFrame(string[] args)
{
    if (args.Length != 6)
        throw new ArgumentException("Usage: first-frame indexed-image palette new-output width height");

    string output = Path.GetFullPath(args[3]);
    if (Path.Exists(output))
        throw new IOException("Use a fresh sprite output.");

    int width = int.Parse(args[4], CultureInfo.InvariantCulture);
    int height = int.Parse(args[5], CultureInfo.InvariantCulture);
    if (width <= 0 || height <= 0)
        throw new ArgumentException("Frame dimensions must be positive.");

    byte[] png = MapImporter.ImportFirstFrame(args[1], args[2], width, height);
    using var stream = new FileStream(output, FileMode.CreateNew, FileAccess.Write);
    stream.Write(png);
    stream.Flush(true);
    Console.WriteLine("SOURCE_FRAME_IMPORTED indexed/RGB5/frame0");
}

static void ImportMap(string[] args)
{
    if (args.Length < 3 || args.Take(3).Any(value => value.StartsWith("--", StringComparison.Ordinal)))
        throw new ArgumentException("Usage: source-bundle map-name new-output [--allow-source-gaps] " +
            "[--extra-metatiles=ids] [--timed-source-animations | --timed-track=name ... | --base-tiles-only]");

    const string extraPrefix = "--extra-metatiles=";
    const string trackPrefix = "--timed-track=";
    bool allowGaps = false;
    bool timed = false;
    bool baseTilesOnly = false;
    int[]? extras = null;
    var tracks = new HashSet<string>(StringComparer.Ordinal);
    foreach (string option in args.Skip(3))
    {
        switch (option)
        {
            case "--base-tiles-only" when !baseTilesOnly:
                baseTilesOnly = true;
                break;
            case "--allow-source-gaps" when !allowGaps:
                allowGaps = true;
                break;
            case "--timed-source-animations" when !timed && tracks.Count == 0:
                timed = true;
                break;
            case var extra when extras is null && extra.StartsWith(extraPrefix, StringComparison.Ordinal):
                extras = extra[extraPrefix.Length..].Split(',')
                    .Select(id => int.Parse(id, CultureInfo.InvariantCulture)).ToArray();
                break;
            case var track when !timed && track.StartsWith(trackPrefix, StringComparison.Ordinal):
                string name = track[trackPrefix.Length..];
                if (string.IsNullOrWhiteSpace(name) || !tracks.Add(name))
                    throw new ArgumentException($"Missing or duplicate track: {option}");
                break;
            default:
                throw new ArgumentException($"Unknown, incompatible or duplicate option: {option}");
        }
    }

    var source = new SourceBundle(args[0]);
    string output = source.RequireExternalOutput(args[2]);
    if (Path.Exists(output))
        throw new IOException("Use a new map output directory.");

    var result = MapImporter.Import(source, args[1], allowGaps, extras, timed, tracks, baseTilesOnly);
    MapImporter.Write(result, output);
    var map = result.Map;
    if (baseTilesOnly) Console.Error.WriteLine(map.AnimationPolicy);
    Console.WriteLine($"IMPORTED {map.Name} {map.Width}x{map.Height}; cells={map.Cells.Length}; " +
        $"draw-cells={map.DrawCells.Length}; atlas={map.Atlas.Length}; animations={map.Animations.Length}; " +
        $"unresolved={map.SourceGaps.Length}; extra={extras?.Length ?? 0}");
}
