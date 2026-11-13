using System.Security.Cryptography;
using System.Text.Json;
using Emerald.Core;

namespace Emerald.Application;

public sealed record QuestionnaireAnswer002(ushort First, ushort Second, ushort Third, ushort Fourth)
{
    internal ushort[] Words() => [First, Second, Third, Fourth];
    internal void Validate()
    {
        if (Words().Any(id => id != SourceEasyChatCatalog002.EmptyWord &&
                !SourceEasyChatCatalog002.Original.Words.ContainsKey(id)))
            throw new InvalidDataException("The questionnaire contains an unknown source word.");
    }
    internal static QuestionnaireAnswer002 FromPhrase(IReadOnlyList<ushort> words)
    {
        if (words.Count != 4) throw new InvalidDataException("Expected four questionnaire words.");
        var answer = new QuestionnaireAnswer002(words[0],words[1],words[2],words[3]);
        answer.Validate();
        return answer;
    }
}

internal sealed record GameSaveStateV12Questionnaire(JsonElement BaseSave, QuestionnaireAnswer002 Questionnaire);
internal sealed record GameSaveV12Questionnaire(string Format, int SchemaVersion, string Compatibility,
    GameSaveStateV12Questionnaire State, string IntegritySha256);

internal static class CampaignQuestionnaireCodec002
{
    internal const string Compatibility = "canonical-domain-v12-questionnaire-v1";
    internal static byte[] Encode(byte[] baseSave, QuestionnaireAnswer002 answer)
    {
        answer.Validate();
        using var document = JsonDocument.Parse(baseSave);
        var payload = new GameSaveStateV12Questionnaire(document.RootElement,answer);
        return JsonSerializer.SerializeToUtf8Bytes(new GameSaveV12Questionnaire(GameSaveJson.Format,12,
            Compatibility,payload,Digest(payload)),GameSaveJson.Options);
    }
    internal static DecodedGameSave001 Decode(byte[] bytes, JsonElement root)
    {
        var state = root.GetProperty("state");
        GameSaveJson.Shape(state,"baseSave questionnaire");
        var baseSave = state.GetProperty("baseSave");
        GameSaveJson.Shape(baseSave,"format schemaVersion compatibility state integritySha256");
        GameSaveJson.Shape(state.GetProperty("questionnaire"),"first second third fourth");
        if (baseSave.GetProperty("schemaVersion").GetInt32() is <6 or >11)
            throw new InvalidDataException("V12 requires one V6–V11 campaign save.");
        var envelope = JsonSerializer.Deserialize<GameSaveV12Questionnaire>(bytes,GameSaveJson.Options);
        if (envelope?.State is not { Questionnaire:not null } payload || envelope.IntegritySha256 != Digest(payload))
            throw new InvalidDataException("Missing or invalid V12 questionnaire payload.");
        payload.Questionnaire.Validate();
        var decoded = GameSaveIdentityCodec001.Decode(JsonSerializer.SerializeToUtf8Bytes(payload.BaseSave,GameSaveJson.Options));
        if (decoded.CampaignBerries002 is null || decoded.Services is null)
            throw new InvalidDataException("The questionnaire requires its campaign services owner.");
        return decoded with { SchemaVersion=12, Questionnaire002=payload.Questionnaire };
    }
    private static string Digest(GameSaveStateV12Questionnaire payload) => Convert.ToHexString(
        SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(payload,GameSaveJson.Options)));
}
