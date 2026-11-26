using System.Text.Json;
using Emerald.Battle;

namespace Emerald.Application;

public sealed record SourceTrainerIntroduction002(
    string Symbol, string Name, string ClassSymbol, string ClassName, string FrontResource)
{
    private sealed record Document(int Schema, SourceTrainerIntroduction002[] Trainers,
        Dictionary<string, string> Text);
    private static readonly Document Data = Load();
    private static readonly IReadOnlyDictionary<string, SourceTrainerIntroduction002> Entries =
        Data.Trainers.Concat(ProjectTrainerCatalog.Trainers.Select(profile => new SourceTrainerIntroduction002(
            profile.Symbol, profile.Name, profile.ClassSymbol, profile.ClassName, profile.FrontResource)))
            .ToDictionary(profile => profile.Symbol, StringComparer.Ordinal);
    public string DisplayName => ClassName + " " + Name;
    public string Challenge => Data.Text["Challenge"].Replace("{B_TRAINER1_NAME_WITH_CLASS}", DisplayName,
        StringComparison.Ordinal);
    public string SendOut(string pokemonName) => Data.Text["SendOut"]
        .Replace("{B_TRAINER1_NAME_WITH_CLASS}", DisplayName, StringComparison.Ordinal)
        .Replace("{B_OPPONENT_MON1_NAME}", pokemonName, StringComparison.Ordinal);
    public static SourceTrainerIntroduction002? For(string? symbol) =>
        symbol is null ? null : Entries.GetValueOrDefault(symbol);

    private static Document Load()
    {
        using var stream = typeof(SourceTrainerIntroduction002).Assembly.GetManifestResourceStream(
            "Emerald.Application.Data.trainer-intro-002.json")
            ?? throw new InvalidDataException("Missing source trainer introduction.");
        var data = JsonSerializer.Deserialize<Document>(stream)
            ?? throw new InvalidDataException("Empty source trainer introduction.");
        if (data.Schema != 1 || data.Trainers.Length == 0 ||
            data.Trainers.DistinctBy(row => row.Symbol).Count() != data.Trainers.Length ||
            !data.Text.ContainsKey("Challenge") || !data.Text.ContainsKey("SendOut"))
            throw new InvalidDataException("Unreviewed source trainer introduction.");
        foreach (var row in data.Trainers)
        {
            if (row.Name != TrainerCatalog.GetComplete(row.Symbol).Name ||
                row.ClassSymbol != SourceTrainerRewards098.GetNormalSingle(row.Symbol).ClassSymbol ||
                !row.FrontResource.StartsWith("res://BattleAnimations003/", StringComparison.Ordinal) ||
                row.FrontResource.Contains("..", StringComparison.Ordinal))
                throw new InvalidDataException("Trainer introduction disagrees with its source profile.");
        }
        return data;
    }
}
