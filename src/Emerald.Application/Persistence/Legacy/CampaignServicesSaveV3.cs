using System.Text.Json;
using System.Text.Json.Serialization;
using Emerald.Core;

namespace Emerald.Application;

internal sealed record GameSaveStateV3Campaign(SavedDomain Domain, PlayerTrainerIdentity PlayerIdentity,
    CampaignStateV1 Campaign, CampaignServicesState Services);

internal sealed record GameSaveV3Campaign(string Format, int SchemaVersion, string Compatibility,
    GameSaveStateV3Campaign State, string IntegritySha256);

internal static class CampaignServicesSaveCodec
{
    internal const string Compatibility = "canonical-domain-v3-campaign-services-v1";
    internal const string WaldaCompatibility = "canonical-domain-v3-campaign-services-v2-walda";

    internal static LegacySaveParts Decode(byte[] bytes, JsonElement root)
    {
        var state = root.GetProperty("state");
        GameSaveJson.Shape(state, "domain playerIdentity campaign services");
        GameSaveJson.Shape(state.GetProperty("playerIdentity"), "originalTrainerId");
        GameSaveJson.ValidateShape(state.GetProperty("domain"));
        CampaignSaveCodec.ValidateCampaignShape(state.GetProperty("campaign"));

        bool walda = root.GetProperty("compatibility").GetString() == WaldaCompatibility;
        ValidateServicesShape(state.GetProperty("services"), walda);

        var value = JsonSerializer.Deserialize<GameSaveV3Campaign>(bytes, GameSaveJson.Options);
        if (value?.State is not { PlayerIdentity: not null, Campaign: not null, Services: not null } payload ||
            !string.Equals(value.IntegritySha256, GameSaveJson.Digest(payload), StringComparison.Ordinal))
            throw new InvalidDataException("Missing or invalid campaign services payload.");
        GameSaveValidation.ValidateWalda(payload.Services, payload.PlayerIdentity);
        CampaignSaveCodec.Validate(payload.Campaign, payload.Domain);
        return new(payload.Domain, payload.PlayerIdentity, 3, payload.Campaign, payload.Services);
    }

    internal static void ValidateServicesShape(JsonElement services, bool walda)
    {
        const string serviceKeys = "partyOrigins bagOrder currentBox boxNames wallpapers boxPokemon";
        GameSaveJson.Shape(services, walda ? serviceKeys + " walda" : serviceKeys);
        if (walda) GameSaveJson.Shape(services.GetProperty("walda"), "phrase unlocked pattern icon background foreground");
        foreach (var origin in services.GetProperty("partyOrigins").EnumerateArray())
            ValidateOriginShape(origin);
        foreach (var entry in services.GetProperty("boxPokemon").EnumerateArray())
        {
            GameSaveJson.Shape(entry, "box position pokemon originalTrainerId origin");
            GameSaveJson.ValidatePokemonShape(entry.GetProperty("pokemon"));
            ValidateOriginShape(entry.GetProperty("origin"));
        }

    }

    private static void ValidateOriginShape(JsonElement origin)
    {
        if (origin.ValueKind == JsonValueKind.Null) return;
        GameSaveJson.Shape(origin, "trainerName trainerGender metLevel metLocationId metGameVersion ballId friendship markings ribbonCount isEgg shinyModifier");
    }
}
