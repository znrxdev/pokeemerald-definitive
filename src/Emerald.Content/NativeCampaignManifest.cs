namespace Emerald.Content;

public sealed record NativeCampaignPackageReference(string Id, string Manifest, string Sha256);
public sealed record NativeCampaignConnection(string From, string To, NativeFacing Direction, int Offset = 0);
public sealed record NativeCampaignPortal(string Map, NativePoint At);
public sealed record NativeCampaignVariableCondition(string Package, string Variable, int Value);
public sealed record NativeCampaignWarp(NativeCampaignPortal From, NativeCampaignPortal To)
{
    public NativeCampaignVariableCondition? Condition { get; init; }
}

public sealed record NativeCampaignManifest(int SchemaVersion, NativeCampaignPackageReference[] Packages)
{
    public NativeCampaignConnection[] ReplacedConnections { get; init; } = [];
    public NativeCampaignConnection[] Connections { get; init; } = [];
    public NativeCampaignWarp[] Warps { get; init; } = [];
}

/// <summary>One deployment's explicit, versioned set of native campaign packages.</summary>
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
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }

        var manifest = NativeContentFiles.Parse<NativeCampaignManifest>(
            NativeContentFiles.Read(path, NativeContentValidation.MaxDocumentBytes));
        if (manifest.SchemaVersion != 1 || manifest.Packages is not { Length: > 0 } ||
            manifest.ReplacedConnections is null || manifest.Connections is null || manifest.Warps is null)
            throw new InvalidDataException("Expected a version 1 native campaign deployment and its package list.");

        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var packages = new List<NativePackage>();
        foreach (var reference in manifest.Packages)
        {
            if (reference is null || !NativeContentValidation.IsId(reference.Id) || !ids.Add(reference.Id) ||
                reference.Manifest is not { Length: > 0 and <= 240 } ||
                !reference.Manifest.Split('/')[^1].Equals(NativeContentJson.PackageFileName, StringComparison.Ordinal) ||
                reference.Sha256 is not { Length: 64 } || !reference.Sha256.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f'))
                throw new InvalidDataException("Invalid or duplicate native campaign package reference.");

            var package = NativePackage.Open(NativeContentFiles.Inside(root, reference.Manifest));
            if (!string.Equals(reference.Id, package.Project.Id, StringComparison.Ordinal) ||
                !string.Equals(reference.Sha256, package.Fingerprint, StringComparison.Ordinal))
                throw new InvalidDataException($"Installed package '{reference.Id}' does not match the campaign manifest.");
            packages.Add(package);
        }
        return new(manifest, packages.ToArray());
    }
}
