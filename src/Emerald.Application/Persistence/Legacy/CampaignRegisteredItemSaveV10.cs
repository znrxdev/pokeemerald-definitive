using System.Text.Json;
using Emerald.Core;

namespace Emerald.Application;

internal sealed record GameSaveStateV10RegisteredItem(JsonElement BaseSave,ushort RegisteredItem);
internal sealed record GameSaveV10RegisteredItem(string Format,int SchemaVersion,string Compatibility,
    GameSaveStateV10RegisteredItem State,string IntegritySha256);

internal static class CampaignRegisteredItemCodec
{
    internal const string Compatibility="canonical-domain-v10-registered-key-item-v1";

    internal static LegacySaveParts Decode(byte[] bytes,JsonElement root)
    {
        var state=root.GetProperty("state");
        GameSaveJson.Shape(state,"baseSave registeredItem");
        ValidateBase(state.GetProperty("baseSave")); // Reject recursion before dispatching.
        var envelope=JsonSerializer.Deserialize<GameSaveV10RegisteredItem>(bytes,GameSaveJson.Options);
        if(envelope?.State is not {} payload || envelope.IntegritySha256!=GameSaveJson.Digest(payload))
            throw new InvalidDataException("Missing or invalid V10 registered item payload.");
        var item=(ItemId)payload.RegisteredItem;
        ApplicationGameState.ValidateRegisteredKeyItem(item);
        var decoded=LegacySaveReader.Decode(JsonSerializer.SerializeToUtf8Bytes(payload.BaseSave,GameSaveJson.Options));
        if(decoded.CampaignBerries is null)
            throw new InvalidDataException("V10 requires the existing campaign persistence owner.");
        return decoded with{SchemaVersion=10,RegisteredKeyItem=item};
    }

    private static void ValidateBase(JsonElement value)
    {
        GameSaveJson.Shape(value,"format schemaVersion compatibility state integritySha256");
        if(value.GetProperty("schemaVersion").GetInt32() is <6 or >9)
            throw new InvalidDataException("V10 requires one V6–V9 base; nested registration is invalid.");
    }
}
