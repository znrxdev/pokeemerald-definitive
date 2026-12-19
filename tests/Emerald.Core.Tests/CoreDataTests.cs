using System.Security.Cryptography;
using System.Text.Json;
using Emerald.Core;

namespace Emerald.Core.Tests;

public sealed class CoreDataTests
{
    [Fact]
    public void AllEmbeddedCatalogsHaveOneLogicalNameAndReadableJson()
    {
        string[] names =
        [
            "bag-pockets", "berry-items", "berry-rules", "campaign-shop-catalog", "daily-calendar-rules",
            "daily-trends-rules", "easy-chat-catalog", "evolution-rules", "hoenn-dewford-species", "hoenn-route104-species",
            "items-metadata", "move-machines", "pokedex-catalog", "pokerus-rules", "questionnaire-rules", "species-facts",
            "species-metadata", "storage-rules", "television-rules", "wild-species"
        ];
        var assembly = typeof(SpeciesCatalog).Assembly;
        var resources = assembly.GetManifestResourceNames().Where(n => n.EndsWith(".json", StringComparison.Ordinal));
        Assert.Equal(names.Select(n => $"Emerald.Core.Data.{n}.json"), resources.Order(StringComparer.Ordinal));
        foreach (var name in resources)
        {
            using var stream = assembly.GetManifestResourceStream(name)!;
            using var json = JsonDocument.Parse(stream);
            Assert.Equal(JsonValueKind.Object, json.RootElement.ValueKind);
        }
    }

    [Fact]
    public void TrainerProfilesRequireBothProgressionAndAcquisitionData()
    {
        Assert.True(SpeciesCatalog.TryGetMetadata(307, out var meditite));
        Assert.Equal(56, meditite.ExperienceYield);
        Assert.Equal(180, meditite.CatchRate);
        Assert.Equal(61, SpeciesCatalog.Get((SpeciesId)66).ExperienceYield);
        Assert.Equal(47, SpeciesCatalog.Get((SpeciesId)296).ExperienceYield);
        Assert.Contains(EvolutionRules.Learnset((SpeciesId)66)!, move => move.Level == 12 && move.MoveId == 490);
        Assert.Contains(EvolutionRules.Learnset((SpeciesId)296)!, move => move.Level == 13 && move.MoveId == 395);
    }

    [Fact]
    public void SelectionAndEncounterPriorityMatchThePreviousRelease()
    {
        // Fingerprints of the public projections in fd6ae873b, including move and species order.
        static string Digest(object rows) => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(rows)));
        Assert.Equal(218, CompleteSpeciesCatalog.ValidatedSpeciesCount);
        Assert.Equal(18, SpeciesCatalog.ValidatedSpeciesCount);
        Assert.Equal(164, SpeciesCatalog.ValidatedLearnsetEntryCount);
        Assert.Equal("A25D4129565BFB05FCA16BA14AD82414BB97614D175E6D14175866D20443A900",
            Digest(CompleteSpeciesCatalog.ValidatedMetadata.Values));
        Assert.Equal("75F92C6C7116ED4E92510C13FCDE0C3A9E31E76C44FFD17D38371EAB3642E870",
            Digest(SpeciesCatalog.ValidatedMetadata.Values));
        var effective = new List<ValidatedSpeciesMetadata>();
        for (int id = 0; id <= ushort.MaxValue; id++)
            if (SpeciesCatalog.TryGetMetadata((ushort)id, out var row)) effective.Add(row);
        Assert.Equal(48, effective.Count);
        Assert.Equal(3, effective.RemoveAll(row => row.Id is 66 or 296 or 307));
        Assert.Equal("E7EF4477E68F798C18288CA2550C94706421383F25945A0D145B3E93A1DDDE39", Digest(effective));
        Assert.Equal("5EF360CDB0EC4429FF171A5B01E80D60A94691AE2C48896E9A722FE6A58EE323",
            Digest(Enum.GetValues<SpeciesId>().Select(SpeciesCatalog.Get)));
        Assert.False(SpeciesCatalog.TryGetMetadata(1, out _));
        Assert.True(CompleteSpeciesCatalog.TryGet(1, out _));
        Assert.True(SpeciesCatalog.TryGetMetadata(280, out var wild));
        Assert.Equal(new[] { "TYPE_PSYCHIC", "RALTS_FAMILY_TYPE2" }, wild.Types);
        Assert.Equal(new[] { PokemonType.Psychic, PokemonType.Fairy }, SpeciesCatalog.Get(SpeciesId.Ralts).Types);
    }
}
