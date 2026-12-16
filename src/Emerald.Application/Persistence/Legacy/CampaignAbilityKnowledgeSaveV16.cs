using System.Text.Json;
using Emerald.Core;

namespace Emerald.Application;

internal sealed record GameSaveStateV16AbilityKnowledge(JsonElement BaseSave,
    [property: System.Text.Json.Serialization.JsonPropertyName("abilityKnowledge107")] SavedAbilityKnowledge[] AbilityKnowledge);
internal sealed record GameSaveV16AbilityKnowledge(string Format, int SchemaVersion, string Compatibility,
    GameSaveStateV16AbilityKnowledge State, string IntegritySha256);

/// <summary>Prospective ability possibility sets over the unchanged V1–V15 contracts.</summary>
internal static class CampaignAbilityKnowledgeCodec
{
    internal const string Compatibility = "canonical-domain-v16-ability-knowledge-v1";

    internal static LegacySaveParts Decode(byte[] bytes, JsonElement root)
    {
        if (bytes.Length > GameSaveJson.MaximumBytes) throw new InvalidDataException("Save exceeds the supported size limit.");
        GameSaveJson.Shape(root, "format schemaVersion compatibility state integritySha256");
        if (root.GetProperty("format").GetString() != GameSaveJson.Format ||
            root.GetProperty("schemaVersion").GetInt32() != 16 ||
            root.GetProperty("compatibility").GetString() != Compatibility)
            throw new InvalidDataException("Unsupported ability-knowledge save.");
        var state = root.GetProperty("state");
        GameSaveJson.Shape(state, "baseSave abilityKnowledge107");
        ValidateBase(state.GetProperty("baseSave"));
        var rows = state.GetProperty("abilityKnowledge107");
        if (rows.ValueKind != JsonValueKind.Array) throw new InvalidDataException("Missing ability knowledge rows.");
        foreach (var row in rows.EnumerateArray()) GameSaveJson.Shape(row, "personality mask");
        var envelope = JsonSerializer.Deserialize<GameSaveV16AbilityKnowledge>(bytes, GameSaveJson.Options);
        if (envelope?.State is not { } payload || envelope.IntegritySha256 != GameSaveJson.Digest(payload))
            throw new InvalidDataException("Missing or invalid ability-knowledge integrity.");
        var decoded = LegacySaveReader.Decode(JsonSerializer.SerializeToUtf8Bytes(payload.BaseSave, GameSaveJson.Options));
        SavedAbilityMasks.ValidateRows(payload.AbilityKnowledge, CampaignEvolutionCodec.SavedOwnedMembers(decoded));
        return decoded with { SchemaVersion = 16, AbilityKnowledge = payload.AbilityKnowledge };
    }

    internal static void ValidateBase(JsonElement root)
    {
        GameSaveJson.Shape(root, "format schemaVersion compatibility state integritySha256");
        if (root.GetProperty("schemaVersion").GetInt32() is < 1 or > 15)
            throw new InvalidDataException("V16 requires one V1–V15 base; recursive knowledge envelopes are invalid.");
    }
}
