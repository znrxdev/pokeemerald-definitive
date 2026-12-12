using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Emerald.MapImport;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class HistoricalCampaignTests
{
    private const string Girl = "OldaleTown_EventScript_Girl";
    private const string Greeting = "OldaleTown_Text_SavingMyProgress";
    private const string Movement = "OldaleTown_EventScript_BlockedPath";

    private static byte[] Read(string file) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "HistoricalCampaign", file));

    private static HistoricalCampaign ModifyManifest(Action<JsonNode> edit)
    {
        var manifest = JsonNode.Parse(Read(HistoricalCampaign.ManifestName))!;
        edit(manifest);
        return HistoricalCampaign.Load(file => file == HistoricalCampaign.ManifestName
            ? JsonSerializer.SerializeToUtf8Bytes(manifest)
            : Read(file));
    }

    [Fact]
    public void PublishedManifestPreservesThePreviousOrderAndWinningDefinitions()
    {
        var names = new List<string>();
        var history = HistoricalCampaign.Load(file =>
        {
            names.Add(file);
            return Read(file);
        });
        Assert.Equal(48, history.Bundles.Length);
        Assert.Equal(14, history.Scripts.Length);
        Assert.Equal(220, history.Merged.Events.Length);
        Assert.Equal(317, history.Merged.Dialogues.Length);
        Assert.Equal(58, names.Distinct().Count());
        Assert.Equal(names.Count, names.Distinct().Count());
        Assert.DoesNotContain("oldale-lifecycle-001.json", names);
        Assert.DoesNotContain("trainer-events-098-r1.json", names);

        // La huella conserva el orden anterior sin duplicar la lista de archivos de producción.
        string order = string.Join('\n', names.Skip(1).SkipLast(1));
        string hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(order)));
        Assert.Equal("434786977CCAC5E4D2510FF2AED5955EFB17C64749597148D0FF99C1361C393A", hash);
        var previousEvents = history.Bundles.SelectMany(bundle => bundle.Events).GroupBy(entry => entry.Id).Select(g => g.Last());
        var previousDialogues = history.Bundles.SelectMany(bundle => bundle.Dialogues).GroupBy(entry => entry.Id).Select(g => g.Last());
        Assert.Equal(previousEvents, history.Merged.Events);
        Assert.Equal(previousDialogues, history.Merged.Dialogues);
        Assert.NotNull(history.CreateCatalog().GetExecutable(Movement));
    }

    [Fact]
    public void EveryReviewedScriptCanBePreparedWithoutStartingAnEvent()
    {
        var history = HistoricalCampaign.Load(Read);
        var catalog = history.CreateCatalog();
        foreach (var entry in history.Merged.Events)
        {
            if (entry.BlockReason is not null)
            {
                var error = Assert.Throws<NotSupportedException>(() => catalog.PrepareScript(entry.Id));
                Assert.Equal(entry.BlockReason, error.Message);
                continue;
            }
            var program = catalog.PrepareScript(entry.Id);
            Assert.Equal(entry.Id, program.Label);
            Assert.Same(program, catalog.PrepareScript(entry.Id));
        }
    }

    [Fact]
    public void ServiceBindingsPreserveRustboroAndRejectUnintentionalOverrides()
    {
        static WorldMap Map(string name) => ImportedWorldAdapter.Adapt(JsonSerializer.Deserialize<ImportedMap>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "WestWorld", name)))!);

        var history = HistoricalCampaign.Load(Read);
        var maps = new WorldMapCatalogue([Map("RustboroCenter.json"), Map("RustboroCity.json")]);
        var centers = ProjectPokemonCenters.Bind(maps, history.CenterBindings, history.Bundles);
        var maintenance = PokemonCenterMaintenance001.Content();
        var catalog = history.CreateCatalog(centers.Bundle, maintenance);
        foreach (var entry in centers.Bundle.Events.Concat(maintenance.Events))
            Assert.Equal(entry.Id, catalog.GetExecutable(entry.Id).Label);
        Assert.Throws<InvalidDataException>(() => history.CreateCatalog(centers.Bundle, centers.Bundle));
        Assert.Throws<InvalidDataException>(() => history.CreateCatalog(maintenance, maintenance));
    }

    [Fact]
    public void ResourceOrderAndHashChecksRejectMissingFilesAndCorruptionButAllowWindowsLineEndings()
    {
        const string file = "source-events.json";
        var history = HistoricalCampaign.Load(name => Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(Read(name)).ReplaceLineEndings("\n")));
        Assert.Contains(history.Merged.Events, entry => entry.Id == Girl);
        var missing = Assert.Throws<InvalidDataException>(() =>
            HistoricalCampaign.Load(name => name == file ? throw new FileNotFoundException() : Read(name)));
        Assert.Contains(file, missing.Message);
        var damaged = Assert.Throws<InvalidDataException>(() =>
            HistoricalCampaign.Load(name => name == file ? [.. Read(name), (byte)' '] : Read(name)));
        Assert.Contains(file, damaged.Message);
        Assert.Contains("SHA-256", damaged.Message);

        Assert.Throws<InvalidDataException>(() => ModifyManifest(root => root["schemaVersion"] = 2));
        Assert.Throws<InvalidDataException>(() => ModifyManifest(root => root["bundles"]![0]!["file"] = "../other.json"));
        Assert.Throws<InvalidDataException>(() => ModifyManifest(root => root["bundles"]![1]!["file"] = file));
    }

    [Fact]
    public void OverridesMustNameTheExactEntryAndPriorResource()
    {
        var missing = Assert.Throws<InvalidDataException>(() =>
            ModifyManifest(root => root["bundles"]![2]!["replacesEvents"]!.AsObject().Remove(Movement)));
        Assert.Contains(Movement, missing.Message);
        Assert.Contains("source-events.json", missing.Message);
        Assert.Contains("movement-events-057.json", missing.Message);
        Assert.Throws<InvalidDataException>(() =>
            ModifyManifest(root => root["bundles"]![2]!["replacesEvents"]![Movement] = "other.json"));
        Assert.Throws<InvalidDataException>(() =>
            ModifyManifest(root => root["bundles"]![2]!["replacesDialogues"]!["unknown"] = "source-events.json"));
        Assert.Throws<InvalidDataException>(() => ModifyManifest(root =>
            root["scripts"]![0]!["pendingConditions"]!.AsArray().Clear()));
    }

    [Fact]
    public void PreparedExecutablesNeverCacheThePlayersCurrentFlagsOrContext()
    {
        var catalog = HistoricalCampaign.Load(Read).CreateCatalog();
        var outside = new WorldState("MAP_PETALBURG_CITY", 5, 5);
        var atHome = new WorldState("MAP_LITTLEROOT_TOWN_BRENDANS_HOUSE_1F", 5, 5);
        const string television = "EventScript_TV";
        var program = catalog.PrepareScript(television);
        Assert.Throws<NotSupportedException>(() => catalog.GetExecutable(television));
        Assert.Same(program, catalog.GetExecutable(television, outside));
        Assert.Throws<NotSupportedException>(() => catalog.GetExecutable(television, atHome));
        outside.SetFlag("FLAG_SYS_TV_START");
        Assert.Same(program, catalog.PrepareScript(television));
        Assert.Throws<NotSupportedException>(() => catalog.GetExecutable(television, outside));
        outside.ClearFlag("FLAG_SYS_TV_START");
        Assert.Same(program, catalog.GetExecutable(television, outside));
        Assert.Same(catalog.GetExecutable(Girl), catalog.GetExecutable(Girl));
    }

    [Fact]
    public void EditingDialogueKeepsSourceIdentityAndDoesNotChangeExistingSessions()
    {
        var catalog = HistoricalCampaign.Load(Read).CreateCatalog();
        var entry = catalog.Dialogue(Greeting);
        var original = catalog.GetExecutable(Girl);
        Assert.Same(catalog, catalog.WithDialogueText(new Dictionary<string, string> { [Greeting] = entry.RawText }));
        var changed = catalog.WithDialogueText(new Dictionary<string, string> { [Greeting] = "Hi, {PLAYER}!\nHere.\\pLook.\\lAgain." });
        var edited = changed.Dialogue(Greeting);
        Assert.Equal(@"Hi, {PLAYER}!\nHere.\pLook.\lAgain.", edited.RawText);
        Assert.Equal("Hi, {PLAYER}!\nHere.\fLook.\u001BAgain.", edited.DisplayText);
        Assert.Equal([@"\n", @"\p", @"\l"], edited.Controls);
        Assert.Equal(entry.SourcePath, edited.SourcePath);
        Assert.Equal(entry.SourceSha256, edited.SourceSha256);
        Assert.Equal(original.Operations, changed.GetExecutable(Girl).Operations);
        Assert.Same(entry, catalog.Dialogue(Greeting));
        Assert.Throws<InvalidDataException>(() => catalog.WithDialogueText(new Dictionary<string, string> { ["unknown"] = "Hi" }));
        Assert.Throws<NotSupportedException>(() => catalog.WithDialogueText(new Dictionary<string, string> { [Greeting] = "{UNKNOWN}" }));
        Assert.Throws<NotSupportedException>(() => catalog.WithDialogueText(new Dictionary<string, string> { [Greeting] = @"Stop\z" }));
    }
}
