using System.Security.Cryptography;
using System.Text.Json;

namespace Emerald.Battle;

internal static class BattleResources
{
    internal static Stream Open(string file) =>
        typeof(BattleResources).Assembly.GetManifestResourceStream("Emerald.Battle.Data." + file)
            ?? throw new InvalidDataException($"Missing battle resource {file}.");

    // Preserve the original UTF-8 bytes, including the final newline of the turn-order profile.
    // Supplements authenticate the base document before their rows can be merged.
    internal static (TBase Base, TSupplement Supplement, string BaseHash) ReadPair<TBase, TSupplement>(string file)
        where TBase : class where TSupplement : class
    {
        using var input = Open(file);
        using var buffer = new MemoryStream();
        input.CopyTo(buffer);
        var bytes = buffer.GetBuffer().AsSpan(0, checked((int)buffer.Length));
        var reader = new Utf8JsonReader(bytes);
        if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject ||
            !reader.Read() || !reader.ValueTextEquals("Base"))
            throw new InvalidDataException($"Missing base profile in {file}.");
        int start = checked((int)reader.BytesConsumed);
        var profile = JsonSerializer.Deserialize<TBase>(ref reader)
            ?? throw new InvalidDataException($"Empty base profile in {file}.");
        int end = checked((int)reader.BytesConsumed);
        while (end < bytes.Length && bytes[end] is 10 or 13 or 32 or 9)
            end++;
        string digest = Convert.ToHexString(SHA256.HashData(bytes[start..end]));
        if (!reader.Read() || !reader.ValueTextEquals("Supplement"))
            throw new InvalidDataException($"Missing supplement in {file}.");
        var supplement = JsonSerializer.Deserialize<TSupplement>(ref reader)
            ?? throw new InvalidDataException($"Empty supplement in {file}.");
        if (!reader.Read() || reader.TokenType != JsonTokenType.EndObject || reader.Read())
            throw new InvalidDataException($"Unexpected data in {file}.");
        return (profile, supplement, digest);
    }
}
