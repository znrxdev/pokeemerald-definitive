namespace Emerald.Content;

public sealed record NativeCampaignPackageReference(string Id, string Manifest, string Sha256)
{
    public string[] AdaptMaps { get; init; } = [];
}
public sealed record NativeCampaignConnection(string From, string To, NativeFacing Direction, int Offset = 0)
{
    // An explicitly declared crossing between differently placed landscape frames.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool SeparateView { get; init; }
}
public sealed record NativeCampaignPortal(string Map, NativePoint At);
public sealed record NativeCampaignVariableCondition(string Package, string Variable, int Value);
public sealed record NativeCampaignWarp(NativeCampaignPortal From, NativeCampaignPortal To)
{
    public NativeCampaignVariableCondition? Condition { get; init; }
}

// Reuse an existing interior's exits and actor scripts in a separately identified layout.
// Saves inside the original room continue to resolve against its original geometry.
public sealed record NativeInteriorReplacement(string From, string To, NativePoint[] Exits,
    Dictionary<string, NativePoint> Actors);

public sealed record NativeCampaignManifest(int SchemaVersion, NativeCampaignPackageReference[] Packages)
{
    public NativeCampaignConnection[] ReplacedConnections { get; init; } = [];
    public NativeCampaignConnection[] Connections { get; init; } = [];
    public NativeInteriorReplacement[] Interiors { get; init; } = [];
    public NativeCampaignWarp[] Warps { get; init; } = [];
}

/// <summary>Despliegue validado de una campaña, con sus paquetes en el orden declarado.</summary>
public sealed class InstalledNativeCampaign
{
    public const string DirectoryName = "NativeCampaign";
    public const string ManifestName = "campaign-packages.json";

    private InstalledNativeCampaign(NativeCampaignManifest manifest, NativePackage[] packages)
    {
        Manifest = manifest;
        Packages = Array.AsReadOnly(packages);
    }

    public NativeCampaignManifest Manifest { get; }
    public IReadOnlyList<NativePackage> Packages { get; }

    public static InstalledNativeCampaign? OpenIfInstalled(string installationDirectory)
    {
        string root = Path.GetFullPath(Path.Combine(installationDirectory, DirectoryName));
        NativeContentFiles.CheckRegularPath(root);
        string path = Path.Combine(root, ManifestName);
        NativeContentFiles.CheckRegularPath(path);
        try
        {
            if ((File.GetAttributes(path) & FileAttributes.Directory) != 0)
                throw new InvalidDataException("The native campaign manifest must be a regular file.");
        }
        catch (FileNotFoundException)
        {
            return null;
        }
        catch (DirectoryNotFoundException)
        {
            return null;
        }

        // Solo el manifiesto raíz puede ser opcional. Una dependencia ausente es un error.
        return Open((relative, limit) => NativeContentFiles.Read(NativeContentFiles.Inside(root, relative), limit));
    }

    /// <summary>
    /// Lee un despliegue completo en orden. El lector recibe rutas relativas a NativeCampaign
    /// con separador '/' y el máximo de bytes que puede reservar por recurso.
    /// </summary>
    public static InstalledNativeCampaign Open(Func<string, int, byte[]> read)
    {
        var manifest = NativeContentFiles.Parse<NativeCampaignManifest>(
            NativeContentFiles.ReadBounded(read, ManifestName, NativeContentValidation.MaxDocumentBytes));
        if (manifest.SchemaVersion != 1 || manifest.Packages is not { Length: > 0 } ||
            manifest.ReplacedConnections is null || manifest.Connections is null || manifest.Warps is null || manifest.Interiors is null)
            throw new InvalidDataException("Expected a version 1 native campaign deployment and its package list.");

        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var packages = new List<NativePackage>();
        foreach (var reference in manifest.Packages)
        {
            if (reference is null || !NativeContentValidation.IsId(reference.Id) || !ids.Add(reference.Id))
                throw new InvalidDataException($"Invalid or duplicate campaign package ID '{reference?.Id}'.");
            if (reference.Manifest is not { Length: > 0 and <= 240 } ||
                !NativeContentFiles.IsRelativePath(reference.Manifest))
                throw new InvalidDataException($"Invalid package path '{reference.Manifest}' for '{reference.Id}'.");

            // El PCK usa rutas virtuales. El directorio del paquete se determina sin convertir
            // los separadores a los del sistema de archivos local.
            int fileStart = reference.Manifest.LastIndexOf('/') + 1;
            if (reference.Manifest[fileStart..] != NativeContentJson.PackageFileName)
                throw new InvalidDataException($"Expected {NativeContentJson.PackageFileName} for '{reference.Id}'.");
            if (reference.Sha256 is not { Length: 64 } ||
                !reference.Sha256.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f'))
                throw new InvalidDataException($"Invalid SHA-256 for campaign package '{reference.Id}'.");

            string directory = reference.Manifest[..fileStart];
            var package = NativePackage.Open((relative, limit) => read(directory + relative, limit));
            if (!string.Equals(reference.Id, package.Project.Id, StringComparison.Ordinal) ||
                !string.Equals(reference.Sha256, package.Fingerprint, StringComparison.Ordinal))
                throw new InvalidDataException($"Installed package '{reference.Id}' does not match the campaign manifest.");
            packages.Add(package);
        }
        return new(manifest, packages.ToArray());
    }
}
