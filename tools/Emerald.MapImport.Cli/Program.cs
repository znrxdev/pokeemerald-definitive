using Emerald.MapImport;
if(args.Length==6&&args[0]=="first-frame")
{
    string target=Path.GetFullPath(args[3]);if(File.Exists(target))throw new InvalidOperationException("Use a fresh sprite output.");
    int width=int.Parse(args[4]),height=int.Parse(args[5]);
    byte[] pixels=PngCodec.FrameRgba(PngCodec.ReadIndexed(File.ReadAllBytes(args[1])),MapImporter.ReadPalette(File.ReadAllText(args[2])),0,0,width,height);
    using var stream=new FileStream(target,FileMode.CreateNew,FileAccess.Write);stream.Write(PngCodec.WriteRgba(width,height,pixels));stream.Flush(true);Console.WriteLine("SOURCE_FRAME_IMPORTED indexed/RGB5/frame0");return;
}

if (args.Length<3)throw new ArgumentException("Usage: source-bundle map-name new-output [--allow-source-gaps] [--extra-metatiles=ids] [--timed-source-animations | --timed-track=name ...]");
var sourceRoot=Path.GetFullPath(args[0]);var output=Path.GetFullPath(args[2]);
if(output.StartsWith(sourceRoot+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)||output==sourceRoot||Directory.Exists(output))throw new InvalidOperationException("Use a new output outside the source.");
bool diagnostics=args.Contains("--allow-source-gaps");
const string ExtraMetatiles = "--extra-metatiles=";
const string TimedTrack = "--timed-track=";
var options = args.Skip(3).ToArray();
var extras = options.Where(a => a.StartsWith(ExtraMetatiles, StringComparison.Ordinal)).ToArray();
var tracks = options.Where(a => a.StartsWith(TimedTrack, StringComparison.Ordinal))
    .Select(a => a[TimedTrack.Length..]).ToHashSet(StringComparer.Ordinal);
bool timed = args.Contains("--timed-source-animations");
if (extras.Length > 1 || timed && tracks.Count > 0 || tracks.Contains("") ||
    options.Length != options.Distinct(StringComparer.Ordinal).Count() ||
    options.Any(a => a is not ("--allow-source-gaps" or "--timed-source-animations") &&
        !a.StartsWith(ExtraMetatiles, StringComparison.Ordinal) && !a.StartsWith(TimedTrack, StringComparison.Ordinal)))
    throw new ArgumentException("Unknown, incompatible or duplicate option.");
var ids=extras.Length==0?[]:extras[0].Split('=',2)[1].Split(',').Select(int.Parse).ToArray();
var result = MapImporter.Import(new SourceBundle(sourceRoot), args[1], diagnostics, ids, timed, tracks);
MapImporter.Write(result, output);
Console.WriteLine($"IMPORTED {result.Map.Name} {result.Map.Width}x{result.Map.Height}; cells={result.Map.Cells.Length}; draw-cells={result.Map.DrawCells.Length}; atlas={result.Map.Atlas.Length}; animations={result.Map.Animations.Length}; unresolved={result.Map.SourceGaps.Length}; extra={ids.Length}");
