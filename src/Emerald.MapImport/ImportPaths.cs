namespace Emerald.MapImport;

// Shared with the event import tool. Resolve the selected root independently from
// each input so a junction in either path cannot redirect a read or write.
internal static class ImportPaths
{
    internal static string RequireSourceFile(string root, string relative)
    {
        if (string.IsNullOrWhiteSpace(relative) || Path.IsPathRooted(relative) ||
            relative.StartsWith('\\') || relative.Contains(':'))
            throw new InvalidDataException("Expected a relative source file.");

        string normalized = relative.Replace('\\', '/');
        if (normalized.Split('/').Contains(".."))
            throw new InvalidDataException("Source path escapes bundle.");

        string path = Path.GetFullPath(normalized, Path.GetFullPath(root));
        string physicalRoot = Resolve(root);
        string physicalFile = Resolve(path);
        // Use exact component spelling for reads, including case-sensitive Windows directories.
        string prefix = Path.EndsInDirectorySeparator(physicalRoot)
            ? physicalRoot : physicalRoot + Path.DirectorySeparatorChar;
        if (!physicalFile.StartsWith(prefix, StringComparison.Ordinal))
            throw new InvalidDataException("Source path escapes bundle.");
        return physicalFile;
    }

    internal static string RequireExternalOutput(string root, string output)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(output);
        string fullPath = Path.GetFullPath(output);
        string relative = Path.GetRelativePath(Resolve(root), Resolve(fullPath));
        if (!Path.IsPathRooted(relative) && relative != ".." &&
            !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new InvalidDataException("Use an output outside the source bundle.");
        return fullPath;
    }

    private static string Resolve(string path, int remainingLinks = 40)
    {
        string full = Path.GetFullPath(path);
        string current = Path.GetPathRoot(full)!;
        foreach (string segment in full[current.Length..].Split(Path.DirectorySeparatorChar,
                     StringSplitOptions.RemoveEmptyEntries))
        {
            current = Path.Combine(current, segment);
            var entry = new FileInfo(current);
            if (entry.LinkTarget is not { } target)
                continue;
            if (remainingLinks-- <= 0)
                throw new InvalidDataException("Too many links in import path.");
            current = Resolve(Path.GetFullPath(target, Path.GetDirectoryName(current)!), remainingLinks);
        }
        return current;
    }
}
