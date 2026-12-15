using System.Text.Json;

namespace Emerald.Application;

internal static class ApplicationData
{
    // The caller owns schema validation and the lifetime of the decoded catalog.
    internal static T Read<T>(string file) where T : class
    {
        string name = "Emerald.Application.Data." + file;
        using var stream = typeof(ApplicationData).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidDataException($"Missing embedded resource {name}.");
        return JsonSerializer.Deserialize<T>(stream)
            ?? throw new InvalidDataException($"Empty embedded resource {name}.");
    }
}
