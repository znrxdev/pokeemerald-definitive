using Emerald.Content;

namespace Emerald.Forge.Core;

public static class CampaignBuild
{
    private sealed record Recipe(int SchemaVersion, string[] Projects)
    {
        public NativeCampaignConnection[] ReplacedConnections { get; init; } = [];
        public NativeCampaignConnection[] Connections { get; init; } = [];
        public NativeInteriorReplacement[] Interiors { get; init; } = [];
        public NativeCampaignWarp[] Warps { get; init; } = [];
    }

    /// <summary>Prepara los paquetes que exportará Godot y devuelve la ruta del manifiesto de campaña.</summary>
    public static string Stage(string recipePath, string outputDirectory, string? checkout = null)
    {
        string recipe = Path.GetFullPath(recipePath);
        string output = Path.TrimEndingDirectorySeparator(Path.GetFullPath(outputDirectory));
        var parent = Directory.GetParent(output) ?? throw new InvalidDataException("Choose a campaign output folder.");
        for (DirectoryInfo? directory = parent; directory is not null; directory = directory.Parent)
            NativeContentFiles.CheckRegularPath(directory.FullName);

        return NativeContentFiles.InExclusiveWrite(output, () =>
        {
            // Una entrega incompleta nunca sustituye a la que está usando el editor.
            // Las dos carpetas temporales están junto a la salida para renombrarlas en el mismo volumen.
            string candidate = Path.Combine(parent.FullName, $".forge-stage-{Guid.NewGuid():N}");
            string previous = candidate + ".previous";
            if (Directory.Exists(candidate) || Directory.Exists(previous))
                throw new IOException("Temporary campaign output already exists.");
            Directory.CreateDirectory(candidate);
            try
            {
                BuildPackages(recipe, candidate, checkout);
                Verify(candidate);
                if (Directory.Exists(output))
                {
                    if (Directory.EnumerateFileSystemEntries(output).Any())
                        Verify(output);
                    Directory.Move(output, previous);
                }
                try
                {
                    Directory.Move(candidate, output);
                }
                catch
                {
                    if (Directory.Exists(previous))
                        Directory.Move(previous, output);
                    throw;
                }
                if (Directory.Exists(previous))
                    Directory.Delete(previous, recursive: true);
            }
            finally
            {
                if (Directory.Exists(candidate))
                    Directory.Delete(candidate, recursive: true);
            }
            return Path.Combine(output, InstalledNativeCampaign.ManifestName);
        });
    }

    private static void BuildPackages(string recipePath, string output, string? checkout)
    {
        var recipe = NativeContentFiles.Parse<Recipe>(
            NativeContentFiles.Read(recipePath, NativeContentValidation.MaxDocumentBytes));
        if (recipe.SchemaVersion != 1 || recipe.Projects is not { Length: > 0 })
            throw new InvalidDataException($"Expected a version 1 campaign recipe with projects in '{recipePath}'.");

        string root = Path.GetDirectoryName(recipePath)!;
        var packages = new List<NativeCampaignPackageReference>();
        var projects = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var maps = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string relative in recipe.Projects)
        {
            if (string.IsNullOrWhiteSpace(relative))
                throw new InvalidDataException($"Missing a project path in '{recipePath}'.");
            var source = ForgeWorkspace.Open(NativeContentFiles.Inside(root, relative));
            var project = source.Project;
            if (!NativeContentValidation.IsId(project.Id) || !projects.Add(project.Id))
                throw new InvalidDataException($"Invalid or duplicate campaign project '{project.Id}' in '{relative}'.");

            string folder = NativeContentFiles.Inside(output, project.Id);
            if (checkout is not null && project.Maps.Any(map => map.CampaignBase is not null))
                LegacyWorkspace.PrepareCampaign(checkout, source);
            string manifest = ForgeWorkspace.Build(source, folder);
            foreach (var map in project.Maps)
                if (!maps.Add(map.Id))
                    throw new InvalidDataException($"Map '{map.Id}' in '{relative}' is already in another package.");

            // El importador de texturas de Godot modificaría el contenido del PNG y su huella.
            foreach (string image in Directory.GetFiles(Path.Combine(folder, "assets"), "*.png"))
                File.Move(image, image + ".bytes");

            string hash = NativeContentFiles.Fingerprint(
                NativeContentFiles.Read(manifest, NativeContentValidation.MaxDocumentBytes));
            packages.Add(new(project.Id, $"{project.Id}/{NativeContentJson.PackageFileName}", hash)
            {
                AdaptMaps = project.Maps.Where(map => map.CampaignBase is not null).Select(map => map.Id).ToArray()
            });
        }

        var campaign = new NativeCampaignManifest(1, packages.ToArray())
        {
            ReplacedConnections = recipe.ReplacedConnections,
            Connections = recipe.Connections,
            Interiors = recipe.Interiors,
            Warps = recipe.Warps
        };
        NativeContentFiles.ReplaceFile(Path.Combine(output, InstalledNativeCampaign.ManifestName),
            NativeContentFiles.Encode(campaign), overwrite: false);
    }

    private static void Verify(string root)
    {
        // El propio lector del juego comprueba versiones y huellas. El recorrido permite distinguir
        // una salida de Forge de una carpeta con archivos del usuario antes de reemplazarla.
        var expected = new HashSet<string>(StringComparer.Ordinal);
        InstalledNativeCampaign.Open((relative, limit) =>
        {
            if (relative.EndsWith(".png", StringComparison.Ordinal))
                relative += ".bytes";
            string path = NativeContentFiles.Inside(root, relative);
            for (string? entry = path; entry is not null && entry != root; entry = Path.GetDirectoryName(entry))
                expected.Add(entry);
            return NativeContentFiles.Read(path, limit);
        });
        foreach (string entry in Directory.EnumerateFileSystemEntries(root, "*", SearchOption.AllDirectories))
        {
            NativeContentFiles.CheckRegularPath(entry);
            if (!expected.Contains(entry))
                throw new IOException($"Campaign output contains unrelated content: '{entry}'.");
        }
    }
}
