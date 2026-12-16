using System.Text.Json;
using Emerald.Core;

namespace Emerald.Application;

internal sealed record GameSaveStateV8EasyChat(GameSaveStateV6Berries Campaign,
    PokedexSettings? PokedexPreferences, EasyChatProfile Profile);
internal sealed record GameSaveV8EasyChat(string Format, int SchemaVersion, string Compatibility,
    GameSaveStateV8EasyChat State, string IntegritySha256);

internal static class CampaignEasyChatSaveCodec
{
    internal const string Compatibility = "canonical-domain-v8-easy-chat-profile-v1";


    internal static LegacySaveParts Decode(byte[] bytes, JsonElement root)
    {
        var state = root.GetProperty("state");
        GameSaveJson.Shape(state, "campaign pokedexPreferences profile");
        CampaignBerrySaveCodec.ValidateShape(state.GetProperty("campaign"));
        GameSaveJson.Shape(state.GetProperty("profile"), "first second third fourth");
        if (state.GetProperty("pokedexPreferences") is var preferences && preferences.ValueKind != JsonValueKind.Null)
            GameSaveJson.Shape(preferences, "mode order");
        var envelope = JsonSerializer.Deserialize<GameSaveV8EasyChat>(bytes, GameSaveJson.Options);
        if (envelope?.State is not {} payload || envelope.IntegritySha256 != GameSaveJson.Digest(payload))
            throw new InvalidDataException("Missing or invalid V8 Easy Chat payload.");
        Validate(payload);
        var campaign = payload.Campaign;
        return new(campaign.Domain, campaign.PlayerIdentity, 8, Services: campaign.Services, Acquisition: campaign.Acquisition)
        {
            BagStacks = campaign.BagStacks,
            CampaignBerries = campaign.Campaign,
            PokedexPreferences = payload.PokedexPreferences,
            EasyChatProfile = payload.Profile
        };
    }

    private static void Validate(GameSaveStateV8EasyChat payload)
    {
        if (payload.Campaign is not { Services: not null } || payload.Profile is null)
            throw new InvalidDataException("Missing V8 campaign or profile owner.");
        CampaignBerrySaveCodec.Validate(payload.Campaign);
        payload.Profile.Validate();
        if (!payload.Campaign.Domain.World.Flags.Contains(EasyChatProfile.ProfileFlag, StringComparer.Ordinal))
            throw new InvalidDataException("A confirmed profile requires its source flag.");
        if (payload.PokedexPreferences is not {} preferences) return;
        ApplicationGameState.ValidatePokedexPreferences(preferences);
        if (payload.Campaign.Acquisition?.Pokedex is null)
            throw new InvalidDataException("Pokédex preferences require known discovery history.");
    }
}
