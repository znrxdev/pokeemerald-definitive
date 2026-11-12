using System.Security.Cryptography;
using System.Text.Json;
using Emerald.Core;

namespace Emerald.Application;

internal sealed record SavedMailLetter002(ushort Item, ushort Species, string Author, uint AuthorTrainerId, ushort[] Words)
{
    internal WrittenMail002 ToLetter() => new((ItemId)Item, Species, Author, AuthorTrainerId, Words);
    internal static SavedMailLetter002? FromLetter(WrittenMail002? letter) => letter is null
        ? null : new((ushort)letter.Item, letter.Species, letter.Author, letter.AuthorTrainerId, letter.Words.ToArray());
}

internal sealed record SavedCampaignMail002(SavedMailLetter002?[] Party, SavedMailLetter002?[] Mailbox);
internal sealed record GameSaveStateV9Mail(GameSaveStateV6Berries Campaign, PokedexSettings002? PokedexPreferences,
    EasyChatProfile002? Profile, SavedCampaignMail002 Mail);
internal sealed record GameSaveV9Mail(string Format, int SchemaVersion, string Compatibility,
    GameSaveStateV9Mail State, string IntegritySha256);

internal static class CampaignWrittenMailCodec002
{
    internal const string Compatibility = "canonical-domain-v9-written-mail-v1";

    internal static bool HasLetters(TraversalSession session) =>
        session.Party.Slots.Any(member => member?.HeldMail002 is not null) ||
        session.GameState.CampaignServices005?.Mailbox002.Any(letter => letter is not null) == true;

    internal static byte[] Encode(TraversalSession session)
    {
        var owner = session.GameState.CampaignServices005
            ?? throw new InvalidDataException("Written mail requires a campaign services owner.");
        var mail = new SavedCampaignMail002(
            session.Party.Slots.Select(member => SavedMailLetter002.FromLetter(member?.HeldMail002)).ToArray(),
            owner.Mailbox002.Select(SavedMailLetter002.FromLetter).ToArray());
        var payload = new GameSaveStateV9Mail(CampaignBerrySaveCodec002.Capture(session),
            session.GameState.PokedexPreferences002, owner.EasyChatProfile002, mail);
        Validate(payload);
        return JsonSerializer.SerializeToUtf8Bytes(new GameSaveV9Mail(GameSaveJson.Format, 9, Compatibility,
            payload, Digest(payload)), GameSaveJson.Options);
    }

    internal static DecodedGameSave001 Decode(byte[] bytes, JsonElement root)
    {
        var state = root.GetProperty("state");
        GameSaveJson.Shape(state, "campaign pokedexPreferences profile mail");
        CampaignBerrySaveCodec002.ValidateShape(state.GetProperty("campaign"));
        if (state.GetProperty("pokedexPreferences") is var preferences && preferences.ValueKind != JsonValueKind.Null)
            GameSaveJson.Shape(preferences, "mode order");
        if (state.GetProperty("profile") is var profile && profile.ValueKind != JsonValueKind.Null)
            GameSaveJson.Shape(profile, "first second third fourth");
        var mail = state.GetProperty("mail");
        GameSaveJson.Shape(mail, "party mailbox");
        ValidateRows(mail.GetProperty("party"), PartyState.MaxPartySize);
        ValidateRows(mail.GetProperty("mailbox"), CampaignServicesStateOwner005.MailboxCapacity002);
        var envelope = JsonSerializer.Deserialize<GameSaveV9Mail>(bytes, GameSaveJson.Options);
        if (envelope?.State is not { } payload || envelope.IntegritySha256 != Digest(payload))
            throw new InvalidDataException("Missing or invalid V9 written mail payload.");
        Validate(payload);
        var campaign = payload.Campaign;
        return new(campaign.Domain, campaign.PlayerIdentity, 9, Services: campaign.Services, Acquisition: campaign.Acquisition)
        {
            BagStacks008 = campaign.BagStacks,
            CampaignBerries002 = campaign.Campaign,
            PokedexPreferences002 = payload.PokedexPreferences,
            EasyChatProfile002 = payload.Profile,
            WrittenMail002 = payload.Mail
        };
    }

    private static void ValidateRows(JsonElement rows, int count)
    {
        if (rows.ValueKind != JsonValueKind.Array || rows.GetArrayLength() != count)
            throw new InvalidDataException("Invalid written mail slot count.");
        foreach (var row in rows.EnumerateArray())
            if (row.ValueKind != JsonValueKind.Null)
                GameSaveJson.Shape(row, "item species author authorTrainerId words");
    }

    private static void Validate(GameSaveStateV9Mail payload)
    {
        if (payload.Campaign is not { Services: not null } || payload.Mail is null)
            throw new InvalidDataException("Missing V9 campaign or written mail owner.");
        CampaignBerrySaveCodec002.Validate(payload.Campaign);
        if (payload.Profile is { } profile)
        {
            profile.Validate();
            if (!payload.Campaign.Domain.World.Flags.Contains(CampaignEasyChatSaveCodec002.ProfileFlag, StringComparer.Ordinal))
                throw new InvalidDataException("A confirmed profile requires its source flag.");
        }
        if (payload.PokedexPreferences is { } preferences)
        {
            ApplicationGameState.ValidatePokedexPreferences002(preferences);
            if (payload.Campaign.Acquisition?.Pokedex is null)
                throw new InvalidDataException("Pokédex preferences require known discovery history.");
        }
        var mail = payload.Mail;
        if (mail.Party is not { Length: PartyState.MaxPartySize } ||
            mail.Mailbox is not { Length: CampaignServicesStateOwner005.MailboxCapacity002 } ||
            payload.Campaign.Domain.Party is not { Length: PartyState.MaxPartySize } ||
            payload.Campaign.Services.PartyOrigins is not { Length: PartyState.MaxPartySize } ||
            mail.Party.Concat(mail.Mailbox).All(letter => letter is null))
            throw new InvalidDataException("V9 requires a letter and valid party and mailbox slots.");
        for (int i = 0; i < mail.Party.Length; i++)
        {
            if (mail.Party[i] is not { } saved) continue;
            var letter = saved.ToLetter();
            if (payload.Campaign.Domain.Party[i]?.HeldItem != (ushort)letter.Item ||
                payload.Campaign.Services.PartyOrigins[i]?.IsEgg == true)
                throw new InvalidDataException("A V9 letter must match the equipped item of an occupied party slot.");
        }
        foreach (var saved in mail.Mailbox)
            _ = saved?.ToLetter();
    }

    private static string Digest(GameSaveStateV9Mail state) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(state, GameSaveJson.Options)));
}
