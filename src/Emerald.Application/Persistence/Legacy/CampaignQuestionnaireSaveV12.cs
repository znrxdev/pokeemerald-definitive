using System.Text.Json;
using Emerald.Core;

namespace Emerald.Application;

internal sealed record GameSaveStateV12Questionnaire(JsonElement BaseSave, QuestionnaireAnswer Questionnaire);
internal sealed record GameSaveV12Questionnaire(string Format, int SchemaVersion, string Compatibility,
    GameSaveStateV12Questionnaire State, string IntegritySha256);

internal static class CampaignQuestionnaireCodec
{
    internal const string Compatibility = "canonical-domain-v12-questionnaire-v1";
    internal static LegacySaveParts Decode(byte[] bytes, JsonElement root)
    {
        var state = root.GetProperty("state");
        GameSaveJson.Shape(state,"baseSave questionnaire");
        var baseSave = state.GetProperty("baseSave");
        GameSaveJson.Shape(baseSave,"format schemaVersion compatibility state integritySha256");
        GameSaveJson.Shape(state.GetProperty("questionnaire"),"first second third fourth");
        if (baseSave.GetProperty("schemaVersion").GetInt32() is <6 or >11)
            throw new InvalidDataException("V12 requires one V6–V11 campaign save.");
        var envelope = JsonSerializer.Deserialize<GameSaveV12Questionnaire>(bytes,GameSaveJson.Options);
        if (envelope?.State is not { Questionnaire:not null } payload || envelope.IntegritySha256 != GameSaveJson.Digest(payload))
            throw new InvalidDataException("Missing or invalid V12 questionnaire payload.");
        payload.Questionnaire.Validate();
        var decoded = LegacySaveReader.Decode(JsonSerializer.SerializeToUtf8Bytes(payload.BaseSave,GameSaveJson.Options));
        if (decoded.CampaignBerries is null || decoded.Services is null)
            throw new InvalidDataException("The questionnaire requires its campaign services owner.");
        return decoded with { SchemaVersion=12, Questionnaire=payload.Questionnaire };
    }
}
