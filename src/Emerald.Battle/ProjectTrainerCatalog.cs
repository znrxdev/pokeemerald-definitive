using System.Collections.ObjectModel;
using System.Text.Json;
using Emerald.Core;

namespace Emerald.Battle;

public sealed record ProjectTrainerMember(ushort Species, byte Level, int[] Ivs, byte Nature, byte AbilitySlot,
    MoveId[]? Moves = null);

public sealed record ProjectTrainerProfile(string Symbol, ushort Id, string Name, string ClassName,
    string ClassSymbol, uint ClassMoney, string FrontResource, ProjectTrainerMember[] Members)
{
    public string DefeatFlag => "FLAG_PROJECT_TRAINER_" + Symbol["TRAINER_PROJECT_".Length..];
}

/// <summary>Authored encounters using the shared campaign trainer session and stable battle seeds.</summary>
public static class ProjectTrainerCatalog
{
    private sealed record Document(int Schema, ProjectTrainerProfile[] Trainers);
    private static readonly IReadOnlyDictionary<string, ProjectTrainerProfile> Entries = Load();

    public static IReadOnlyCollection<ProjectTrainerProfile> Trainers => Entries.Values.ToArray();
    public static ProjectTrainerProfile? Find(string? symbol) => symbol is null ? null : Entries.GetValueOrDefault(symbol);

    internal static ValidatedTrainerMetadata? Metadata(string symbol) => Find(symbol) is { } profile
        ? new(profile.Symbol, profile.Name, profile.ClassName, "AI_FLAG_CHECK_BAD_MOVE | AI_FLAG_TRY_TO_FAINT | AI_FLAG_CHECK_VIABILITY", false,
            profile.Members.Select(member => new ValidatedTrainerMonMetadata(
                SpeciesCatalog.Get((SpeciesId)member.Species).Name, member.Species, member.Level,
                (member.Moves ?? SourceProgressionRules067.InitialMoves((SpeciesId)member.Species, member.Level))
                    .Select(move => MoveCatalog.Get(move).Name).ToArray())).ToArray())
        : null;

    private static IReadOnlyDictionary<string, ProjectTrainerProfile> Load()
    {
        using var stream = typeof(ProjectTrainerCatalog).Assembly.GetManifestResourceStream("Emerald.Battle.Data.project-trainers.json")
            ?? throw new InvalidDataException("Missing project trainer catalog.");
        var data = JsonSerializer.Deserialize<Document>(stream)
            ?? throw new InvalidDataException("Empty project trainer catalog.");
        if (data.Schema != 1 || data.Trainers.Length == 0 ||
            data.Trainers.Select(trainer => trainer.Id).Distinct().Count() != data.Trainers.Length)
            throw new InvalidDataException("Invalid project trainer identifiers.");
        foreach (var profile in data.Trainers)
        {
            if (profile.Id < 0x8000 || !profile.Symbol.StartsWith("TRAINER_PROJECT_", StringComparison.Ordinal) ||
                profile.Symbol.Length <= "TRAINER_PROJECT_".Length ||
                profile.Symbol.Any(character => character != '_' && !char.IsAsciiLetterUpper(character) && !char.IsAsciiDigit(character)) ||
                string.IsNullOrWhiteSpace(profile.Name) || string.IsNullOrWhiteSpace(profile.ClassName) ||
                !profile.ClassSymbol.StartsWith("TRAINER_CLASS_PROJECT_", StringComparison.Ordinal) ||
                profile.ClassMoney is 0 or > 100 ||
                !profile.FrontResource.StartsWith("res://BattleAnimations003/", StringComparison.Ordinal) ||
                !profile.FrontResource.EndsWith(".png", StringComparison.Ordinal) ||
                profile.FrontResource.Contains("..", StringComparison.Ordinal) ||
                profile.Members.Length is < 1 or > 6 ||
                profile.Members.Any(member => member.Level is < 1 or > 100 || member.Nature != 0 ||
                    member.AbilitySlot != 0 || member.Ivs.Length != 6 || member.Ivs.Any(iv => iv is < 0 or > 31)))
                throw new InvalidDataException("Invalid project trainer profile: " + profile.Symbol);
            foreach (var member in profile.Members)
            {
                if (member.Moves is not { } moves) continue;
                var learned = SourceProgressionRules067.Learnset((SpeciesId)member.Species)
                    .Where(move => move.Level <= member.Level).Select(move => move.Move).ToHashSet();
                if (moves.Length is < 1 or > 4 || moves.Distinct().Count() != moves.Length ||
                    moves.Any(move => !learned.Contains(move)))
                    throw new InvalidDataException("Unlearnable project trainer move: " + profile.Symbol);
                foreach (var move in moves) _ = MoveCatalog.Get(move);
            }
        }
        return new ReadOnlyDictionary<string, ProjectTrainerProfile>(
            data.Trainers.ToDictionary(profile => profile.Symbol, StringComparer.Ordinal));
    }
}
