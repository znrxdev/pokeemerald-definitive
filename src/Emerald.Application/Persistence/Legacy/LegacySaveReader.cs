using Emerald.Core;
using System.Text.Json;

namespace Emerald.Application;

/// <summary>V2 adds only session player identity. The domain payload is the existing validated V1 state.</summary>
public sealed record GameSaveStateV2Identity(SavedDomain Domain, PlayerTrainerIdentity PlayerIdentity);
public sealed record GameSaveV2Identity(string Format, int SchemaVersion, string Compatibility,
    GameSaveStateV2Identity State, string IntegritySha256);

internal sealed record LegacySaveParts(SavedDomain Domain, PlayerTrainerIdentity? PlayerIdentity, int SchemaVersion, CampaignStateV1? Campaign = null, CampaignServicesState? Services = null, CampaignAcquisitionCheckpoint? Acquisition = null)
{
    public Emerald.Core.InventoryStack[]? BagStacks
    {
        get; init;
    }
    public CampaignTimeline? CampaignBerries
    {
        get; init;
    }
    public PokedexSettings? PokedexPreferences
    {
        get; init;
    }
    public EasyChatProfile? EasyChatProfile
    {
        get; init;
    }
    public SavedCampaignMail? WrittenMail
    {
        get; init;
    }
    public Emerald.Core.ItemId? RegisteredKeyItem
    {
        get; init;
    }
    public long? LastBerryUpdateSeconds
    {
        get; init;
    }
    public QuestionnaireAnswer? Questionnaire
    {
        get; init;
    }
    public CampaignDailyState? DailyState
    {
        get; init;
    }
    public Emerald.Core.TelevisionState? Television
    {
        get; init;
    }
    public SavedAbilitySlot[]? AbilitySlots
    {
        get; init;
    }
    public SavedAbilityKnowledge[]? AbilityKnowledge
    {
        get; init;
    }
    public uint? FollowerPersonality
    {
        get; init;
    }

    internal GameSaveState ToState()
    {
        CampaignSaveData? progress = null;
        if (Campaign is not null || CampaignBerries is not null)
        {
            progress = new(CampaignBerries, Services, Acquisition, PokedexPreferences, EasyChatProfile,
                WrittenMail, RegisteredKeyItem, LastBerryUpdateSeconds, Questionnaire,
                DailyState is null ? null : SavedDailyState.Capture(DailyState),
                Television is null ? null : new(TelevisionState.Contract, Television.Shows.ToArray()))
            {
                Opening = Campaign
            };
        }
        else if (Services is not null || Acquisition is not null || DailyState is not null || Television is not null ||
                 WrittenMail is not null || RegisteredKeyItem is not null || LastBerryUpdateSeconds is not null ||
                 PokedexPreferences is not null || EasyChatProfile is not null || Questionnaire is not null)
            throw new InvalidDataException("Campaign data requires a campaign scene.");

        return new(Domain, PlayerIdentity, BagStacks, progress, AbilitySlots, AbilityKnowledge, FollowerPersonality);
    }
}

internal static class LegacySaveReader
{
    internal const string V2Compatibility = "canonical-domain-v2-player-identity-v1";

    internal static LegacySaveParts Decode(byte[] bytes)
    {
        if (bytes.Length > GameSaveJson.MaximumBytes)
            throw new InvalidDataException("Save exceeds the supported size limit.");
        using var document = JsonDocument.Parse(bytes, new()
        {
            MaxDepth = GameSaveJson.Options.MaxDepth
        });
        var root = document.RootElement;
        GameSaveJson.RejectDuplicates(root);
        GameSaveJson.Shape(root, "format schemaVersion compatibility state integritySha256");
        return Decode(bytes, root);
    }

    internal static LegacySaveParts Decode(byte[] bytes, JsonElement root)
    {
        int schema = root.GetProperty("schemaVersion").GetInt32();
        if (schema == 1)
            return new(GameSaveJson.Decode(bytes), null, 1);
        if (schema == 17)
            return FollowerSaveCodec.Decode(bytes, root);
        if (schema == 16)
            return CampaignAbilityKnowledgeCodec.Decode(bytes, root);
        if (schema == 15)
            return CampaignEvolutionCodec.Decode(bytes, root);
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

    private static LegacySaveParts DecodeIdentity(byte[] bytes, JsonElement root)
    {
        var state = root.GetProperty("state");
        GameSaveJson.Shape(state, "domain playerIdentity");
        GameSaveJson.Shape(state.GetProperty("playerIdentity"), "originalTrainerId");
        GameSaveJson.ValidateShape(state.GetProperty("domain"));
        var value = JsonSerializer.Deserialize<GameSaveV2Identity>(bytes, GameSaveJson.Options)
            ?? throw new InvalidDataException("Missing V2 identity save.");
        if (value.State.PlayerIdentity is null)
            throw new InvalidDataException("V2 requires a player identity; absence belongs to V1.");
        string digest = GameSaveJson.Digest(value.State);
        if (!string.Equals(value.IntegritySha256, digest, StringComparison.Ordinal))
            throw new InvalidDataException("GameSave V2 integrity mismatch.");
        return new(value.State.Domain, value.State.PlayerIdentity, 2);
    }
}
