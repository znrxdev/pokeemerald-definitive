using System.Text.Json;

namespace Emerald.Application;

/// <summary>V2 adds only session player identity. The domain payload is the existing validated V1 state.</summary>
public sealed record GameSaveStateV2Identity(GameSaveStateV1 Domain, PlayerTrainerIdentity PlayerIdentity);
public sealed record GameSaveV2Identity(string Format, int SchemaVersion, string Compatibility,
    GameSaveStateV2Identity State, string IntegritySha256);

internal sealed record DecodedGameSave(GameSaveStateV1 Domain, PlayerTrainerIdentity? PlayerIdentity, int SchemaVersion,CampaignStateV1? Campaign=null, CampaignServicesState? Services=null, CampaignAcquisitionCheckpoint? Acquisition=null)
{
    public Emerald.Core.InventoryStack[]? BagStacks { get; init; }
    public CampaignStateV2? CampaignBerries { get; init; }
    public PokedexSettings? PokedexPreferences { get; init; }
    public EasyChatProfile? EasyChatProfile { get; init; }
    public SavedCampaignMail? WrittenMail { get; init; }
    public Emerald.Core.ItemId? RegisteredKeyItem {get;init;}
    public long? LastBerryUpdateSeconds { get; init; }
    public QuestionnaireAnswer? Questionnaire { get; init; }
    public CampaignDailyState? DailyState {get;init;}
    public Emerald.Core.TelevisionState? Television {get;init;}
    public SavedAbilitySlot[]? AbilitySlots {get;init;}
    public SavedAbilityKnowledge[]? AbilityKnowledge { get; init; }
    public uint? FollowerPersonality { get; init; }
}

internal static class GameSaveIdentityCodec
{
    internal const string V2Compatibility = "canonical-domain-v2-player-identity-v1";

    internal static byte[] Encode(TraversalSession session)
    {
        // Apply optional envelopes in schema order. Capture the base before reading the
        // berry clock, because the base capture settles growth using a single time sample.
        var state = session.GameState;
        if (state.RegisteredKeyItem is not null && !session.IsCampaign)
            throw new NotSupportedException("Registered Key Items require a campaign save.");
        byte[] baseSave = state.RegisteredKeyItem is null
            ? EncodeWithoutRegistration(session) : CampaignRegisteredItemCodec.Encode(session);
        if (session.IsCampaign && session.Events?.ClockState.LastBerryUpdateSeconds is { } seconds)
            baseSave = CampaignBerryTimeCodec.Encode(baseSave, seconds);
        if (state.CampaignServices?.Questionnaire is { } answer)
        {
            if (!session.IsCampaign) throw new NotSupportedException("Questionnaire answers require a campaign save.");
            baseSave = CampaignQuestionnaireCodec.Encode(baseSave, answer);
        }
        if (state.DailyState is { } daily)
        {
            if (!session.IsCampaign) throw new NotSupportedException("Daily state requires a campaign save.");
            baseSave = CampaignDailyCodec.Encode(baseSave, daily);
        }
        if (state.Television is { } television)
            baseSave = CampaignTelevisionCodec.Encode(baseSave, television);

        var owned = state.CaptureOwnedMembers();
        if (owned.Any(member => member.AbilitySlot105.HasValue))
            baseSave = CampaignEvolutionCodec.Encode(baseSave, owned);
        if (owned.Any(member => member.AbilitySlotMask107.HasValue))
            baseSave = CampaignAbilityKnowledgeCodec.Encode(baseSave, owned);
        return session.FollowerPersonality is { } follower
            ? FollowerSaveCodec.Encode(baseSave, follower) : baseSave;
    }

    internal static byte[] EncodeWithoutRegistration(TraversalSession session)
    {
        if (CampaignWrittenMailCodec.HasLetters(session))
            return CampaignWrittenMailCodec.Encode(session);
        if (session.IsCampaign && session.GameState.CampaignServices?.EasyChatProfile is not null)
            return CampaignEasyChatSaveCodec.Encode(session);
        if (session.IsCampaign) return session.GameState.PokedexPreferences is null
            ? CampaignBerrySaveCodec.Encode(session) : CampaignPokedexSaveCodec.Encode(session);
        if (session.GameState.Inventory.RequiresStackSave)
            return CampaignBagSaveCodec.Encode(session);
        if (session.GameState.CampaignServices?.Acquisition is not null)
            return CampaignAcquisitionSaveCodec.Encode(session);
        var domain = session.CaptureGameSave();
        if (session.GameState.CampaignServices is not null)
            return CampaignServicesSaveCodec.Encode(session, domain);
        if (session.GameState.PlayerIdentity is not { } identity) return GameSaveJson.Encode(domain);
        var payload = new GameSaveStateV2Identity(domain, identity);
        string digest = GameSaveJson.Digest(payload);
        return JsonSerializer.SerializeToUtf8Bytes(new GameSaveV2Identity(GameSaveJson.Format, 2, V2Compatibility, payload, digest), GameSaveJson.Options);
    }

    internal static DecodedGameSave Decode(byte[] bytes)
    {
        if (bytes.Length > GameSaveJson.MaximumBytes) throw new InvalidDataException("Save exceeds the supported size limit.");
        using var document = JsonDocument.Parse(bytes, new() { MaxDepth = GameSaveJson.Options.MaxDepth });
        var root = document.RootElement;
        GameSaveJson.RejectDuplicates(root);
        GameSaveJson.Shape(root, "format schemaVersion compatibility state integritySha256");
        int schema = root.GetProperty("schemaVersion").GetInt32();
        if (schema == 1) return new(GameSaveJson.Decode(bytes), null, 1);
        if (schema == 17) return FollowerSaveCodec.Decode(bytes, root);
        if (schema == 16) return CampaignAbilityKnowledgeCodec.Decode(bytes, root);
        if (schema == 15) return CampaignEvolutionCodec.Decode(bytes, root);
        if (root.GetProperty("format").GetString() != GameSaveJson.Format)
            throw new InvalidDataException("Incompatible GameSave format.");

        return (schema, root.GetProperty("compatibility").GetString()) switch
        {
            (2, V2Compatibility) => DecodeIdentity(bytes, root),
            (2, CampaignSaveCodec.Compatibility) => CampaignSaveCodec.Decode(bytes, root),
            (3, CampaignServicesSaveCodec.Compatibility or CampaignServicesSaveCodec.WaldaCompatibility) => CampaignServicesSaveCodec.Decode(bytes, root),
            (4, CampaignAcquisitionSaveCodec.Compatibility) => CampaignAcquisitionSaveCodec.Decode(bytes, root),
            (5, CampaignBagSaveCodec.Compatibility) => CampaignBagSaveCodec.Decode(bytes, root),
            (6, CampaignBerrySaveCodec.Compatibility) => CampaignBerrySaveCodec.Decode(bytes, root),
            (7, CampaignPokedexSaveCodec.Compatibility) => CampaignPokedexSaveCodec.Decode(bytes, root),
            (8, CampaignEasyChatSaveCodec.Compatibility) => CampaignEasyChatSaveCodec.Decode(bytes, root),
            (9, CampaignWrittenMailCodec.Compatibility) => CampaignWrittenMailCodec.Decode(bytes, root),
            (10, CampaignRegisteredItemCodec.Compatibility) => CampaignRegisteredItemCodec.Decode(bytes, root),
            (11, CampaignBerryTimeCodec.Compatibility) => CampaignBerryTimeCodec.Decode(bytes, root),
            (12, CampaignQuestionnaireCodec.Compatibility) => CampaignQuestionnaireCodec.Decode(bytes, root),
            (13, CampaignDailyCodec.Compatibility) => CampaignDailyCodec.Decode(bytes, root),
            (14, CampaignTelevisionCodec.Compatibility) => CampaignTelevisionCodec.Decode(bytes, root),
            _ => throw new InvalidDataException("Unsupported GameSave schema version or identity compatibility contract.")
        };
    }

    private static DecodedGameSave DecodeIdentity(byte[] bytes, JsonElement root)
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
