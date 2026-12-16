using Emerald.Core;
using System.Text.Json;

namespace Emerald.Application.Tests;

/// <summary>Reproduce contratos de 1d18f83ce para ensayar variantes y corrupciones históricas.</summary>
internal static class LegacyFixtureWriter
{
    internal static TraversalSession CreateGameSaveCandidate(this TraversalSession session, LegacySaveParts saved,
        bool advanceBerryTime = true) => session.CreateGameSaveCandidate(saved.ToState(), advanceBerryTime);

    internal static TraversalSession CreateGameSaveCandidate(this TraversalSession session,
        SavedDomain state, PlayerTrainerIdentity? identity = null, CampaignStateV1? campaign = null,
        CampaignServicesState? services = null, CampaignAcquisitionCheckpoint? acquisition = null,
        InventoryStack[]? stacks = null, CampaignTimeline? campaignBerries = null, bool advanceBerryTime = true,
        PokedexSettings? pokedexPreferences = null, EasyChatProfile? easyChatProfile = null,
        SavedCampaignMail? writtenMail = null, ItemId? registeredKeyItem = null,
        long? lastBerryUpdateSeconds = null, QuestionnaireAnswer? questionnaire = null,
        CampaignDailyState? dailyState = null, TelevisionState? television = null)
    {
        var parts = new LegacySaveParts(state, identity, 1, campaign, services, acquisition)
        {
            BagStacks = stacks,
            CampaignBerries = campaignBerries,
            PokedexPreferences = pokedexPreferences,
            EasyChatProfile = easyChatProfile,
            WrittenMail = writtenMail,
            RegisteredKeyItem = registeredKeyItem,
            LastBerryUpdateSeconds = lastBerryUpdateSeconds,
            Questionnaire = questionnaire,
            DailyState = dailyState,
            Television = television
        };
        return session.CreateGameSaveCandidate(parts.ToState(), advanceBerryTime);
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

    internal static byte[] EncodeV1(SavedDomain state) =>
        Envelope(1, GameSaveJson.Compatibility, state);

    internal static byte[] EncodeV2Identity(SavedDomain state, PlayerTrainerIdentity identity) =>
        Envelope(2, LegacySaveReader.V2Compatibility, new GameSaveStateV2Identity(state, identity));

    private static PlayerTrainerIdentity Identity(TraversalSession session) =>
        session.GameState.PlayerIdentity ?? throw new InvalidDataException("Campaign requires OTID.");

    private static CampaignStateV1 Campaign(TraversalSession session) =>
        session.CaptureCampaignState() ?? throw new InvalidDataException("Campaign unavailable.");

    internal static byte[] EncodeV2(TraversalSession session, SavedDomain domain) =>
        Envelope(2, CampaignSaveCodec.Compatibility, new GameSaveStateV2Campaign(domain, Identity(session), Campaign(session)));

    internal static byte[] EncodeV3(TraversalSession session, SavedDomain domain)
    {
        var payload = new GameSaveStateV3Campaign(domain, Identity(session), Campaign(session),
            session.CaptureCampaignServices());
        return Envelope(3, payload.Services.Walda is null
            ? CampaignServicesSaveCodec.Compatibility : CampaignServicesSaveCodec.WaldaCompatibility, payload);
    }

    internal static byte[] EncodeV4(TraversalSession session) =>
        Envelope(4, CampaignAcquisitionSaveCodec.Compatibility, new GameSaveStateV4Acquisition(
            session.CaptureGameSave(), Identity(session), Campaign(session), session.CaptureCampaignServices(),
            session.GameState.CampaignServices!.Acquisition!.Capture()));

    internal static byte[] EncodeV5(TraversalSession session)
    {
        if (!session.GameState.Inventory.UsesSourcePockets || session.GameState.CampaignServices is not { } owner)
            throw new InvalidDataException("Physical BAG persistence requires campaign services and source pockets.");
        return Envelope(5, CampaignBagSaveCodec.Compatibility, new GameSaveStateV5Bag(
            session.CaptureGameSave(), Identity(session), Campaign(session), session.CaptureCampaignServices(),
            owner.Acquisition?.Capture(), session.GameState.Inventory.StackSnapshot().ToArray()));
    }

    internal static GameSaveStateV6Berries CaptureBerries(TraversalSession session)
    {
        if (session.SaveBlockedReason is { } reason) throw new InvalidOperationException(reason);
        var clock = session.Events?.ClockState ?? throw new InvalidDataException("Campaign clock absent.");
        var sampled = clock.Capture();
        session.ProcessBerryTime(sampled);
        var campaign = session.CaptureCampaignTimeline(sampled with { LastBerryUpdateMinute = clock.LastBerryUpdateMinute });
        var payload = new GameSaveStateV6Berries(session.CaptureGameSave(), Identity(session), campaign,
            session.GameState.CampaignServices is { } services ? session.CaptureCampaignServices() with { Walda = services.Walda } : null,
            session.GameState.CampaignServices?.Acquisition?.Capture(),
            session.GameState.Inventory.UsesSourcePockets ? session.GameState.Inventory.StackSnapshot().ToArray() : null);
        CampaignBerrySaveCodec.Validate(payload);
        return payload;
    }

    internal static byte[] EncodeV6(TraversalSession session) =>
        Envelope(6, CampaignBerrySaveCodec.Compatibility, CaptureBerries(session));

    internal static byte[] EncodeV7(TraversalSession session) =>
        Envelope(7, CampaignPokedexSaveCodec.Compatibility, new GameSaveStateV7Pokedex(CaptureBerries(session),
            session.GameState.PokedexPreferences ?? throw new InvalidDataException("V7 requires known Pokédex preferences.")));

    internal static byte[] EncodeV8(TraversalSession session) =>
        Envelope(8, CampaignEasyChatSaveCodec.Compatibility, new GameSaveStateV8EasyChat(CaptureBerries(session),
            session.GameState.PokedexPreferences, session.GameState.CampaignServices?.EasyChatProfile
                ?? throw new InvalidDataException("V8 requires a confirmed Easy Chat profile.")));

    internal static bool HasLetters(TraversalSession session) =>
        session.Party.Slots.Any(member => member?.HeldMail002 is not null) ||
        session.GameState.CampaignServices?.Mailbox.Any(letter => letter is not null) == true;

    internal static byte[] EncodeV9(TraversalSession session)
    {
        var owner = session.GameState.CampaignServices
            ?? throw new InvalidDataException("Written mail requires a campaign services owner.");
        var mail = new SavedCampaignMail(
            session.Party.Slots.Select(member => SavedMailLetter.FromLetter(member?.HeldMail002)).ToArray(),
            owner.Mailbox.Select(SavedMailLetter.FromLetter).ToArray());
        return Envelope(9, CampaignWrittenMailCodec.Compatibility, new GameSaveStateV9Mail(
            CaptureBerries(session), session.GameState.PokedexPreferences, owner.EasyChatProfile, mail));
    }

    private static JsonElement Payload(byte[] bytes) =>
        JsonSerializer.Deserialize<JsonElement>(bytes, GameSaveJson.Options);

    internal static byte[] EncodeV10(TraversalSession session)
    {
        var item = session.GameState.RegisteredKeyItem
            ?? throw new InvalidDataException("V10 cannot infer a historical registered item.");
        ApplicationGameState.ValidateRegisteredKeyItem(item);
        return Envelope(10, CampaignRegisteredItemCodec.Compatibility,
            new GameSaveStateV10RegisteredItem(Payload(EncodeWithoutRegistration(session)), (ushort)item));
    }

    internal static byte[] EncodeV11(byte[] baseSave, long seconds) =>
        Envelope(11, CampaignBerryTimeCodec.Compatibility, new GameSaveStateV11BerryTime(Payload(baseSave), seconds));

    internal static byte[] EncodeV12(byte[] baseSave, QuestionnaireAnswer answer) =>
        Envelope(12, CampaignQuestionnaireCodec.Compatibility, new GameSaveStateV12Questionnaire(Payload(baseSave), answer));

    internal static byte[] EncodeV13(byte[] baseSave, CampaignDailyState owner) =>
        Envelope(13, CampaignDailyCodec.Compatibility, new GameSaveStateV13Daily(Payload(baseSave), SavedDailyState.Capture(owner)));

    internal static byte[] EncodeV14(byte[] baseSave, TelevisionState owner) =>
        Envelope(14, CampaignTelevisionCodec.Compatibility, new GameSaveStateV14Tv(Payload(baseSave),
            new(TelevisionState.Contract, owner.Shows.ToArray())));

    internal static byte[] EncodeV15(byte[] baseSave, TraversalSession session)
    {
        var root = Payload(baseSave);
        CampaignEvolutionCodec.ValidateBase(root);
        var decoded = LegacySaveReader.Decode(baseSave);
        var rows = SavedAbilitySlots.Capture(session).ToArray();
        var saved = CampaignEvolutionCodec.ValidateRows(decoded, rows);
        foreach (var member in session.GameState.CaptureOwnedMembers().Where(member => member.AbilitySlot105.HasValue))
            if (saved[member.Personality].Species != member.Pokemon.Species ||
                saved[member.Personality].AbilityId != member.Pokemon.AbilityId)
                throw new InvalidDataException("The base save and explicit ability slots describe different Pokémon.");
        return CheckedSize(Envelope(15, CampaignEvolutionCodec.Compatibility, new GameSaveStateV15Evolution(root, rows)));
    }

    internal static byte[] EncodeV16(byte[] baseSave, TraversalSession session)
    {
        var root = Payload(baseSave);
        CampaignAbilityKnowledgeCodec.ValidateBase(root);
        var decoded = LegacySaveReader.Decode(baseSave);
        var rows = SavedAbilityMasks.Capture(session).ToArray();
        var members = CampaignEvolutionCodec.SavedOwnedMembers(decoded);
        SavedAbilityMasks.ValidateRows(rows, members);
        foreach (var member in session.GameState.CaptureOwnedMembers().Where(member => member.AbilitySlotMask107.HasValue))
        {
            var saved = members[member.Personality];
            if (saved.Pokemon.Species != member.Pokemon.Species || saved.Pokemon.AbilityId != member.Pokemon.AbilityId ||
                saved.AbilitySlot105 != member.AbilitySlot105)
                throw new InvalidDataException("The base save and ability knowledge describe different current identities.");
        }
        return CheckedSize(Envelope(16, CampaignAbilityKnowledgeCodec.Compatibility,
            new GameSaveStateV16AbilityKnowledge(root, rows)));
    }

    private static byte[] CheckedSize(byte[] bytes) => bytes.Length <= GameSaveJson.MaximumBytes
        ? bytes : throw new InvalidDataException("Save exceeds the supported size limit.");

    internal static byte[] EncodeV17(byte[] baseSave, uint personality) =>
        Envelope(17, "canonical-domain-v17-follower-v1", new { BaseSave = Payload(baseSave), FollowerPersonality = personality });

    internal static byte[] EncodeHistorical(TraversalSession session)
    {
        // Apply optional envelopes in schema order. Capture the base before reading the
        // berry clock, because the base capture settles growth using a single time sample.
        var state = session.GameState;
        if (state.RegisteredKeyItem is not null && !session.IsCampaign)
            throw new NotSupportedException("Registered Key Items require a campaign save.");
        byte[] baseSave = state.RegisteredKeyItem is null
            ? EncodeWithoutRegistration(session) : EncodeV10(session);
        if (session.IsCampaign && session.Events?.ClockState.LastBerryUpdateSeconds is { } seconds)
            baseSave = EncodeV11(baseSave, seconds);
        if (state.CampaignServices?.Questionnaire is { } answer)
        {
            if (!session.IsCampaign) throw new NotSupportedException("Questionnaire answers require a campaign save.");
            baseSave = EncodeV12(baseSave, answer);
        }
        if (state.DailyState is { } daily)
        {
            if (!session.IsCampaign) throw new NotSupportedException("Daily state requires a campaign save.");
            baseSave = EncodeV13(baseSave, daily);
        }
        if (state.Television is { } television)
            baseSave = EncodeV14(baseSave, television);

        var owned = state.CaptureOwnedMembers();
        if (owned.Any(member => member.AbilitySlot105.HasValue))
            baseSave = EncodeV15(baseSave, session);
        if (owned.Any(member => member.AbilitySlotMask107.HasValue))
            baseSave = EncodeV16(baseSave, session);
        return session.FollowerPersonality is { } follower
            ? EncodeV17(baseSave, follower) : baseSave;
    }

    private static byte[] EncodeWithoutRegistration(TraversalSession session)
    {
        if (HasLetters(session))
            return EncodeV9(session);
        if (session.IsCampaign && session.GameState.CampaignServices?.EasyChatProfile is not null)
            return EncodeV8(session);
        if (session.IsCampaign) return session.GameState.PokedexPreferences is null
            ? EncodeV6(session) : EncodeV7(session);
        if (session.GameState.Inventory.RequiresStackSave)
            return EncodeV5(session);
        if (session.GameState.CampaignServices?.Acquisition is not null)
            return EncodeV4(session);
        var domain = session.CaptureGameSave();
        if (session.GameState.CampaignServices is not null)
            return EncodeV3(session, domain);
        if (session.GameState.PlayerIdentity is not { } identity) return EncodeV1(domain);
        return EncodeV2Identity(domain, identity);
    }
}
