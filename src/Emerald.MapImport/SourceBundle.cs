using System.Security.Cryptography;
using System.Text;

namespace Emerald.MapImport;

/// <summary>Explicit source tree and deterministic provenance of the files actually read.</summary>
public sealed class SourceBundle(string root)
{
    private readonly string _root = Path.GetFullPath(root);
    private readonly SortedDictionary<string, SourceHash> _read = new(StringComparer.Ordinal);

    public SourceHash[] Sources => _read.Values.ToArray();

    public byte[] Bytes(string relative)
    {
        byte[] bytes = File.ReadAllBytes(ImportPaths.RequireSourceFile(_root, relative));
        string name = relative.Replace('\\', '/');
        var source = new SourceHash(name, Convert.ToHexString(SHA256.HashData(bytes)), bytes.Length);
        if (_read.TryGetValue(name, out var previous) && previous != source)
            throw new InvalidDataException($"Source changed during import: {name}.");
        _read[name] = source;
        return bytes;
    }

    public string Text(string relative) => Encoding.UTF8.GetString(Bytes(relative));

    public string RequireExternalOutput(string output) => ImportPaths.RequireExternalOutput(_root, output);
}
