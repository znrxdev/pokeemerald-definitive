using System.Globalization;
using Emerald.Application;
using Emerald.Content;
using Emerald.World;

internal sealed record ForgeLaunch(NativePackage Package, GameLaunchStorage Storage,
    MapPosition Spawn, bool OverrideSpawn, string? Proof)
{
    private const string PackageOption = "--forge-package";
    private const string SpawnOption = "--forge-spawn";
    private const string ProofOption = "--forge-proof";

    public static bool Requested(IEnumerable<string> arguments) => arguments.Any(argument =>
        OptionName(argument) is PackageOption or SpawnOption or ProofOption);

    public static ForgeLaunch Open(string[] arguments, string userDirectory)
    {
        if (!arguments.Contains("--developer-mode", StringComparer.Ordinal))
            throw new ArgumentException("Open a Forge package with --developer-mode and --forge-package=<absolute manifest>.");
        foreach (var argument in arguments)
            if (OptionName(argument) is not (PackageOption or SpawnOption or ProofOption or "--developer-mode" or
                    "--save-dir" or "--preferences-dir" or "--evidence-dir"))
                throw new ArgumentException($"Option '{OptionName(argument)}' cannot be combined with a Forge package.");

        string manifest = ReadOption(arguments, PackageOption) ?? throw new ArgumentException("Missing Forge package manifest.");
        if (!Path.IsPathFullyQualified(manifest)) throw new ArgumentException("Use an absolute Forge package manifest path.");
        string? proof = ReadOption(arguments, ProofOption);
        if (proof is not null) ValidateProof(arguments, proof);
        var package = NativePackage.Open(manifest);
        string? overrideSpawn = ReadOption(arguments, SpawnOption);
        var first = package.Project.Maps[0];
        var spawn = overrideSpawn is null ? new MapPosition(first.Id, (ushort)first.Spawn.X, (ushort)first.Spawn.Y)
            : ResolveSpawn(package.Project, overrideSpawn);
        var storage = GameLaunchStorage.ResolveForge(userDirectory, arguments, package.Project.Id);
        return new(package, storage, spawn, overrideSpawn is not null, proof);
    }

    private static MapPosition ResolveSpawn(NativeProject project, string value)
    {
        string[] fields = value.Split(',');
        if (fields.Length != 3 || !ushort.TryParse(fields[1], NumberStyles.None, CultureInfo.InvariantCulture, out ushort x) ||
            !ushort.TryParse(fields[2], NumberStyles.None, CultureInfo.InvariantCulture, out ushort y))
            throw new ArgumentException("Forge spawn must be MAP_ID,x,y using non-negative tile coordinates.");
        var map = project.Maps.SingleOrDefault(map => map.Id == fields[0]);
        NativePoint point = new(x, y);
        if (map is null || !NativeContentValidation.IsWalkable(map, point) ||
            map.ElevationAt(map.Index(point)) == 15 || map.Actors.Any(actor => actor.At == point))
            throw new ArgumentException("Choose an unoccupied walkable Forge spawn outside portal cells.");
        return new(map.Id, x, y);
    }

    private static void ValidateProof(string[] arguments, string proof)
    {
        var root = new DirectoryInfo(Path.GetTempPath()).Parent;
        if (proof is not ("write" or "read" or "edited" or "sequence-left" or "sequence-right" or "sequence-reload" or
                "authored-wild" or "house-visit" or "house-observe" or "pokemon-selection" or "courier" or "courier-reload" or "requirements" or "requirements-reload" or "sequence-expressions" or "sequence-edited" or "oldale-edited" or "oldale-visit" or "oldale-reload" or "oldale-shop" or
                "oldale-tour" or "oldale-tour-reload" or
                "woods-left" or "woods-right" or "woods-reload" or "drain-trainer" or "drain-wild" or "route104-sight" or
                "route104-music-woods" or "route104-music-house" or "route104-music-flowers" or "route104-music-reload" or
                "acro-terrain" or "acro-terrain-reload" or
                "route104-bridge" or "route104-bridge-reload" or "route104-ambient" or "bike-shop" or "bike-shop-reload" or "dynamo-gym-switches" or "dynamo-gym-switches-reload") || root is null ||
            !root.Name.StartsWith("EmeraldTesting-", StringComparison.Ordinal) ||
            ReadOption(arguments, "--save-dir") != Path.Combine(root.FullName, "saves") ||
            ReadOption(arguments, "--preferences-dir") != Path.Combine(root.FullName, "preferences") ||
            ReadOption(arguments, "--evidence-dir") is not { } output ||
            !Path.GetFullPath(output).StartsWith(root.FullName + Path.DirectorySeparatorChar + "run-", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Forge proof requires the private Godot launcher and a supported proof phase.");
    }

    private static string OptionName(string argument) => argument.Split('=', 2)[0];

    private static string? ReadOption(string[] arguments, string option)
    {
        var matching = arguments.Where(argument => OptionName(argument) == option).ToArray();
        if (matching.Length == 0) return null;
        if (matching.Length != 1 || !matching[0].StartsWith(option + "=", StringComparison.Ordinal) || matching[0].Length <= option.Length + 1)
            throw new ArgumentException($"Specify {option} exactly once with a value.");
        return matching[0][(option.Length + 1)..];
    }
}
