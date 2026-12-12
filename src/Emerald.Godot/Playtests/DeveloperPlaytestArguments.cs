internal static class DeveloperPlaytestArguments
{
    internal static string? Read(string[] arguments)
    {
        string? mode = arguments.FirstOrDefault(argument => argument.StartsWith("--developer-playtest=", StringComparison.Ordinal))?
            .Split('=', 2)[1];
        if (mode is null) return null;
        var root = new DirectoryInfo(Path.GetTempPath()).Parent;
        if (mode is not ("write" or "read" or "reset" or "mega" or "battle" or "battle-lifecycle" or "battle-outcomes" or "rematch" or
            "ordinary-encounters" or "evolution-battle" or "evolution-trainer" or "fixed-damage" or "slakoth") || root is null ||
            !root.Name.StartsWith("EmeraldTesting-", StringComparison.Ordinal) ||
            !arguments.Contains("--developer-mode") ||
            !Matches("--save-dir", "saves") || !Matches("--preferences-dir", "preferences") ||
            !arguments.Any(argument => argument.StartsWith("--evidence-dir=" + root.FullName + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("Developer playtests require the private Godot launcher.");

        return mode;

        bool Matches(string option, string folder) => arguments.Contains(option + "=" + Path.Combine(root.FullName, folder),
            StringComparer.OrdinalIgnoreCase);
    }
}
