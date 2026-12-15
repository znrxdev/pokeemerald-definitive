using System.Text.Json;
using Emerald.Core;

namespace Emerald.Application;

internal sealed record SavedMailLetter(ushort Item, ushort Species, string Author, uint AuthorTrainerId, ushort[] Words)
{
    internal WrittenMail ToLetter() => new((ItemId)Item, Species, Author, AuthorTrainerId, Words);
    internal static SavedMailLetter? FromLetter(WrittenMail? letter) => letter is null
        ? null : new((ushort)letter.Item, letter.Species, letter.Author, letter.AuthorTrainerId, letter.Words.ToArray());
}

internal sealed record SavedCampaignMail(SavedMailLetter?[] Party, SavedMailLetter?[] Mailbox);
internal sealed record GameSaveStateV9Mail(GameSaveStateV6Berries Campaign, PokedexSettings? PokedexPreferences,
    EasyChatProfile? Profile, SavedCampaignMail Mail);
internal sealed record GameSaveV9Mail(string Format, int SchemaVersion, string Compatibility,
    GameSaveStateV9Mail State, string IntegritySha256);

internal static class CampaignWrittenMailCodec
{
    internal const string Compatibility = "canonical-domain-v9-written-mail-v1";

    internal static bool HasLetters(TraversalSession session) =>
        session.Party.Slots.Any(member => member?.HeldMail002 is not null) ||
        session.GameState.CampaignServices?.Mailbox.Any(letter => letter is not null) == true;

    internal static byte[] Encode(TraversalSession session)
    {
        var owner = session.GameState.CampaignServices
            ?? throw new InvalidDataException("Written mail requires a campaign services owner.");
        var mail = new SavedCampaignMail(
            session.Party.Slots.Select(member => SavedMailLetter.FromLetter(member?.HeldMail002)).ToArray(),
            owner.Mailbox.Select(SavedMailLetter.FromLetter).ToArray());
        var payload = new GameSaveStateV9Mail(CampaignBerrySaveCodec.Capture(session),
            session.GameState.PokedexPreferences, owner.EasyChatProfile, mail);
        Validate(payload);
        return JsonSerializer.SerializeToUtf8Bytes(new GameSaveV9Mail(GameSaveJson.Format, 9, Compatibility,
            payload, GameSaveJson.Digest(payload)), GameSaveJson.Options);
    }

    internal static DecodedGameSave Decode(byte[] bytes, JsonElement root)
    {
        var state = root.GetProperty("state");
        GameSaveJson.Shape(state, "campaign pokedexPreferences profile mail");
        CampaignBerrySaveCodec.ValidateShape(state.GetProperty("campaign"));
        if (state.GetProperty("pokedexPreferences") is var preferences && preferences.ValueKind != JsonValueKind.Null)
            GameSaveJson.Shape(preferences, "mode order");
        if (state.GetProperty("profile") is var profile && profile.ValueKind != JsonValueKind.Null)
            GameSaveJson.Shape(profile, "first second third fourth");
        var mail = state.GetProperty("mail");
        GameSaveJson.Shape(mail, "party mailbox");
        ValidateRows(mail.GetProperty("party"), PartyState.MaxPartySize);
        ValidateRows(mail.GetProperty("mailbox"), CampaignServicesStateOwner.MailboxCapacity);
        var envelope = JsonSerializer.Deserialize<GameSaveV9Mail>(bytes, GameSaveJson.Options);
        if (envelope?.State is not { } payload || envelope.IntegritySha256 != GameSaveJson.Digest(payload))
            throw new InvalidDataException("Missing or invalid V9 written mail payload.");
        Validate(payload);
        var campaign = payload.Campaign;
        return new(campaign.Domain, campaign.PlayerIdentity, 9, Services: campaign.Services, Acquisition: campaign.Acquisition)
        {
            BagStacks = campaign.BagStacks,
            CampaignBerries = campaign.Campaign,
            PokedexPreferences = payload.PokedexPreferences,
            EasyChatProfile = payload.Profile,
            WrittenMail = payload.Mail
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
        CampaignBerrySaveCodec.Validate(payload.Campaign);
        if (payload.Profile is { } profile)
        {
            profile.Validate();
            if (!payload.Campaign.Domain.World.Flags.Contains(CampaignEasyChatSaveCodec.ProfileFlag, StringComparer.Ordinal))
                throw new InvalidDataException("A confirmed profile requires its source flag.");
        }
        if (payload.PokedexPreferences is { } preferences)
        {
            ApplicationGameState.ValidatePokedexPreferences(preferences);
            if (payload.Campaign.Acquisition?.Pokedex is null)
                throw new InvalidDataException("Pokédex preferences require known discovery history.");
        }
        var mail = payload.Mail;
        if (mail.Party is not { Length: PartyState.MaxPartySize } ||
            mail.Mailbox is not { Length: CampaignServicesStateOwner.MailboxCapacity } ||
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
}
