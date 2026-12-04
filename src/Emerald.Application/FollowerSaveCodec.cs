using System.Security.Cryptography;
using System.Text.Json;

namespace Emerald.Application;

internal static class FollowerSaveCodec
{
    private const int Version = 17;
    private const string Compatibility = "canonical-domain-v17-follower-v1";

    private sealed record Payload(JsonElement BaseSave, uint FollowerPersonality);
    private sealed record Envelope(string Format, int SchemaVersion, string Compatibility, Payload State, string IntegritySha256);

    internal static byte[] Encode(byte[] baseSave, uint personality)
    {
        using var document = JsonDocument.Parse(baseSave, new() { MaxDepth = GameSaveJson.Options.MaxDepth });
        var payload = new Payload(document.RootElement, personality);
        return JsonSerializer.SerializeToUtf8Bytes(
            new Envelope(GameSaveJson.Format, Version, Compatibility, payload, Digest(payload)), GameSaveJson.Options);
    }

    internal static DecodedGameSave001 Decode(byte[] bytes, JsonElement root)
    {
        if (root.GetProperty("format").GetString() != GameSaveJson.Format ||
            root.GetProperty("compatibility").GetString() != Compatibility)
            throw new InvalidDataException("Unsupported follower save.");

        var state = root.GetProperty("state");
        GameSaveJson.Shape(state, "baseSave followerPersonality");
        var baseSave = state.GetProperty("baseSave");
        GameSaveJson.Shape(baseSave, "format schemaVersion compatibility state integritySha256");
        if (baseSave.GetProperty("schemaVersion").GetInt32() is < 1 or >= Version)
            throw new InvalidDataException("The follower save must wrap an earlier save schema.");
        var envelope = JsonSerializer.Deserialize<Envelope>(bytes, GameSaveJson.Options);
        if (envelope?.State is not { } payload || envelope.IntegritySha256 != Digest(payload))
            throw new InvalidDataException("The follower save failed its integrity check.");
        var decoded = GameSaveIdentityCodec001.Decode(JsonSerializer.SerializeToUtf8Bytes(payload.BaseSave, GameSaveJson.Options));
        if (!decoded.Domain.Party.Any(member => member?.Personality == payload.FollowerPersonality))
            throw new InvalidDataException("The saved follower is absent from the party.");
        return decoded with { SchemaVersion = Version, FollowerPersonality = payload.FollowerPersonality };
    }

    private static string Digest(Payload payload) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(payload, GameSaveJson.Options)));
}
