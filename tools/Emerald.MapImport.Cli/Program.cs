using Emerald.MapImport;
if (args.Length is < 3 or > 4)throw new ArgumentException("Usage: source-bundle map-name output-directory [--allow-source-gaps]");
var sourceRoot = Path.GetFullPath(args[0]);var output = Path.GetFullPath(args[2]);
if (output.StartsWith(sourceRoot + Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase) || output == sourceRoot)throw new InvalidOperationException("Outputs cannot overwrite source bundle.");
bool diagnostics = args.Length == 4 && args[3] == "--allow-source-gaps";
if (args.Length == 4 && !diagnostics)throw new ArgumentException("Unknown option.");
var result = MapImporter.Import(new SourceBundle(sourceRoot),args[1],diagnostics);MapImporter.Write(result,output);
Console.WriteLine($"IMPORTED {result.Map.Name} {result.Map.Width}x{result.Map.Height}; cells={result.Map.Cells.Length}; draw-cells={result.Map.DrawCells.Length}; atlas={result.Map.Atlas.Length}; animations={result.Map.Animations.Length}; unresolved={result.Map.SourceGaps.Length}; status={(result.Map.SourceGaps.Length == 0 ? "SOURCE_VERIFIED" : "PARTIAL")}");
