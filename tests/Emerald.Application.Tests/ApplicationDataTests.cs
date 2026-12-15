using System.Security.Cryptography;
using System.Text.Json;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class ApplicationDataTests
{
    [Fact]
    public void EmbeddedResourcesUseOneNamespaceAndReadableJson()
    {
        string[] names =
        [
            "ability-popup", "battle-appearance", "battle-faint",
            "battle-species", "bounce-presentation", "evolution-consumers-adults",
            "evolution-consumers-cocoons", "evolution-scene", "field-item-text",
            "front-frame-tracks", "knockout-reactions", "land-encounters",
            "move-relearner-ui", "pc-ui", "pokedex-habitat",
            "region-map-opening", "send-out", "storage-messages",
            "storage-release", "summary-metadata", "surf-attack",
            "trainer-intro", "wally-presentation", "water-encounters",
            "water-intro-presentation", "whiteout-reset", "whiteout-rules"
        ];
        var assembly = typeof(ApplicationData).Assembly;
        var resources = assembly.GetManifestResourceNames().Where(n => n.EndsWith(".json", StringComparison.Ordinal));
        Assert.Equal(names.Select(n => $"Emerald.Application.Data.{n}.json"), resources.Order(StringComparer.Ordinal));
        foreach (string name in names)
        {
            using var document = ApplicationData.Read<JsonDocument>(name + ".json");
            Assert.Equal(JsonValueKind.Object, document.RootElement.ValueKind);
        }
    }

    [Fact]
    public void BattleCatalogsPreserveReviewedAssetsAndOrdering()
    {
        // Public projections captured from 8f07b659d before joining the supplements.
        static string Digest(object rows) =>
            Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(rows)));

        Assert.Equal("EAB4769A9CE3E9FD50D4453A5EE75196234FD2D667897ADA4AFDF2DAB286A6B3",
            Digest(SourceBattleSpecies002.Original.Values));
        Assert.Equal("E2363884400DB432DF451D51AAC29A4216662CD56BEF485AFC5EA05942C56E8A",
            Digest(SourceBattleAppearance002.Original));
    }

    [Theory]
    [InlineData("evolution-consumers-cocoons.json")]
    [InlineData("evolution-consumers-adults.json")]
    public void EvolutionManifestsReferenceEmbeddedBattleCatalogs(string file)
    {
        using var manifest = ApplicationData.Read<JsonDocument>(file);
        var catalogs = manifest.RootElement.GetProperty("Catalogs");
        foreach (string name in new[] { "battle-species.json", "battle-appearance.json" })
        {
            using var stream = typeof(ApplicationData).Assembly.GetManifestResourceStream("Emerald.Application.Data." + name)!;
            Assert.Equal(catalogs.GetProperty(name).GetString(), Convert.ToHexString(SHA256.HashData(stream)), ignoreCase: true);
        }
    }
}
