using System.Security.Cryptography;
using System.Text.Json;
using Emerald.Core;

namespace Emerald.Application;

internal sealed record SavedDailyState002(string Contract,uint DailySeed,byte WeatherCycle,DewfordTrendState002[] Trends)
{
    internal CampaignDailyState002 Restore()
    {
        if(Contract!=CampaignDailyState002.Contract)throw new InvalidDataException("Unknown daily-state provenance.");
        return CampaignDailyState002.Restore(DailySeed,WeatherCycle,Trends);
    }
    internal static SavedDailyState002 Capture(CampaignDailyState002 state)=>
        new(CampaignDailyState002.Contract,state.DailySeed,state.WeatherCycle,state.Trends.ToArray());
}
internal sealed record GameSaveStateV13Daily(JsonElement BaseSave,SavedDailyState002 Daily);
internal sealed record GameSaveV13Daily(string Format,int SchemaVersion,string Compatibility,
    GameSaveStateV13Daily State,string IntegritySha256);

internal static class CampaignDailyCodec002
{
    internal const string Compatibility="canonical-domain-v13-daily-rng-known-fields-v1";
    internal static byte[] Encode(byte[] baseSave,CampaignDailyState002 owner)
    {
        using var document=JsonDocument.Parse(baseSave);
        var payload=new GameSaveStateV13Daily(document.RootElement,SavedDailyState002.Capture(owner));
        return JsonSerializer.SerializeToUtf8Bytes(new GameSaveV13Daily(GameSaveJson.Format,13,Compatibility,payload,Digest(payload)),GameSaveJson.Options);
    }
    internal static DecodedGameSave001 Decode(byte[] bytes,JsonElement root)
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
        if(envelope?.State is not {Daily:not null} payload||envelope.IntegritySha256!=Digest(payload))
            throw new InvalidDataException("Missing or invalid V13 daily-state payload.");
        var owner=payload.Daily.Restore();
        var decoded=GameSaveIdentityCodec001.Decode(JsonSerializer.SerializeToUtf8Bytes(payload.BaseSave,GameSaveJson.Options));
        if(decoded.CampaignBerries002 is null)throw new InvalidDataException("Daily state requires the existing campaign clock.");
        return decoded with{SchemaVersion=13,DailyState002=owner};
    }
    private static string Digest(GameSaveStateV13Daily value)=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value,GameSaveJson.Options)));
}
