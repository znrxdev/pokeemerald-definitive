namespace Emerald.Content;

public sealed class NativeContentException(IReadOnlyList<ContentDiagnostic> diagnostics)
    : IOException(diagnostics.Count > 0 ? diagnostics[0].Message : "Native content failed validation.")
{
    public IReadOnlyList<ContentDiagnostic> Diagnostics { get; } = diagnostics;
}

public sealed record NativePackageManifest(int SchemaVersion, NativeProject Project, SortedDictionary<string, string> Assets);

public sealed class NativePackage
{
    private const int MaxPackageAssetBytes = 64 * 1024 * 1024;
    private readonly Dictionary<string, byte[]> _assets;

    private NativePackage(NativeProject project, string fingerprint, Dictionary<string, byte[]> assets) =>
        (Project, Fingerprint, _assets) = (project, fingerprint, assets);

    public NativeProject Project { get; }
    public string Fingerprint { get; }
    public byte[] ReadAsset(string path) => _assets.TryGetValue(path, out var asset)
        ? (byte[])asset.Clone()
        : throw new FileNotFoundException($"Image '{path}' is not part of this Forge package.");

    public static NativePackage Open(string manifest)
    {
        manifest = Path.GetFullPath(manifest);
        string root = Path.GetDirectoryName(manifest)!;
        NativeContentFiles.CheckRegularPath(root);
        return Open((path, limit) =>
        {
            string file = path == NativeContentJson.PackageFileName ? manifest : NativeContentFiles.Inside(root, path);
            return NativeContentFiles.Read(file, limit);
        });
    }

    /// <summary>
    /// Abre un paquete compilado desde su raíz. El lector recibe rutas relativas y un límite
    /// en bytes que debe comprobar antes de reservar cada búfer. El paquete se queda
    /// con los búferes de imagen devueltos para que la lectura ocurra una sola vez.
    /// </summary>
    public static NativePackage Open(Func<string, int, byte[]> read)
    {
        byte[] bytes = NativeContentFiles.ReadBounded(read, NativeContentJson.PackageFileName,
            NativeContentValidation.MaxDocumentBytes);
        var document = ReadManifest(bytes);
        foreach (var asset in document.Assets)
        {
            if (!NativeContentFiles.IsImagePath(asset.Key) || asset.Value is not { Length: 64 } ||
                !asset.Value.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f'))
                throw new InvalidDataException($"Invalid image path or fingerprint for '{asset.Key}' in the Forge manifest.");
        }

        RequireCompiled(document.Project);
        var assets = LoadAssets(document.Project, path =>
        {
            if (!document.Assets.TryGetValue(path, out var hash))
                throw new FileNotFoundException($"Manifest does not list {path}.");
            byte[] image = NativeContentFiles.ReadBounded(read, $"assets/{hash}.png", NativeContentValidation.MaxAssetBytes);
            if (NativeContentFiles.Fingerprint(image) != hash)
                throw new InvalidDataException($"Image '{path}' failed its integrity check.");
            return image;
        });
        if (assets.Count != document.Assets.Count)
            throw new InvalidDataException("Manifest lists images outside the project.");
        return new(document.Project, NativeContentFiles.Fingerprint(bytes), assets);
    }

    public static string Build(NativeProject project, string sourceDirectory, string outputDirectory)
    {
        RequireCompiled(project);
        var assets = LoadAssets(project, path => NativeContentFiles.ReadImage(sourceDirectory, path));
        string root = Path.GetFullPath(outputDirectory);
        Directory.CreateDirectory(root);
        NativeContentFiles.CheckRegularPath(root);
        string manifest = Path.Combine(root, NativeContentJson.PackageFileName);
        return NativeContentFiles.InExclusiveWrite(manifest, () =>
        {
            if (File.Exists(manifest))
            {
                var previous = ReadManifest(NativeContentFiles.Read(manifest, NativeContentValidation.MaxDocumentBytes));
                if (previous.Project.Id != project.Id)
                    throw new InvalidDataException($"Output belongs to Forge project '{previous.Project.Id}'. Choose another directory.");
            }
            Directory.CreateDirectory(NativeContentFiles.Inside(root, "assets"));
            var hashes = new SortedDictionary<string, string>(StringComparer.Ordinal);
            foreach (var asset in assets)
            {
                string hash = NativeContentFiles.Fingerprint(asset.Value);
                string target = NativeContentFiles.Inside(root, $"assets/{hash}.png");
                if (!File.Exists(target)) NativeContentFiles.ReplaceFile(target, asset.Value, overwrite: false);
                else if (NativeContentFiles.Fingerprint(NativeContentFiles.Read(target, NativeContentValidation.MaxAssetBytes)) != hash)
                    throw new InvalidDataException($"Staged asset '{hash}.png' failed its integrity check.");
                hashes.Add(asset.Key, hash);
            }
            byte[] bytes = NativeContentFiles.Encode(new NativePackageManifest(NativeContentJson.SchemaVersion, project, hashes));
            if (bytes.Length > NativeContentValidation.MaxDocumentBytes)
                throw new InvalidDataException("The package manifest exceeds the 16 MiB limit.");
            NativeContentFiles.ReplaceFile(manifest, bytes);
            return manifest;
        });
    }

    private static void RequireCompiled(NativeProject project)
    {
        if (project.Authoring is not null || project.Maps?.Any(map => map?.Authoring is not null) == true)
            throw new InvalidDataException("Compile prefab and terrain authoring data in Forge before packaging.");
    }

    private static NativePackageManifest ReadManifest(byte[] bytes)
    {
        var document = NativeContentFiles.Parse<NativePackageManifest>(bytes);
        if (document.SchemaVersion != NativeContentJson.SchemaVersion ||
            document.Project is null || document.Assets is not { Count: <= NativeContentValidation.MaxTilesets + NativeContentValidation.MaxCharacterSprites })
            throw new InvalidDataException($"Expected a version {NativeContentJson.SchemaVersion} Forge package.");
        return document;
    }

    private static Dictionary<string, byte[]> LoadAssets(NativeProject project, Func<string, byte[]> read)
    {
        var assets = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        int bytes = 0;
        var diagnostics = NativeContentValidation.Validate(project, path =>
        {
            byte[] asset = read(path);
            bytes += asset.Length;
            if (bytes > MaxPackageAssetBytes) throw new InvalidDataException("Package images exceed the total of 64 MiB.");
            assets.Add(path, asset);
            return asset;
        });
        if (diagnostics.Count > 0) throw new NativeContentException(diagnostics);
        return assets;
    }
}
