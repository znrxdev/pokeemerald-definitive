using Emerald.Core;
using System.Text.Json;

namespace Emerald.Application.Tests;

/// <summary>Reproduce contratos de 1d18f83ce para ensayar variantes y corrupciones históricas.</summary>
internal static class HistoricalSaveFixtures
{
    internal static GameSaveState ReadExpected(byte[] bytes, int expected)
    {
        var state = GameSaveSerializer.Decode(bytes, out int version);
        if (version != expected)
            throw new InvalidDataException($"Expected schema {expected}, found {version}.");
        return state;
    }

    internal static int Schema(byte[] bytes)
    {
        GameSaveSerializer.Decode(bytes, out int version);
        return version;
    }

    internal static TraversalSession CreateGameSaveCandidate(this TraversalSession session,
        SavedDomain state, PlayerTrainerIdentity? identity = null, OpeningCampaign? campaign = null,
        CampaignServicesState? services = null, CampaignAcquisitionCheckpoint? acquisition = null,
        InventoryStack[]? stacks = null, CampaignTimeline? campaignBerries = null, bool advanceBerryTime = true,
        PokedexSettings? pokedexPreferences = null, EasyChatProfile? easyChatProfile = null,
        SavedCampaignMail? writtenMail = null, ItemId? registeredKeyItem = null,
        long? lastBerryUpdateSeconds = null, QuestionnaireAnswer? questionnaire = null,
        CampaignDailyState? dailyState = null, TelevisionState? television = null)
    {
        CampaignSaveData? progress = null;
        if (campaign is not null || campaignBerries is not null)
            progress = new(campaignBerries, services, acquisition, pokedexPreferences, easyChatProfile,
                writtenMail, registeredKeyItem, lastBerryUpdateSeconds, questionnaire,
                dailyState is null ? null : SavedDailyState.Capture(dailyState),
                television is null ? null : new(TelevisionState.Contract, television.Shows.ToArray()))
            { Opening = campaign };
        return session.CreateGameSaveCandidate(new GameSaveState(state, identity, stacks, progress, null, null, null), advanceBerryTime);
    }

    private static byte[] Envelope<T>(int schemaVersion, string compatibility, T state) =>
        JsonSerializer.SerializeToUtf8Bytes(new
        {
            format = GameSaveJson.Format,
            schemaVersion,
            compatibility,
            state,
            integritySha256 = GameSaveJson.Digest(state)
        }, GameSaveJson.Options);

    internal static byte[] EncodeDomain(SavedDomain state) =>
        Envelope(1, GameSaveMigration.Domain, state);

    internal static byte[] EncodeIdentity(SavedDomain state, PlayerTrainerIdentity identity) =>
        Envelope(2, GameSaveMigration.Identity, new FixtureIdentity(state, identity));

    private static PlayerTrainerIdentity Identity(TraversalSession session) =>
        session.GameState.PlayerIdentity ?? throw new InvalidDataException("Campaign requires OTID.");

    private static OpeningCampaign Campaign(TraversalSession session) =>
        session.CaptureCampaignState() ?? throw new InvalidDataException("Campaign unavailable.");

    internal static byte[] EncodeOpening(TraversalSession session, SavedDomain domain) =>
        Envelope(2, GameSaveMigration.Opening, new FixtureCampaign(domain, Identity(session), Campaign(session)));

    internal static byte[] EncodeServices(TraversalSession session, SavedDomain domain)
    {
        var payload = new FixtureServices(domain, Identity(session), Campaign(session),
            session.CaptureCampaignServices());
        return Envelope(3, payload.Services.Walda is null
            ? GameSaveMigration.Services : GameSaveMigration.Wallpaper, payload);
    }

    internal static byte[] EncodeAcquisition(TraversalSession session) =>
        Envelope(4, GameSaveMigration.Acquisition, new FixtureAcquisition(
            session.CaptureGameSave(), Identity(session), Campaign(session), session.CaptureCampaignServices(),
            session.GameState.CampaignServices!.Acquisition!.Capture()));

    internal static byte[] EncodeStacks(TraversalSession session)
    {
        if (!session.GameState.Inventory.UsesSourcePockets || session.GameState.CampaignServices is not { } owner)
            throw new InvalidDataException("Physical BAG persistence requires campaign services and source pockets.");
        return Envelope(5, GameSaveMigration.Stacks, new FixtureBag(
            session.CaptureGameSave(), Identity(session), Campaign(session), session.CaptureCampaignServices(),
            owner.Acquisition?.Capture(), session.GameState.Inventory.StackSnapshot().ToArray()));
    }

    internal static GameSaveMigration.TimedCampaign CaptureBerries(TraversalSession session)
    {
        if (session.SaveBlockedReason is { } reason) throw new InvalidOperationException(reason);
        var clock = session.Events?.ClockState ?? throw new InvalidDataException("Campaign clock absent.");
        var sampled = clock.Capture();
        session.ProcessBerryTime(sampled);
        var campaign = session.CaptureCampaignTimeline(sampled with { LastBerryUpdateMinute = clock.LastBerryUpdateMinute });
        var payload = new GameSaveMigration.TimedCampaign(session.CaptureGameSave(), Identity(session), campaign,
            session.GameState.CampaignServices is { } services ? session.CaptureCampaignServices() with { Walda = services.Walda } : null,
            session.GameState.CampaignServices?.Acquisition?.Capture(),
            session.GameState.Inventory.UsesSourcePockets ? session.GameState.Inventory.StackSnapshot().ToArray() : null);
        GameSaveMigration.ValidateTimeline(payload);
        return payload;
    }

    internal static byte[] EncodeTimeline(TraversalSession session) =>
        Envelope(6, GameSaveMigration.Berries, CaptureBerries(session));

    internal static byte[] EncodePokedex(TraversalSession session) =>
        Envelope(7, GameSaveMigration.Pokedex, new FixturePokedex(CaptureBerries(session),
            session.GameState.PokedexPreferences ?? throw new InvalidDataException("V7 requires known Pokédex preferences.")));

    internal static byte[] EncodeProfile(TraversalSession session) =>
        Envelope(8, GameSaveMigration.Phrases, new FixtureEasyChat(CaptureBerries(session),
            session.GameState.PokedexPreferences, session.GameState.CampaignServices?.EasyChatProfile
                ?? throw new InvalidDataException("V8 requires a confirmed Easy Chat profile.")));

    internal static bool HasLetters(TraversalSession session) =>
        session.Party.Slots.Any(member => member?.HeldMail002 is not null) ||
        session.GameState.CampaignServices?.Mailbox.Any(letter => letter is not null) == true;

    internal static byte[] EncodeMail(TraversalSession session)
    {
        var owner = session.GameState.CampaignServices
            ?? throw new InvalidDataException("Written mail requires a campaign services owner.");
        var mail = new SavedCampaignMail(
            session.Party.Slots.Select(member => SavedMailLetter.FromLetter(member?.HeldMail002)).ToArray(),
            owner.Mailbox.Select(SavedMailLetter.FromLetter).ToArray());
        return Envelope(9, GameSaveMigration.Mail, new FixtureMail(
            CaptureBerries(session), session.GameState.PokedexPreferences, owner.EasyChatProfile, mail));
    }

    private static JsonElement Payload(byte[] bytes) =>
        JsonSerializer.Deserialize<JsonElement>(bytes, GameSaveJson.Options);

    internal static byte[] EncodeRegistration(TraversalSession session)
    {
        var item = session.GameState.RegisteredKeyItem
            ?? throw new InvalidDataException("V10 cannot infer a historical registered item.");
        ApplicationGameState.ValidateRegisteredKeyItem(item);
        return Envelope(10, GameSaveMigration.Registration,
            new FixtureRegisteredItem(Payload(EncodeWithoutRegistration(session)), (ushort)item));
    }

    internal static byte[] EncodeBerryCursor(byte[] baseSave, long seconds) =>
        Envelope(11, GameSaveMigration.BerryCursor, new FixtureBerryTime(Payload(baseSave), seconds));

    internal static byte[] EncodeQuestionnaire(byte[] baseSave, QuestionnaireAnswer answer) =>
        Envelope(12, GameSaveMigration.Questionnaire, new FixtureQuestionnaire(Payload(baseSave), answer));

    internal static byte[] EncodeDaily(byte[] baseSave, CampaignDailyState owner) =>
        Envelope(13, GameSaveMigration.Daily, new FixtureDaily(Payload(baseSave), SavedDailyState.Capture(owner)));

    internal static byte[] EncodeTelevision(byte[] baseSave, TelevisionState owner) =>
        Envelope(14, GameSaveMigration.Television, new FixtureTv(Payload(baseSave),
            new(TelevisionState.Contract, owner.Shows.ToArray())));

    internal static byte[] EncodeAbilitySlots(byte[] baseSave, TraversalSession session)
    {
        var root = Payload(baseSave);
        GameSaveMigration.ValidateBase(root, 1, 15);
        var decoded = GameSaveSerializer.Decode(baseSave);
        var rows = SavedAbilitySlots.Capture(session).ToArray();
        var saved = GameSaveMigration.ValidateRows(decoded, rows);
        foreach (var member in session.GameState.CaptureOwnedMembers().Where(member => member.AbilitySlot105.HasValue))
            if (saved[member.Personality].Species != member.Pokemon.Species ||
                saved[member.Personality].AbilityId != member.Pokemon.AbilityId)
                throw new InvalidDataException("The base save and explicit ability slots describe different Pokémon.");
        return CheckedSize(Envelope(15, GameSaveMigration.AbilitySlots, new FixtureEvolution(root, rows)));
    }

    internal static byte[] EncodeAbilityKnowledge(byte[] baseSave, TraversalSession session)
    {
        var root = Payload(baseSave);
        GameSaveMigration.ValidateBase(root, 1, 16);
        var decoded = GameSaveSerializer.Decode(baseSave);
        var rows = SavedAbilityMasks.Capture(session).ToArray();
        var members = GameSaveMigration.SavedOwnedMembers(decoded);
        SavedAbilityMasks.ValidateRows(rows, members);
        foreach (var member in session.GameState.CaptureOwnedMembers().Where(member => member.AbilitySlotMask107.HasValue))
        {
            var saved = members[member.Personality];
            if (saved.Pokemon.Species != member.Pokemon.Species || saved.Pokemon.AbilityId != member.Pokemon.AbilityId ||
                saved.AbilitySlot105 != member.AbilitySlot105)
                throw new InvalidDataException("The base save and ability knowledge describe different current identities.");
        }
        return CheckedSize(Envelope(16, GameSaveMigration.AbilityKnowledge,
            new FixtureAbilityKnowledge(root, rows)));
    }

    private static byte[] CheckedSize(byte[] bytes) => bytes.Length <= GameSaveJson.MaximumBytes
        ? bytes : throw new InvalidDataException("Save exceeds the supported size limit.");

    internal static byte[] EncodeFollower(byte[] baseSave, uint personality) =>
        Envelope(17, "canonical-domain-v17-follower-v1", new { BaseSave = Payload(baseSave), FollowerPersonality = personality });

    internal static byte[] EncodeHistorical(TraversalSession session)
    {
        // Apply optional envelopes in schema order. Capture the base before reading the
        // berry clock, because the base capture settles growth using a single time sample.
        var state = session.GameState;
        if (state.RegisteredKeyItem is not null && !session.IsCampaign)
            throw new NotSupportedException("Registered Key Items require a campaign save.");
        byte[] baseSave = state.RegisteredKeyItem is null
            ? EncodeWithoutRegistration(session) : EncodeRegistration(session);
        if (session.IsCampaign && session.Events?.ClockState.LastBerryUpdateSeconds is { } seconds)
            baseSave = EncodeBerryCursor(baseSave, seconds);
        if (state.CampaignServices?.Questionnaire is { } answer)
        {
            if (!session.IsCampaign) throw new NotSupportedException("Questionnaire answers require a campaign save.");
            baseSave = EncodeQuestionnaire(baseSave, answer);
        }
        if (state.DailyState is { } daily)
        {
            if (!session.IsCampaign) throw new NotSupportedException("Daily state requires a campaign save.");
            baseSave = EncodeDaily(baseSave, daily);
        }
        if (state.Television is { } television)
            baseSave = EncodeTelevision(baseSave, television);

        var owned = state.CaptureOwnedMembers();
        if (owned.Any(member => member.AbilitySlot105.HasValue))
            baseSave = EncodeAbilitySlots(baseSave, session);
        if (owned.Any(member => member.AbilitySlotMask107.HasValue))
            baseSave = EncodeAbilityKnowledge(baseSave, session);
        return session.FollowerPersonality is { } follower
            ? EncodeFollower(baseSave, follower) : baseSave;
    }

    private static byte[] EncodeWithoutRegistration(TraversalSession session)
    {
        if (HasLetters(session))
            return EncodeMail(session);
        if (session.IsCampaign && session.GameState.CampaignServices?.EasyChatProfile is not null)
            return EncodeProfile(session);
        if (session.IsCampaign) return session.GameState.PokedexPreferences is null
            ? EncodeTimeline(session) : EncodePokedex(session);
        if (session.GameState.Inventory.RequiresStackSave)
            return EncodeStacks(session);
        if (session.GameState.CampaignServices?.Acquisition is not null)
            return EncodeAcquisition(session);
        var domain = session.CaptureGameSave();
        if (session.GameState.CampaignServices is not null)
            return EncodeServices(session, domain);
        if (session.GameState.PlayerIdentity is not { } identity) return EncodeDomain(domain);
        return EncodeIdentity(domain, identity);
    }
}

// Contratos independientes para fabricar documentos de prueba y recalcular sus huellas.
internal sealed record FixtureAbilityKnowledge(JsonElement BaseSave,
    [property: System.Text.Json.Serialization.JsonPropertyName("abilityKnowledge107")] SavedAbilityKnowledge[] AbilityKnowledge);
internal sealed record FixtureAcquisition(SavedDomain Domain, PlayerTrainerIdentity PlayerIdentity,
    OpeningCampaign Campaign, CampaignServicesState Services, CampaignAcquisitionCheckpoint Acquisition);
internal sealed record FixtureBag(SavedDomain Domain, PlayerTrainerIdentity PlayerIdentity,
    OpeningCampaign Campaign, CampaignServicesState Services, CampaignAcquisitionCheckpoint? Acquisition,
    InventoryStack[] BagStacks);
internal sealed record FixtureBerryTime(JsonElement BaseSave, long LastBerryUpdateSeconds);
internal sealed record FixtureDaily(JsonElement BaseSave,SavedDailyState Daily);
internal sealed record FixtureEasyChat(GameSaveMigration.TimedCampaign Campaign,
    PokedexSettings? PokedexPreferences, EasyChatProfile Profile);
internal sealed record FixtureEvolution(JsonElement BaseSave,
    [property: System.Text.Json.Serialization.JsonPropertyName("abilitySlots105")] SavedAbilitySlot[] AbilitySlots);
internal sealed record FixturePokedex(GameSaveMigration.TimedCampaign Campaign,PokedexSettings PokedexPreferences);
internal sealed record FixtureQuestionnaire(JsonElement BaseSave, QuestionnaireAnswer Questionnaire);
internal sealed record FixtureRegisteredItem(JsonElement BaseSave,ushort RegisteredItem);
internal sealed record FixtureCampaign(SavedDomain Domain,PlayerTrainerIdentity PlayerIdentity,OpeningCampaign Campaign);
internal sealed record FixtureServices(SavedDomain Domain, PlayerTrainerIdentity PlayerIdentity,
    OpeningCampaign Campaign, CampaignServicesState Services);
internal sealed record FixtureTv(JsonElement BaseSave,SavedTelevision Television);
internal sealed record FixtureMail(GameSaveMigration.TimedCampaign Campaign, PokedexSettings? PokedexPreferences,
    EasyChatProfile? Profile, SavedCampaignMail Mail);
internal sealed record FixtureIdentity(SavedDomain Domain, PlayerTrainerIdentity PlayerIdentity);
