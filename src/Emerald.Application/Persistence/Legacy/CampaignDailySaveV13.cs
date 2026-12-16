using System.Text.Json;
using Emerald.Core;

namespace Emerald.Application;

internal sealed record GameSaveStateV13Daily(JsonElement BaseSave,SavedDailyState Daily);
internal sealed record GameSaveV13Daily(string Format,int SchemaVersion,string Compatibility,
    GameSaveStateV13Daily State,string IntegritySha256);

internal static class CampaignDailyCodec
{
    internal const string Compatibility="canonical-domain-v13-daily-rng-known-fields-v1";
    internal static LegacySaveParts Decode(byte[] bytes,JsonElement root)
    {
        var state=root.GetProperty("state");
        GameSaveJson.Shape(state,"baseSave daily");
        var baseSave=state.GetProperty("baseSave");
        GameSaveJson.Shape(baseSave,"format schemaVersion compatibility state integritySha256");
        if(baseSave.GetProperty("schemaVersion").GetInt32() is <6 or >12)
            throw new InvalidDataException("V13 requires one V6–V12 base; nested daily envelopes are invalid.");
        var daily=state.GetProperty("daily");
        GameSaveJson.Shape(daily,"contract dailySeed weatherCycle trends");
        foreach(var trend in daily.GetProperty("trends").EnumerateArray())
            GameSaveJson.Shape(trend,"trendiness maximum gaining randomValue firstWord secondWord");
        var envelope=JsonSerializer.Deserialize<GameSaveV13Daily>(bytes,GameSaveJson.Options);
        if(envelope?.State is not {Daily:not null} payload||envelope.IntegritySha256!=GameSaveJson.Digest(payload))
            throw new InvalidDataException("Missing or invalid V13 daily-state payload.");
        var owner=payload.Daily.Restore();
        var decoded=LegacySaveReader.Decode(JsonSerializer.SerializeToUtf8Bytes(payload.BaseSave,GameSaveJson.Options));
        if(decoded.CampaignBerries is null)throw new InvalidDataException("Daily state requires the existing campaign clock.");
        return decoded with{SchemaVersion=13,DailyState=owner};
    }
}
