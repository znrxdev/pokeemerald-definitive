using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Emerald.Content;

public static class NativeContentFiles
{
    public static string Fingerprint(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    public static byte[] Read(string path, int limit)
    {
        CheckRegularPath(path);
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        long length = stream.Length;
        if (length is <= 0 || length > limit)
            throw new InvalidDataException($"File '{path}' is empty or exceeds the {limit / (1024 * 1024)} MiB limit.");
        var bytes = new byte[(int)length];
        stream.ReadExactly(bytes);
        if (stream.ReadByte() != -1)
            throw new IOException($"File '{path}' changed while reading.");
        return bytes;
    }

    // El proveedor limita el tamaño antes de reservar. Verificamos también los bytes que entrega,
    // para que una fuente en memoria respete el mismo contrato que un archivo de disco.
    internal static byte[] ReadBounded(Func<string, int, byte[]> read, string path, int limit)
    {
        byte[] bytes = read(path, limit);
        if (bytes is not { Length: > 0 } || bytes.Length > limit)
            throw new InvalidDataException($"File '{path}' is empty or exceeds the {limit / (1024 * 1024)} MiB limit.");
        return bytes;
    }

    public static T Parse<T>(byte[] bytes) where T : class =>
        JsonSerializer.Deserialize<T>(bytes, NativeContentJson.Options) ?? throw new InvalidDataException("Empty content document.");

    public static byte[] Encode<T>(T value) => JsonSerializer.SerializeToUtf8Bytes(value, NativeContentJson.Options);

    public static byte[] ReadImage(string directory, string relativePath)
    {
        if (!IsImagePath(relativePath)) throw new InvalidDataException($"Invalid image path '{relativePath}'.");
        return Read(Inside(directory, relativePath), NativeContentValidation.MaxAssetBytes);
    }

    public static bool IsImagePath(string? path) => path is { Length: > 4 and <= 240 } &&
        path.EndsWith(".png", StringComparison.OrdinalIgnoreCase) && IsRelativePath(path);

    internal static bool IsRelativePath(string path) => path.Split('/').All(IsFilePart);

    /// <summary>Resuelve una ruta de contenido relativa y comprueba cada directorio antes de acceder al archivo.</summary>
    public static string Inside(string directory, string relativePath)
    {
        string path = Path.GetFullPath(directory);
        CheckRegularPath(path);
        foreach (string part in relativePath.Split('/'))
        {
            if (!IsFilePart(part)) throw new InvalidDataException($"Invalid file path '{relativePath}'.");
            path = Path.Combine(path, part);
            CheckRegularPath(path);
        }
        return path;
    }

    private static bool IsFilePart(string part)
    {
        if (part.Length is 0 or > 96 || part[0] == '.' || part[^1] == '.' ||
            !part.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '-')) return false;
        string stem = part.Split('.')[0].ToUpperInvariant();
        return stem is not ("CON" or "PRN" or "AUX" or "NUL") &&
            !(stem.Length == 4 && char.IsAsciiDigit(stem[3]) && (stem.StartsWith("COM", StringComparison.Ordinal) ||
                stem.StartsWith("LPT", StringComparison.Ordinal)));
    }

    public static void CheckRegularPath(string path)
    {
        try
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("Content paths cannot be symbolic links or reparse points.");
        }
        catch (FileNotFoundException) { }
        catch (DirectoryNotFoundException) { }
    }

    public static T InExclusiveWrite<T>(string path, Func<T> write)
    {
        string name = Path.GetFullPath(path);
        if (OperatingSystem.IsWindows()) name = name.ToUpperInvariant();
        using var gate = new Mutex(false, $"EmeraldForge-{Fingerprint(Encoding.UTF8.GetBytes(name))}");
        try
        {
            if (!gate.WaitOne(TimeSpan.FromSeconds(10))) throw new IOException("Another Forge process is writing this file.");
        }
        catch (AbandonedMutexException)
        {
            // The holder stopped mid-write. The previous file is still atomic and will be checked again.
        }
        try
        {
            CheckRegularPath(path);
            return write();
        }
        finally { gate.ReleaseMutex(); }
    }

    public static void ReplaceFile(string path, byte[] bytes, bool overwrite = true)
    {
        string directory = Path.GetDirectoryName(Path.GetFullPath(path))!;
        string temporary = Path.Combine(directory, $".forge-{Guid.NewGuid():N}.tmp");
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temporary, path, overwrite);
        }
        finally { File.Delete(temporary); }
    }
}
