using Emerald.Core;

namespace Emerald.Application;

/// <summary>Four source-packed word IDs committed by the profile editor.</summary>
public sealed record EasyChatProfile(ushort First, ushort Second, ushort Third, ushort Fourth)
{
    internal ushort[] Words() => [First, Second, Third, Fourth];

    internal const string ProfileFlag = "FLAG_SYS_CHAT_USED";

    internal static EasyChatProfile FromPhrase(IReadOnlyList<ushort> words)
    {
        if (words.Count != 4) throw new InvalidDataException("Expected four Easy Chat profile slots.");
        var profile = new EasyChatProfile(words[0], words[1], words[2], words[3]);
        profile.Validate();
        return profile;
    }

    internal void Validate()
    {
        var words = Words();
        if (words.All(id => id == EasyChatCatalog.EmptyWord) ||
            words.Any(id => id != EasyChatCatalog.EmptyWord && !EasyChatCatalog.Original.Words.ContainsKey(id)))
            throw new InvalidDataException("Invalid confirmed Easy Chat profile.");
    }
}

public sealed record QuestionnaireAnswer(ushort First, ushort Second, ushort Third, ushort Fourth)
{
    internal ushort[] Words() => [First, Second, Third, Fourth];
    internal void Validate()
    {
        if (Words().Any(id => id != EasyChatCatalog.EmptyWord &&
                !EasyChatCatalog.Original.Words.ContainsKey(id)))
            throw new InvalidDataException("The questionnaire contains an unknown source word.");
    }
    internal static QuestionnaireAnswer FromPhrase(IReadOnlyList<ushort> words)
    {
        if (words.Count != 4) throw new InvalidDataException("Expected four questionnaire words.");
        var answer = new QuestionnaireAnswer(words[0],words[1],words[2],words[3]);
        answer.Validate();
        return answer;
    }
}
