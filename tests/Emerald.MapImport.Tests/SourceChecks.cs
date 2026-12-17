using Emerald.MapImport;
using System.Security.Cryptography;

internal static class SourceChecks
{
    public static void Run()
    {
        var fixture = Directory.CreateTempSubdirectory("EmeraldMapSource-");
        try
        {
            var root = fixture.CreateSubdirectory("source");
            var other = fixture.CreateSubdirectory("source-copy");
            var input = Path.Combine(root.FullName, "a.bin");
            File.WriteAllBytes(input, [1, 2, 3]);
            File.WriteAllBytes(Path.Combine(root.FullName, "z.bin"), [4]);
            File.WriteAllBytes(Path.Combine(other.FullName, "outside.bin"), [5]);

            var source = new SourceBundle(root.FullName + Path.DirectorySeparatorChar);
            Reject(() => source.Bytes(input));
            Reject(() => source.Bytes("../source-copy/outside.bin"));
            Reject(() => source.Bytes(@"..\SOURCE\outside.bin"));
            Reject(() => source.RequireExternalOutput(root.FullName));
            Reject(() => source.RequireExternalOutput(Path.Combine(root.FullName, "new", "out.json")));
            source.RequireExternalOutput(Path.Combine(other.FullName, "result"));

            source.Bytes("z.bin");
            source.Bytes("a.bin");
            source.Bytes("z.bin");
            var sources = source.Sources;
            if (sources.Length != 2 || sources[0] != new SourceHash("a.bin",
                    Convert.ToHexString(SHA256.HashData(new byte[] { 1, 2, 3 })), 3) || sources[1].Path != "z.bin")
                throw new InvalidDataException("Unstable source provenance.");
            File.WriteAllBytes(input, [4, 5, 6]);
            Reject(() => source.Bytes("a.bin"));

            var alias = Path.Combine(root.FullName, "linked");
            try
            {
                Directory.CreateSymbolicLink(alias, other.FullName);
            }
            catch (Exception error) when (error is UnauthorizedAccessException or PlatformNotSupportedException ||
                OperatingSystem.IsWindows() && error is IOException && (error.HResult & 0xffff) == 1314)
            {
                Console.Error.WriteLine("Symlink fixture unavailable: " + error.Message);
                return;
            }
            try
            {
                Reject(() => source.Bytes("linked/outside.bin"));
                Reject(() => new SourceBundle(other.FullName).RequireExternalOutput(Path.Combine(alias, "result")));
            }
            finally
            {
                Directory.Delete(alias);
            }
        }
        finally
        {
            fixture.Delete(recursive: true);
        }
    }

    private static void Reject(Action action)
    {
        try { action(); }
        catch (InvalidDataException) { return; }
        throw new InvalidDataException("Expected source confinement or provenance rejection.");
    }
}
