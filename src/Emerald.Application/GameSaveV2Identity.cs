using System.Security.Cryptography;
using System.Text.Json;

namespace Emerald.Application;

/// <summary>V2 adds only session player identity. The domain payload is the existing validated V1 state.</summary>
public sealed record GameSaveStateV2Identity(GameSaveStateV1 Domain, PlayerTrainerIdentity001 PlayerIdentity);
public sealed record GameSaveV2Identity(string Format, int SchemaVersion, string Compatibility,
    GameSaveStateV2Identity State, string IntegritySha256);

internal sealed record DecodedGameSave001(GameSaveStateV1 Domain, PlayerTrainerIdentity001? PlayerIdentity, int SchemaVersion,CampaignStateV1? Campaign=null);

internal static class GameSaveIdentityCodec001
{
    internal const string V2Compatibility = "canonical-domain-v2-player-identity-v1";

    internal static byte[] Encode(TraversalSession session)
    {
        var domain = session.CaptureGameSave();
        if(session.IsCampaign)return CampaignSaveCodec.Encode(session,domain);
        if (session.GameState.PlayerIdentity is not { } identity) return GameSaveJson.Encode(domain);
        var payload = new GameSaveStateV2Identity(domain, identity);
        string digest = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(payload, GameSaveJson.Options)));
        return JsonSerializer.SerializeToUtf8Bytes(new GameSaveV2Identity(GameSaveJson.Format, 2, V2Compatibility, payload, digest), GameSaveJson.Options);
    }

    internal static DecodedGameSave001 Decode(byte[] bytes)
    {
        if (bytes.Length > GameSaveJson.MaximumBytes) throw new InvalidDataException("Save exceeds the supported size limit.");
        using var document = JsonDocument.Parse(bytes, new() { MaxDepth = 32 });
        var root = document.RootElement;
        GameSaveJson.RejectDuplicates(root);
        GameSaveJson.Shape(root, "format schemaVersion compatibility state integritySha256");
        int schema = root.GetProperty("schemaVersion").GetInt32();
        if (schema == 1) return new(GameSaveJson.Decode(bytes), null, 1);
        if(schema==2&&root.GetProperty("format").GetString()==GameSaveJson.Format&&root.GetProperty("compatibility").GetString()==CampaignSaveCodec.Compatibility)return CampaignSaveCodec.Decode(bytes,root);
        if (schema != 2 || root.GetProperty("format").GetString() != GameSaveJson.Format
            || root.GetProperty("compatibility").GetString() != V2Compatibility)
            throw new InvalidDataException("Unsupported GameSave schema version or identity compatibility contract.");
        var state = root.GetProperty("state");
        GameSaveJson.Shape(state, "domain playerIdentity");
        GameSaveJson.Shape(state.GetProperty("playerIdentity"), "originalTrainerId");
        GameSaveJson.ValidateShape(state.GetProperty("domain"));
        var value = JsonSerializer.Deserialize<GameSaveV2Identity>(bytes, GameSaveJson.Options)
            ?? throw new InvalidDataException("Missing V2 identity save.");
        if (value.State.PlayerIdentity is null) throw new InvalidDataException("V2 requires a player identity; absence belongs to V1.");
        string digest = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value.State, GameSaveJson.Options)));
        if (!string.Equals(value.IntegritySha256, digest, StringComparison.Ordinal)) throw new InvalidDataException("GameSave V2 integrity mismatch.");
        return new(value.State.Domain, value.State.PlayerIdentity, 2);
    }
}
