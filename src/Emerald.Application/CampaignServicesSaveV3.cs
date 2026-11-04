using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Emerald.Core;

namespace Emerald.Application;

public sealed record SavedBoxPokemon005(int Box, int Position, SavedPokemonV1 Pokemon,
    uint? OriginalTrainerId, PokemonOrigin005? Origin);

public sealed record CampaignServicesState005(PokemonOrigin005?[] PartyOrigins, ushort[] BagOrder,
    int CurrentBox, string[] BoxNames, byte[] Wallpapers, SavedBoxPokemon005[] BoxPokemon)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public WaldaWallpaper005? Walda { get; init; }
}

internal sealed record GameSaveStateV3Campaign(GameSaveStateV1 Domain, PlayerTrainerIdentity001 PlayerIdentity,
    CampaignStateV1 Campaign, CampaignServicesState005 Services);

internal sealed record GameSaveV3Campaign(string Format, int SchemaVersion, string Compatibility,
    GameSaveStateV3Campaign State, string IntegritySha256);

internal static class CampaignServicesSaveCodec
{
    internal const string Compatibility = "canonical-domain-v3-campaign-services-v1";
    internal const string WaldaCompatibility = "canonical-domain-v3-campaign-services-v2-walda";

    internal static byte[] Encode(TraversalSession session, GameSaveStateV1 domain)
    {
        var payload = new GameSaveStateV3Campaign(domain,
            session.GameState.PlayerIdentity ?? throw new InvalidDataException("Campaign requires OTID."),
            session.CaptureCampaignState() ?? throw new InvalidDataException("Missing campaign state."),
            session.CaptureCampaignServices005());
        return JsonSerializer.SerializeToUtf8Bytes(
            new GameSaveV3Campaign(GameSaveJson.Format, 3,
                payload.Services.Walda is null ? Compatibility : WaldaCompatibility, payload, Digest(payload)),
            GameSaveJson.Options);
    }

    internal static DecodedGameSave001 Decode(byte[] bytes, JsonElement root)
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
            !string.Equals(value.IntegritySha256, Digest(payload), StringComparison.Ordinal))
            throw new InvalidDataException("Missing or invalid campaign services payload.");
        ValidateWalda(payload.Services, payload.PlayerIdentity);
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

    internal static void ValidateWalda(CampaignServicesState005 services, PlayerTrainerIdentity001 identity)
    {
        if (services.Walda is { } wallpaper && (!wallpaper.IsValid ||
            wallpaper.Unlocked && wallpaper.TryPhrase((ushort)identity.OriginalTrainerId) != wallpaper))
            throw new InvalidDataException("Invalid Walda wallpaper state.");
    }

    private static void ValidateOriginShape(JsonElement origin)
    {
        if (origin.ValueKind == JsonValueKind.Null) return;
        GameSaveJson.Shape(origin, "trainerName trainerGender metLevel metLocationId metGameVersion ballId friendship markings ribbonCount isEgg shinyModifier");
    }

    private static string Digest(GameSaveStateV3Campaign payload) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(payload, GameSaveJson.Options)));
}

public sealed partial class TraversalSession
{
    internal CampaignServicesState005 CaptureCampaignServices005()
    {
        var services = GameState.CampaignServices005 ?? throw new InvalidDataException("Campaign services unavailable.");
        var box = services.Storage.Snapshot();
        return new CampaignServicesState005(Party.Slots.Select(p => p?.Origin005).ToArray(),
            GameState.Inventory.Snapshot().Keys.Select(id => (ushort)id).ToArray(),
            box.CurrentBox, services.BoxNames.ToArray(), services.Wallpapers.ToArray(),
            box.Members.Select(p => new SavedBoxPokemon005(p.Slot.Box, p.Slot.Position,
                ToSaved(p.Member)!, p.Member.OriginalTrainerId, p.Member.Origin005)).ToArray())
        { Walda = services.Walda == WaldaWallpaper005.Initial ? null : services.Walda };
    }

    private void RestoreCampaignServices005(CampaignServicesState005 saved)
    {
        if (saved.PartyOrigins is not { Length: PartyState.MaxPartySize } || saved.BoxPokemon is null ||
            saved.BoxPokemon.Length > SourceStorageRules067.BoxCount * SourceStorageRules067.BoxSize)
            throw new InvalidDataException("Invalid campaign services slot counts.");

        var identities = Party.Slots.OfType<PartyPokemon>().Select(p => p.Personality).ToHashSet();
        var stored = new List<StoredPokemon067>(saved.BoxPokemon.Length);
        foreach (var box in saved.BoxPokemon)
        {
            if (box?.Pokemon is null || !identities.Add(box.Pokemon.Personality))
                throw new InvalidDataException("Missing or duplicate stored Pokémon identity.");
            GameSaveValidation.ValidatePokemon(box.Pokemon);
            var member = FromSaved(box.Pokemon)! with { OriginalTrainerId = box.OriginalTrainerId, Origin005 = box.Origin };
            stored.Add(new(new(box.Box, box.Position), member.Validate()));
        }

        var storage = PokemonStorageState067.FromCheckpoint105(new(saved.CurrentBox, stored));
        var services = new CampaignServicesStateOwner005(Party, storage, saved.BoxNames, saved.Wallpapers)
        { Walda = saved.Walda ?? WaldaWallpaper005.Initial };
        for (int i = 0; i < PartyState.MaxPartySize; i++)
        {
            if (saved.PartyOrigins[i] is not { } origin) continue;
            if (Party.Slots[i] is null) throw new InvalidDataException("Origin assigned to an empty party slot.");
            Party.UpdateSlot(i, member => member with { Origin005 = origin });
        }
        GameState.CampaignServices005 = services;
    }
}
