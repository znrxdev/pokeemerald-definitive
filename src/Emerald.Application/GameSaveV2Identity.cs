using System.Text.Json;

namespace Emerald.Application;

/// <summary>V2 adds only session player identity. The domain payload is the existing validated V1 state.</summary>
public sealed record GameSaveStateV2Identity(GameSaveStateV1 Domain, PlayerTrainerIdentity001 PlayerIdentity);
public sealed record GameSaveV2Identity(string Format, int SchemaVersion, string Compatibility,
    GameSaveStateV2Identity State, string IntegritySha256);

internal sealed record DecodedGameSave001(GameSaveStateV1 Domain, PlayerTrainerIdentity001? PlayerIdentity, int SchemaVersion,CampaignStateV1? Campaign=null, CampaignServicesState005? Services=null, CampaignAcquisitionCheckpoint006? Acquisition=null)
{
    public Emerald.Core.InventoryStack[]? BagStacks008 { get; init; }
    public CampaignStateV2? CampaignBerries002 { get; init; }
    public PokedexSettings002? PokedexPreferences002 { get; init; }
    public EasyChatProfile002? EasyChatProfile002 { get; init; }
    public SavedCampaignMail002? WrittenMail { get; init; }
    public Emerald.Core.ItemId? RegisteredKeyItem002 {get;init;}
    public long? LastBerryUpdateSeconds002 { get; init; }
    public QuestionnaireAnswer002? Questionnaire002 { get; init; }
    public CampaignDailyState002? DailyState002 {get;init;}
    public Emerald.Core.TelevisionState? Television002 {get;init;}
    public SavedAbilitySlot105[]? AbilitySlots105 {get;init;}
    public SavedAbilityKnowledge107[]? AbilityKnowledge107 { get; init; }
    public uint? FollowerPersonality { get; init; }
}

internal static class GameSaveIdentityCodec001
{
    internal const string V2Compatibility = "canonical-domain-v2-player-identity-v1";

    internal static byte[] Encode(TraversalSession session)
    {
        // Apply optional envelopes in schema order. Capture the base before reading the
        // berry clock, because the base capture settles growth using a single time sample.
        var state = session.GameState;
        if (state.RegisteredKeyItem002 is not null && !session.IsCampaign)
            throw new NotSupportedException("Registered Key Items require a campaign save.");
        byte[] baseSave = state.RegisteredKeyItem002 is null
            ? EncodeWithoutRegistration002(session) : CampaignRegisteredItemCodec002.Encode(session);
        if (session.IsCampaign && session.Events?.ClockState.LastBerryUpdateSeconds002 is { } seconds)
            baseSave = CampaignBerryTimeCodec002.Encode(baseSave, seconds);
        if (state.CampaignServices005?.Questionnaire002 is { } answer)
        {
            if (!session.IsCampaign) throw new NotSupportedException("Questionnaire answers require a campaign save.");
            baseSave = CampaignQuestionnaireCodec002.Encode(baseSave, answer);
        }
        if (state.DailyState002 is { } daily)
        {
            if (!session.IsCampaign) throw new NotSupportedException("Daily state requires a campaign save.");
            baseSave = CampaignDailyCodec002.Encode(baseSave, daily);
        }
        if (state.Television002 is { } television)
            baseSave = CampaignTelevisionCodec002.Encode(baseSave, television);

        var owned = state.CaptureOwnedMembers();
        if (owned.Any(member => member.AbilitySlot105.HasValue))
            baseSave = CampaignEvolutionCodec105.Encode(baseSave, owned);
        if (owned.Any(member => member.AbilitySlotMask107.HasValue))
            baseSave = CampaignAbilityKnowledgeCodec107.Encode(baseSave, owned);
        return session.FollowerPersonality is { } follower
            ? FollowerSaveCodec.Encode(baseSave, follower) : baseSave;
    }

    internal static byte[] EncodeWithoutRegistration002(TraversalSession session)
    {
        if (CampaignWrittenMailCodec002.HasLetters(session))
            return CampaignWrittenMailCodec002.Encode(session);
        if (session.IsCampaign && session.GameState.CampaignServices005?.EasyChatProfile002 is not null)
            return CampaignEasyChatSaveCodec002.Encode(session);
        if (session.IsCampaign) return session.GameState.PokedexPreferences002 is null
            ? CampaignBerrySaveCodec002.Encode(session) : CampaignPokedexSaveCodec002.Encode(session);
        if (session.GameState.Inventory.RequiresStackSave)
            return CampaignBagSaveCodec008.Encode(session);
        if (session.GameState.CampaignServices005?.Acquisition006 is not null)
            return CampaignAcquisitionSaveCodec006.Encode(session);
        var domain = session.CaptureGameSave();
        if (session.GameState.CampaignServices005 is not null)
            return CampaignServicesSaveCodec.Encode(session, domain);
        if (session.GameState.PlayerIdentity is not { } identity) return GameSaveJson.Encode(domain);
        var payload = new GameSaveStateV2Identity(domain, identity);
        string digest = GameSaveJson.Digest(payload);
        return JsonSerializer.SerializeToUtf8Bytes(new GameSaveV2Identity(GameSaveJson.Format, 2, V2Compatibility, payload, digest), GameSaveJson.Options);
    }

    internal static DecodedGameSave001 Decode(byte[] bytes)
    {
        if (bytes.Length > GameSaveJson.MaximumBytes) throw new InvalidDataException("Save exceeds the supported size limit.");
        using var document = JsonDocument.Parse(bytes, new() { MaxDepth = GameSaveJson.Options.MaxDepth });
        var root = document.RootElement;
        GameSaveJson.RejectDuplicates(root);
        GameSaveJson.Shape(root, "format schemaVersion compatibility state integritySha256");
        int schema = root.GetProperty("schemaVersion").GetInt32();
        if (schema == 1) return new(GameSaveJson.Decode(bytes), null, 1);
        if (schema == 17) return FollowerSaveCodec.Decode(bytes, root);
        if (schema == 16) return CampaignAbilityKnowledgeCodec107.Decode(bytes, root);
        if (schema == 15) return CampaignEvolutionCodec105.Decode(bytes, root);
        if (root.GetProperty("format").GetString() != GameSaveJson.Format)
            throw new InvalidDataException("Incompatible GameSave format.");

        return (schema, root.GetProperty("compatibility").GetString()) switch
        {
            (2, V2Compatibility) => DecodeIdentity(bytes, root),
            (2, CampaignSaveCodec.Compatibility) => CampaignSaveCodec.Decode(bytes, root),
            (3, CampaignServicesSaveCodec.Compatibility or CampaignServicesSaveCodec.WaldaCompatibility) => CampaignServicesSaveCodec.Decode(bytes, root),
            (4, CampaignAcquisitionSaveCodec006.Compatibility) => CampaignAcquisitionSaveCodec006.Decode(bytes, root),
            (5, CampaignBagSaveCodec008.Compatibility) => CampaignBagSaveCodec008.Decode(bytes, root),
            (6, CampaignBerrySaveCodec002.Compatibility) => CampaignBerrySaveCodec002.Decode(bytes, root),
            (7, CampaignPokedexSaveCodec002.Compatibility) => CampaignPokedexSaveCodec002.Decode(bytes, root),
            (8, CampaignEasyChatSaveCodec002.Compatibility) => CampaignEasyChatSaveCodec002.Decode(bytes, root),
            (9, CampaignWrittenMailCodec002.Compatibility) => CampaignWrittenMailCodec002.Decode(bytes, root),
            (10, CampaignRegisteredItemCodec002.Compatibility) => CampaignRegisteredItemCodec002.Decode(bytes, root),
            (11, CampaignBerryTimeCodec002.Compatibility) => CampaignBerryTimeCodec002.Decode(bytes, root),
            (12, CampaignQuestionnaireCodec002.Compatibility) => CampaignQuestionnaireCodec002.Decode(bytes, root),
            (13, CampaignDailyCodec002.Compatibility) => CampaignDailyCodec002.Decode(bytes, root),
            (14, CampaignTelevisionCodec002.Compatibility) => CampaignTelevisionCodec002.Decode(bytes, root),
            _ => throw new InvalidDataException("Unsupported GameSave schema version or identity compatibility contract.")
        };
    }

    private static DecodedGameSave001 DecodeIdentity(byte[] bytes, JsonElement root)
    {
        var state = root.GetProperty("state");
        GameSaveJson.Shape(state, "domain playerIdentity");
        GameSaveJson.Shape(state.GetProperty("playerIdentity"), "originalTrainerId");
        GameSaveJson.ValidateShape(state.GetProperty("domain"));
        var value = JsonSerializer.Deserialize<GameSaveV2Identity>(bytes, GameSaveJson.Options)
            ?? throw new InvalidDataException("Missing V2 identity save.");
        if (value.State.PlayerIdentity is null) throw new InvalidDataException("V2 requires a player identity; absence belongs to V1.");
        string digest = GameSaveJson.Digest(value.State);
        if (!string.Equals(value.IntegritySha256, digest, StringComparison.Ordinal)) throw new InvalidDataException("GameSave V2 integrity mismatch.");
        return new(value.State.Domain, value.State.PlayerIdentity, 2);
    }
}
