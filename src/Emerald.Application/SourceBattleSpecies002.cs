using System.Collections.ObjectModel;
using System.Text.Json;
using Emerald.Core;

namespace Emerald.Application;

public sealed record SourceBattleSpeciesAsset002(ushort Species, string Symbol, string FrontResource,
    string BackResource, string CryResource, string FrontSha256, string BackSha256, string CrySha256)
{
    public string? FemaleFrontResource { get; init; }
    public string? FemaleBackResource { get; init; }
    public string? FemaleFrontSha256 { get; init; }
    public string? FemaleBackSha256 { get; init; }
}

/// <summary>Reviewed original resources shared by Battle, capture, Summary, PC and normal cries.</summary>
public static class SourceBattleSpecies002
{
    private sealed record Document(int Schema, SourceBattleSpeciesAsset002[] Species);

    public static IReadOnlyDictionary<ushort, SourceBattleSpeciesAsset002> Original { get; } = new ReadOnlyDictionary<ushort, SourceBattleSpeciesAsset002>(
        Load("battle-species-002.json").Concat(Load("battle-water-species-002.json"))
            .Concat(Load("battle-evolution-species-105.json")).Concat(Load("battle-evolution-species-107.json")).ToDictionary(s => s.Species));

    public sealed record OpponentArt(int NationalNumber, int FrontYOffset);

    // Opponent-only use of the Pokédex's original front and cry. The offset is
    // the GBA frontPicYOffset from the reviewed species graphics configuration.
    public static IReadOnlyDictionary<SpeciesId, OpponentArt> ProjectOpponentArt { get; } =
        new ReadOnlyDictionary<SpeciesId, OpponentArt>(new Dictionary<SpeciesId, OpponentArt>
        {
            [SpeciesId.Nosepass] = new(299, 12),
        });

    private static SourceBattleSpeciesAsset002[] Load(string file)
    {
        using var stream = typeof(SourceBattleSpecies002).Assembly.GetManifestResourceStream("Emerald.Application.Data." + file)
            ?? throw new InvalidDataException("Source battle species resources are absent: " + file);
        var data = JsonSerializer.Deserialize<Document>(stream) ?? throw new InvalidDataException("Empty species resources: " + file);
        if (data.Schema != 1 || data.Species.Length == 0 || data.Species.Any(s => s.Species == 0
            || !s.Symbol.StartsWith("SPECIES_", StringComparison.Ordinal)
            || !Resource(s.FrontResource, s.FrontSha256) || !Resource(s.BackResource, s.BackSha256)
            || !Resource(s.CryResource, s.CrySha256)
            || (s.FemaleFrontResource, s.FemaleBackResource, s.FemaleFrontSha256, s.FemaleBackSha256)
                is not (null, null, null, null)
                && (!Resource(s.FemaleFrontResource, s.FemaleFrontSha256) || !Resource(s.FemaleBackResource, s.FemaleBackSha256))))
            throw new InvalidDataException("Invalid source battle resources: " + file);
        return data.Species;
    }

    private static bool Resource(string? path, string? sha256) =>
        path is not null && path.StartsWith("res://", StringComparison.Ordinal)
            && sha256 is { Length: 64 } && sha256.All(char.IsAsciiHexDigit);

    public static SourceBattleSpeciesAsset002? Find(SpeciesId species) => Original.GetValueOrDefault((ushort)species);

    public static string ArtKey(SpeciesId species)
    {
        if (Enum.IsDefined(species)) return species.ToString().ToLowerInvariant();
        if (Find(species) is { } asset) return asset.Symbol["SPECIES_".Length..].ToLowerInvariant();
        if (SpeciesCatalog.TryGetMetadata((ushort)species, out var metadata))
            return metadata.Identifier.ToLowerInvariant();
        throw new NotSupportedException($"No verified original art identity for species {(ushort)species}.");
    }

    public static string PortraitKey(SpeciesId species, BattleDisplayGender001 gender, bool shiny)
    {
        string variant = gender == BattleDisplayGender001.Female && Find(species)?.FemaleFrontResource is not null ? "-female" : "";
        return $"portrait-{ArtKey(species)}{variant}-shiny{(shiny ? 1 : 0)}";
    }
}
