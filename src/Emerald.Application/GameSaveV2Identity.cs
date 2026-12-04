using System.Security.Cryptography;
using System.Text.Json;

namespace Emerald.Application;

/// <summary>V2 adds only session player identity. The domain payload is the existing validated V1 state.</summary>
public sealed record GameSaveStateV2Identity(GameSaveStateV1 Domain, PlayerTrainerIdentity001 PlayerIdentity);
public sealed record GameSaveV2Identity(string Format, int SchemaVersion, string Compatibility,
    GameSaveStateV2Identity State, string IntegritySha256);

internal sealed record DecodedGameSave001(GameSaveStateV1 Domain, PlayerTrainerIdentity001? PlayerIdentity, int SchemaVersion,CampaignStateV1? Campaign=null, CampaignServicesState005? Services=null, CampaignAcquisitionCheckpoint006? Acquisition=null)
{
    public Emerald.Core.InventoryStack008[]? BagStacks008 { get; init; }
    public CampaignStateV2? CampaignBerries002 { get; init; }
    public PokedexSettings002? PokedexPreferences002 { get; init; }
    public EasyChatProfile002? EasyChatProfile002 { get; init; }
    public SavedCampaignMail002? WrittenMail002 { get; init; }
    public Emerald.Core.ItemId? RegisteredKeyItem002 {get;init;}
    public long? LastBerryUpdateSeconds002 { get; init; }
    public QuestionnaireAnswer002? Questionnaire002 { get; init; }
    public CampaignDailyState002? DailyState002 {get;init;}
    public Emerald.Core.TelevisionState002? Television002 {get;init;}
    public SavedAbilitySlot105[]? AbilitySlots105 {get;init;}
    public SavedAbilityKnowledge107[]? AbilityKnowledge107 { get; init; }
    public uint? FollowerPersonality { get; init; }
}

internal static class GameSaveIdentityCodec001
{
    internal const string V2Compatibility = "canonical-domain-v2-player-identity-v1";

    internal static byte[] Encode(TraversalSession session)
    {
        byte[] baseSave=EncodeWithoutDaily002(session);
        if(session.GameState.DailyState002 is {} daily)
        {
            if(!session.IsCampaign)throw new NotSupportedException("Daily state requires a campaign save.");
            baseSave=CampaignDailyCodec002.Encode(baseSave,daily);
        }
        if (session.GameState.Television002 is {} television)
            baseSave = CampaignTelevisionCodec002.Encode(baseSave,television);
        if (CampaignEvolutionCodec105.Capture(session).Count > 0)
            baseSave = CampaignEvolutionCodec105.Encode(baseSave, session);
        if (CampaignAbilityKnowledgeCodec107.Capture(session).Count > 0)
            baseSave = CampaignAbilityKnowledgeCodec107.Encode(baseSave, session);
        return session.FollowerPersonality is { } follower
            ? FollowerSaveCodec.Encode(baseSave, follower) : baseSave;
    }

    private static byte[] EncodeWithoutDaily002(TraversalSession session)
    {
        byte[] baseSave = EncodeWithoutQuestionnaire002(session);
        if (session.GameState.CampaignServices005?.Questionnaire002 is not null && !session.IsCampaign)
            throw new NotSupportedException("Questionnaire answers require a campaign save.");
        return session.GameState.CampaignServices005?.Questionnaire002 is { } answer
            ? CampaignQuestionnaireCodec002.Encode(baseSave,answer) : baseSave;
    }

    private static byte[] EncodeWithoutQuestionnaire002(TraversalSession session)
    {
        // The base capture settles elapsed growth using its one clock sample.
        byte[] baseSave = EncodeWithoutBerryTime002(session);
        return session.IsCampaign && session.Events?.ClockState.LastBerryUpdateSeconds002 is { } seconds
            ? CampaignBerryTimeCodec002.Encode(baseSave, seconds)
            : baseSave;
    }

    private static byte[] EncodeWithoutBerryTime002(TraversalSession session)
    {
        if(session.GameState.RegisteredKeyItem002 is null)return EncodeWithoutRegistration002(session);
        if(!session.IsCampaign)throw new NotSupportedException("Registered Key Items require a campaign save.");
        return CampaignRegisteredItemCodec002.Encode(session);
    }

    internal static byte[] EncodeWithoutRegistration002(TraversalSession session)
    {
        if (CampaignWrittenMailCodec002.HasLetters(session))
            return CampaignWrittenMailCodec002.Encode(session);
        if (session.IsCampaign && session.GameState.CampaignServices005?.EasyChatProfile002 is not null)
            return CampaignEasyChatSaveCodec002.Encode(session);
        if (session.IsCampaign) return session.GameState.PokedexPreferences002 is null
            ? CampaignBerrySaveCodec002.Encode(session) : CampaignPokedexSaveCodec002.Encode(session);
        if (session.GameState.Inventory.RequiresStackSave008)
            return CampaignBagSaveCodec008.Encode(session);
        if (session.GameState.CampaignServices005?.Acquisition006 is not null)
            return CampaignAcquisitionSaveCodec006.Encode(session);
        var domain = session.CaptureGameSave();
        if (session.GameState.CampaignServices005 is not null)
            return CampaignServicesSaveCodec.Encode(session, domain);
        if(session.IsCampaign)return CampaignSaveCodec.Encode(session,domain);
        if (session.GameState.PlayerIdentity is not { } identity) return GameSaveJson.Encode(domain);
        var payload = new GameSaveStateV2Identity(domain, identity);
        string digest = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(payload, GameSaveJson.Options)));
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
        if(schema==14 && root.GetProperty("format").GetString()==GameSaveJson.Format &&
            root.GetProperty("compatibility").GetString()==CampaignTelevisionCodec002.Compatibility)
            return CampaignTelevisionCodec002.Decode(bytes,root);
        if(schema==13 && root.GetProperty("format").GetString()==GameSaveJson.Format &&
            root.GetProperty("compatibility").GetString()==CampaignDailyCodec002.Compatibility)
            return CampaignDailyCodec002.Decode(bytes,root);
        if (schema == 12 && root.GetProperty("format").GetString() == GameSaveJson.Format &&
            root.GetProperty("compatibility").GetString() == CampaignQuestionnaireCodec002.Compatibility)
            return CampaignQuestionnaireCodec002.Decode(bytes,root);
        if (schema == 11 && root.GetProperty("format").GetString() == GameSaveJson.Format &&
            root.GetProperty("compatibility").GetString() == CampaignBerryTimeCodec002.Compatibility)
            return CampaignBerryTimeCodec002.Decode(bytes, root);
        if(schema==10 && root.GetProperty("format").GetString()==GameSaveJson.Format &&
            root.GetProperty("compatibility").GetString()==CampaignRegisteredItemCodec002.Compatibility)
            return CampaignRegisteredItemCodec002.Decode(bytes,root);
        if (schema == 9 && root.GetProperty("format").GetString() == GameSaveJson.Format &&
            root.GetProperty("compatibility").GetString() == CampaignWrittenMailCodec002.Compatibility)
            return CampaignWrittenMailCodec002.Decode(bytes, root);
        if (schema == 8 && root.GetProperty("format").GetString() == GameSaveJson.Format &&
            root.GetProperty("compatibility").GetString() == CampaignEasyChatSaveCodec002.Compatibility)
            return CampaignEasyChatSaveCodec002.Decode(bytes, root);
        if (schema == 7 && root.GetProperty("format").GetString() == GameSaveJson.Format &&
            root.GetProperty("compatibility").GetString() == CampaignPokedexSaveCodec002.Compatibility)
            return CampaignPokedexSaveCodec002.Decode(bytes, root);
        if (schema == 6 && root.GetProperty("format").GetString() == GameSaveJson.Format &&
            root.GetProperty("compatibility").GetString() == CampaignBerrySaveCodec002.Compatibility)
            return CampaignBerrySaveCodec002.Decode(bytes, root);
        if (schema == 5 && root.GetProperty("format").GetString() == GameSaveJson.Format &&
            root.GetProperty("compatibility").GetString() == CampaignBagSaveCodec008.Compatibility)
            return CampaignBagSaveCodec008.Decode(bytes, root);
        if (schema == 4 && root.GetProperty("format").GetString() == GameSaveJson.Format &&
            root.GetProperty("compatibility").GetString() == CampaignAcquisitionSaveCodec006.Compatibility)
            return CampaignAcquisitionSaveCodec006.Decode(bytes, root);
        if (schema == 3 && root.GetProperty("format").GetString() == GameSaveJson.Format &&
            root.GetProperty("compatibility").GetString() is CampaignServicesSaveCodec.Compatibility
                or CampaignServicesSaveCodec.WaldaCompatibility)
            return CampaignServicesSaveCodec.Decode(bytes, root);
        if(schema==2&&root.GetProperty("format").GetString()==GameSaveJson.Format&&root.GetProperty("compatibility").GetString()==CampaignSaveCodec.Compatibility)return CampaignSaveCodec.Decode(bytes,root);
        if (schema != 2 || root.GetProperty("format").GetString() != GameSaveJson.Format
            || root.GetProperty("compatibility").GetString() != V2Compatibility)
            throw new InvalidDataException("Unsupported GameSave schema version or identity compatibility contract.");
        var state = root.GetProperty("state");
        GameSaveJson.Shape(state, "domain playerIdentity");
        GameSaveJson.Shape(state.GetProperty("playerIdentity"), "originalTrainerId");
        GameSaveJson.ValidateShape(state.GetProperty("domain"));
        var value = JsonSerializer.Deserialize<GameSaveV2Identity>(bytes, GameSaveJson.Options)
            ?? throw new InvalidDataException("Missing V2 identity save.");
        if (value.State.PlayerIdentity is null) throw new InvalidDataException("V2 requires a player identity; absence belongs to V1.");
        string digest = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value.State, GameSaveJson.Options)));
        if (!string.Equals(value.IntegritySha256, digest, StringComparison.Ordinal)) throw new InvalidDataException("GameSave V2 integrity mismatch.");
        return new(value.State.Domain, value.State.PlayerIdentity, 2);
    }
}
