namespace Emerald.Application;

public sealed record GameLaunchStorage(string SaveDirectory, string PreferencesDirectory, string SaveSlot, bool DeveloperMode)
{
    public static GameLaunchStorage Resolve(string userDirectory, IReadOnlyList<string> arguments,
        bool enterDeveloperMode = false)
    {
        string? Option(string name) => arguments.FirstOrDefault(argument =>
            argument.StartsWith(name + "=", StringComparison.Ordinal))?.Split('=', 2)[1];

        var saveOverride = Option("--save-dir");
        var preferencesOverride = Option("--preferences-dir");
        if (enterDeveloperMode || arguments.Contains("--developer-mode", StringComparer.Ordinal))
        {
            string developer = Path.Combine(userDirectory, "developer");
            string saves = saveOverride is null ? Path.Combine(developer, "saves") : Path.Combine(saveOverride, "developer");
            string preferences = preferencesOverride is not null ? Path.Combine(preferencesOverride, "developer")
                : saveOverride is not null ? Path.Combine(saves, "config") : Path.Combine(developer, "config");
            return new(Path.GetFullPath(saves), Path.GetFullPath(preferences), "dev-general.json", true);
        }

        string saveDirectory = saveOverride ?? Path.Combine(userDirectory, "saves");
        string preferencesDirectory = preferencesOverride ?? (saveOverride is null
            ? Path.Combine(userDirectory, "config") : Path.Combine(saveDirectory, "config"));
        return new(Path.GetFullPath(saveDirectory), Path.GetFullPath(preferencesDirectory),
            Option("--save-slot") ?? "gamesave-v1.json", false);
    }
}
