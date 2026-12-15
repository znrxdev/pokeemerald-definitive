using Emerald.Content;

namespace Emerald.Application;

public sealed record GameLaunchStorage(string SaveDirectory, string PreferencesDirectory, string SaveSlot, bool DeveloperMode)
{
    public static GameLaunchStorage ResolveForge(string userDirectory, IReadOnlyList<string> arguments, string packageId)
    {
        if (!arguments.Contains("--developer-mode", StringComparer.Ordinal))
            throw new InvalidOperationException("Forge packages require --developer-mode.");
        if (!NativeContentValidation.IsId(packageId))
            throw new ArgumentException("Invalid Forge package storage ID.", nameof(packageId));

        var developer = Resolve(userDirectory, arguments, enterDeveloperMode: true);
        // Escape uppercase letters so distinct IDs stay distinct on Windows.
        string directory = "package-" + string.Concat(packageId.Select(character => char.IsAsciiLetterUpper(character)
            ? "~" + char.ToLowerInvariant(character) : character.ToString()));
        return new(Path.Combine(developer.SaveDirectory, "forge", directory),
            Path.Combine(developer.PreferencesDirectory, "forge", directory), "world.json", true);
    }

    public static GameLaunchStorage Resolve(string userDirectory, IReadOnlyList<string> arguments,
        bool? enterDeveloperMode = null)
    {
        string? Option(string name) => arguments.FirstOrDefault(argument =>
            argument.StartsWith(name + "=", StringComparison.Ordinal))?.Split('=', 2)[1];

        var saveOverride = Option("--save-dir");
        var preferencesOverride = Option("--preferences-dir");
        if (enterDeveloperMode ?? arguments.Contains("--developer-mode", StringComparer.Ordinal))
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
