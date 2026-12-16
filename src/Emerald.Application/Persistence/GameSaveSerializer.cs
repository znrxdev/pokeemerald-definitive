using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Emerald.Application;

internal static class GameSaveSerializer
{
    internal static byte[] Encode(TraversalSession session)
    {
        var state = session.CaptureSaveState();
        // Los bytes usados para la huella son exactamente los que se publican.
        byte[] payload = JsonSerializer.SerializeToUtf8Bytes(state, GameSaveJson.Options);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteString("format", GameSaveJson.Format);
            writer.WriteNumber("schemaVersion", GameSave.CurrentSchema);
            writer.WriteString("compatibility", GameSave.CurrentCompatibility);
            writer.WritePropertyName("state");
            writer.WriteRawValue(payload, skipInputValidation: true);
            writer.WriteString("integritySha256", Convert.ToHexString(SHA256.HashData(payload)));
            writer.WriteEndObject();
        }
        if (stream.Length > GameSaveJson.MaximumBytes)
            throw new InvalidDataException("Save exceeds the supported size limit.");
        return stream.ToArray();
    }

    internal static GameSaveState Decode(byte[] bytes) => Decode(bytes, out _);

    internal static GameSaveState Decode(byte[] bytes, out int sourceVersion)
    {
        if (bytes.Length > GameSaveJson.MaximumBytes)
            throw new InvalidDataException("Save exceeds the supported size limit.");
        using var document = JsonDocument.Parse(bytes, new() { MaxDepth = GameSaveJson.Options.MaxDepth });
        var root = document.RootElement;
        GameSaveJson.RejectDuplicates(root);
        GameSaveJson.Shape(root, "format schemaVersion compatibility state integritySha256");
        sourceVersion = root.GetProperty("schemaVersion").GetInt32();
        if (sourceVersion is >= 1 and <= 17)
            return LegacySaveReader.Decode(bytes, root).ToState();
        if (sourceVersion != GameSave.CurrentSchema ||
            root.GetProperty("format").GetString() != GameSaveJson.Format ||
            root.GetProperty("compatibility").GetString() != GameSave.CurrentCompatibility)
            throw new InvalidDataException("Unsupported GameSave schema version or compatibility contract.");

        var save = root.Deserialize<GameSave>(GameSaveJson.Options);
        if (save?.State is not { Domain: not null } state || state.Campaign is { Timeline: null })
            throw new InvalidDataException("Incomplete save state.");
        byte[] canonical = JsonSerializer.SerializeToUtf8Bytes(state, GameSaveJson.Options);
        if (save.IntegritySha256 != Convert.ToHexString(SHA256.HashData(canonical)))
            throw new InvalidDataException("GameSave integrity mismatch.");

        // Un miembro omitido podría tomar el valor predeterminado y producir la misma huella.
        // Se compara también la estructura, sin exigir orden de propiedades ni espaciado.
        if (!JsonNode.DeepEquals(JsonNode.Parse(canonical), JsonNode.Parse(root.GetProperty("state").GetRawText())))
            throw new InvalidDataException("Missing or invalid canonical save fields.");
        return state;
    }
}
