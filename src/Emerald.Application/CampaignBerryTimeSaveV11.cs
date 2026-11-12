using System.Security.Cryptography;
using System.Text.Json;

namespace Emerald.Application;

internal sealed record GameSaveStateV11BerryTime(JsonElement BaseSave, long LastBerryUpdateSeconds);
internal sealed record GameSaveV11BerryTime(string Format, int SchemaVersion, string Compatibility,
    GameSaveStateV11BerryTime State, string IntegritySha256);

internal static class CampaignBerryTimeCodec002
{
    internal const string Compatibility = "canonical-domain-v11-berry-clock-seconds-v1";

    internal static byte[] Encode(byte[] baseSave, long seconds)
    {
        using var document = JsonDocument.Parse(baseSave);
        var payload = new GameSaveStateV11BerryTime(document.RootElement, seconds);
        return JsonSerializer.SerializeToUtf8Bytes(
            new GameSaveV11BerryTime(GameSaveJson.Format, 11, Compatibility, payload, Digest(payload)),
            GameSaveJson.Options);
    }

    internal static DecodedGameSave001 Decode(byte[] bytes, JsonElement root)
    {
        var state = root.GetProperty("state");
        GameSaveJson.Shape(state, "baseSave lastBerryUpdateSeconds");
        var baseSave = state.GetProperty("baseSave");
        GameSaveJson.Shape(baseSave, "format schemaVersion compatibility state integritySha256");
        if (baseSave.GetProperty("schemaVersion").GetInt32() is < 6 or > 10)
            throw new InvalidDataException("V11 requires one V6–V10 campaign save.");
        var envelope = JsonSerializer.Deserialize<GameSaveV11BerryTime>(bytes, GameSaveJson.Options);
        if (envelope?.State is not { } payload || envelope.IntegritySha256 != Digest(payload))
            throw new InvalidDataException("Missing or invalid V11 berry time payload.");

        var decoded = GameSaveIdentityCodec001.Decode(JsonSerializer.SerializeToUtf8Bytes(
            payload.BaseSave, GameSaveJson.Options));
        if (decoded.CampaignBerries002 is not { } campaign)
            throw new InvalidDataException("V11 requires the existing campaign clock.");
        WorldClock.ValidateBerryCursor002(campaign.Clock, payload.LastBerryUpdateSeconds);
        return decoded with { SchemaVersion = 11, LastBerryUpdateSeconds002 = payload.LastBerryUpdateSeconds };
    }

    private static string Digest(GameSaveStateV11BerryTime payload) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(payload, GameSaveJson.Options)));
}
