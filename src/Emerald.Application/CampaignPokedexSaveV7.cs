using System.Security.Cryptography;
using System.Text.Json;

namespace Emerald.Application;

internal sealed record GameSaveStateV7Pokedex(GameSaveStateV6Berries Campaign,PokedexSettings002 PokedexPreferences);
internal sealed record GameSaveV7Pokedex(string Format,int SchemaVersion,string Compatibility,
    GameSaveStateV7Pokedex State,string IntegritySha256);

/// <summary>Explicit preferences envelope over the unchanged validated V6 campaign.
/// Does not infer missing legacy settings, history or nationalMagic.</summary>
internal static class CampaignPokedexSaveCodec002
{
    internal const string Compatibility="canonical-domain-v7-pokedex-preferences-v1";
    internal static byte[] Encode(TraversalSession session)
    {
        var preferences=session.GameState.PokedexPreferences002
            ??throw new InvalidDataException("V7 requires known Pokédex preferences.");
        var payload=new GameSaveStateV7Pokedex(CampaignBerrySaveCodec002.Capture(session),preferences);
        Validate(payload);
        return JsonSerializer.SerializeToUtf8Bytes(new GameSaveV7Pokedex(GameSaveJson.Format,7,
            Compatibility,payload,Digest(payload)),GameSaveJson.Options);
    }
    internal static DecodedGameSave001 Decode(byte[] bytes,JsonElement root)
    {
        var state=root.GetProperty("state");
        GameSaveJson.Shape(state,"campaign pokedexPreferences");
        CampaignBerrySaveCodec002.ValidateShape(state.GetProperty("campaign"));
        GameSaveJson.Shape(state.GetProperty("pokedexPreferences"),"mode order");
        var value=JsonSerializer.Deserialize<GameSaveV7Pokedex>(bytes,GameSaveJson.Options);
        if(value?.State is not {} payload || value.IntegritySha256!=Digest(payload))
            throw new InvalidDataException("Missing or invalid V7 Pokédex preferences payload.");
        Validate(payload);
        var campaign=payload.Campaign;
        return new(campaign.Domain,campaign.PlayerIdentity,7,Services:campaign.Services,Acquisition:campaign.Acquisition)
        {
            BagStacks008=campaign.BagStacks,CampaignBerries002=campaign.Campaign,
            PokedexPreferences002=payload.PokedexPreferences
        };
    }
    private static void Validate(GameSaveStateV7Pokedex payload)
    {
        if(payload?.Campaign is not {} campaign)throw new InvalidDataException("Missing V7 campaign.");
        CampaignBerrySaveCodec002.Validate(campaign);
        ApplicationGameState.ValidatePokedexPreferences002(payload.PokedexPreferences);
        if(campaign.Acquisition?.Pokedex is null)
            throw new InvalidDataException("V7 preferences require a known source Pokédex history owner.");
    }
    private static string Digest(GameSaveStateV7Pokedex state)
        =>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(state,GameSaveJson.Options)));
}
