using System.Security.Cryptography;
using System.Text.Json;
using Emerald.Core;

namespace Emerald.Application;

/// <summary>Four source-packed word IDs committed by the profile editor.</summary>
public sealed record EasyChatProfile002(ushort First, ushort Second, ushort Third, ushort Fourth)
{
    internal ushort[] Words() => [First, Second, Third, Fourth];

    internal static EasyChatProfile002 FromPhrase(IReadOnlyList<ushort> words)
    {
        if (words.Count != 4) throw new InvalidDataException("Expected four Easy Chat profile slots.");
        var profile = new EasyChatProfile002(words[0], words[1], words[2], words[3]);
        profile.Validate();
        return profile;
    }

    internal void Validate()
    {
        var words = Words();
        if (words.All(id => id == SourceEasyChatCatalog002.EmptyWord) ||
            words.Any(id => id != SourceEasyChatCatalog002.EmptyWord && !SourceEasyChatCatalog002.Original.Words.ContainsKey(id)))
            throw new InvalidDataException("Invalid confirmed Easy Chat profile.");
    }
}

internal sealed record GameSaveStateV8EasyChat(GameSaveStateV6Berries Campaign,
    PokedexSettings002? PokedexPreferences, EasyChatProfile002 Profile);
internal sealed record GameSaveV8EasyChat(string Format, int SchemaVersion, string Compatibility,
    GameSaveStateV8EasyChat State, string IntegritySha256);

internal static class CampaignEasyChatSaveCodec002
{
    internal const string Compatibility = "canonical-domain-v8-easy-chat-profile-v1";
    internal const string ProfileFlag = "FLAG_SYS_CHAT_USED";

    internal static byte[] Encode(TraversalSession session)
    {
        var profile = session.GameState.CampaignServices005?.EasyChatProfile002
            ?? throw new InvalidDataException("V8 requires a confirmed Easy Chat profile.");
        var payload = new GameSaveStateV8EasyChat(CampaignBerrySaveCodec002.Capture(session),
            session.GameState.PokedexPreferences002, profile);
        Validate(payload);
        return JsonSerializer.SerializeToUtf8Bytes(new GameSaveV8EasyChat(GameSaveJson.Format, 8,
            Compatibility, payload, Digest(payload)), GameSaveJson.Options);
    }

    internal static DecodedGameSave001 Decode(byte[] bytes, JsonElement root)
    {
        var state = root.GetProperty("state");
        GameSaveJson.Shape(state, "campaign pokedexPreferences profile");
        CampaignBerrySaveCodec002.ValidateShape(state.GetProperty("campaign"));
        GameSaveJson.Shape(state.GetProperty("profile"), "first second third fourth");
        if (state.GetProperty("pokedexPreferences") is var preferences && preferences.ValueKind != JsonValueKind.Null)
            GameSaveJson.Shape(preferences, "mode order");
        var envelope = JsonSerializer.Deserialize<GameSaveV8EasyChat>(bytes, GameSaveJson.Options);
        if (envelope?.State is not {} payload || envelope.IntegritySha256 != Digest(payload))
            throw new InvalidDataException("Missing or invalid V8 Easy Chat payload.");
        Validate(payload);
        var campaign = payload.Campaign;
        return new(campaign.Domain, campaign.PlayerIdentity, 8, Services: campaign.Services, Acquisition: campaign.Acquisition)
        {
            BagStacks008 = campaign.BagStacks,
            CampaignBerries002 = campaign.Campaign,
            PokedexPreferences002 = payload.PokedexPreferences,
            EasyChatProfile002 = payload.Profile
        };
    }

    private static void Validate(GameSaveStateV8EasyChat payload)
    {
        if (payload.Campaign is not { Services: not null } || payload.Profile is null)
            throw new InvalidDataException("Missing V8 campaign or profile owner.");
        CampaignBerrySaveCodec002.Validate(payload.Campaign);
        payload.Profile.Validate();
        if (!payload.Campaign.Domain.World.Flags.Contains(ProfileFlag, StringComparer.Ordinal))
            throw new InvalidDataException("A confirmed profile requires its source flag.");
        if (payload.PokedexPreferences is not {} preferences) return;
        ApplicationGameState.ValidatePokedexPreferences002(preferences);
        if (payload.Campaign.Acquisition?.Pokedex is null)
            throw new InvalidDataException("Pokédex preferences require known discovery history.");
    }

    private static string Digest(GameSaveStateV8EasyChat state) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(state, GameSaveJson.Options)));
}
