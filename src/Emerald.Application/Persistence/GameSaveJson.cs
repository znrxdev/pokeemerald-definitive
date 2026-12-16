using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Emerald.Application;

internal static class GameSaveJson
{
    internal const string Format = "EmeraldDefinitive.GameSave";
    internal const int MaximumBytes = 2 * 1024 * 1024;
    internal static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        MaxDepth = 40
    };

    // Hash the typed payload with its original schema, never the outer envelope or the migrated state.
    internal static string Digest<T>(T state) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(state, Options)));

    internal static void Shape(JsonElement node, string names)
    {
        if (node.ValueKind != JsonValueKind.Object || !node.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal)
            .SequenceEqual(names.Split(' ').Order(StringComparer.Ordinal)))
            throw new InvalidDataException("Missing or unknown save fields; no defaults are invented.");
    }

    internal static void RejectDuplicates(JsonElement node)
    {
        if (node.ValueKind == JsonValueKind.Object)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in node.EnumerateObject())
            {
                if (!names.Add(property.Name))
                    throw new InvalidDataException("Duplicate JSON field: " + property.Name);
                RejectDuplicates(property.Value);
            }
        }
        else if (node.ValueKind == JsonValueKind.Array)
        foreach (var value in node.EnumerateArray())
            RejectDuplicates(value);
    }
}
