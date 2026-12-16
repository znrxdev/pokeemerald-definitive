using System.Text.Json;

namespace Emerald.World;

internal static class WorldData
{
    // The caller owns schema validation and the lifetime of the decoded catalog.
    internal static T Read<T>(string file) where T : class
    {
        string name = "Emerald.World.Data." + file;
        using var stream = typeof(WorldData).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidDataException($"Missing embedded resource {name}.");
        return JsonSerializer.Deserialize<T>(stream)
            ?? throw new InvalidDataException($"Empty embedded resource {name}.");
    }
}
