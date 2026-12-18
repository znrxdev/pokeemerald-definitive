using Emerald.Content;
using Emerald.Forge.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class CampaignBuildTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("EmeraldCampaignBuild-").FullName;
    private string Output => Path.Combine(_root, InstalledNativeCampaign.DirectoryName);
    private string Recipe => Path.Combine(_root, "campaign.json");

    [Fact]
    public void StagePreservesReplacementOffsetsAndConditionalPortals()
    {
        var replacement = new NativeCampaignConnection("MAP_TOWN", "MAP_OLD", NativeFacing.Left, -4);
        var connection = new NativeCampaignConnection("MAP_TOWN", "MAP_ROAD", NativeFacing.Left, -50);
        var portal = new NativeCampaignWarp(new("MAP_OLD", new(2, 1)), new("MAP_ROAD", new(1, 2)))
        {
            Condition = new("road", "progress", 1)
        };
        File.WriteAllBytes(Recipe, NativeContentFiles.Encode(new
        {
            schemaVersion = 1,
            projects = new[] { Project("road", "MAP_ROAD") },
            replacedConnections = new[] { replacement },
            connections = new[] { connection },
            warps = new[] { portal }
        }));

        CampaignBuild.Stage(Recipe, Output);
        var manifest = Read().Manifest;
        Assert.Equal(replacement, Assert.Single(manifest.ReplacedConnections));
        Assert.Equal(connection, Assert.Single(manifest.Connections));
        Assert.Equal(portal, Assert.Single(manifest.Warps));
    }

    [Fact]
    public void StageCompilesOnlyListedProjectsInOrderAndPreservesOriginalPngBytes()
    {
        string town = Project("town", "MAP_TOWN", "Town");
        string road = Project("road", "MAP_ROAD");
        Project("unlisted", "MAP_OTHER");
        WriteRecipe(town, road);
        string manifest = CampaignBuild.Stage(Recipe, Output);
        Assert.Equal(Path.Combine(Output, InstalledNativeCampaign.ManifestName), manifest);
        var campaign = Read();
        Assert.Equal(["town", "road"], campaign.Packages.Select(package => package.Project.Id));
        Assert.Equal("MAP_TOWN", Assert.Single(campaign.Manifest.Packages[0].AdaptMaps));
        Assert.Empty(campaign.Manifest.Packages[1].AdaptMaps);
        Assert.Null(campaign.Packages[0].Project.Authoring);
        Assert.NotNull(ForgeWorkspace.Open(Path.Combine(_root, town)).Project.Authoring);
        Assert.Equal(File.ReadAllBytes(Path.Combine(_root, "maps", "town", "tiles.png")),
            campaign.Packages[0].ReadAsset("tiles.png"));
        Assert.Empty(Directory.GetFiles(Output, "project.json", SearchOption.AllDirectories));
        Assert.Empty(Directory.GetFiles(Output, "*.png", SearchOption.AllDirectories));
        Assert.False(Directory.Exists(Path.Combine(Output, "unlisted")));

        byte[] original = File.ReadAllBytes(manifest);
        CampaignBuild.Stage(Recipe, Output);
        Assert.Equal(original, File.ReadAllBytes(manifest));
    }

    [Fact]
    public void RebuildRemovesTheRetiredPackageAndSupersededImage()
    {
        string town = Project("town", "MAP_TOWN");
        WriteRecipe(town, Project("road", "MAP_ROAD"));
        CampaignBuild.Stage(Recipe, Output);
        string folder = Path.Combine(Output, "town", "assets");
        string first = Assert.Single(Directory.GetFiles(folder));
        Assert.EndsWith(".png.bytes", first);

        WriteRecipe(town);
        byte[] image = ForgePng.Write(new(16, 16, Enumerable.Repeat((byte)255, 16 * 16 * 4).ToArray()));
        File.WriteAllBytes(Path.Combine(_root, "maps", "town", "tiles.png"), image);
        CampaignBuild.Stage(Recipe, Output);
        Assert.False(Directory.Exists(Path.Combine(Output, "road")));
        Assert.False(File.Exists(first));
        Assert.Equal(image, Assert.Single(Read().Packages).ReadAsset("tiles.png"));
    }

    [Fact]
    public void RefusesToRemoveUnrelatedFilesInAValidStagingDirectory()
    {
        WriteRecipe(Project("town", "MAP_TOWN"));
        CampaignBuild.Stage(Recipe, Output);
        string notes = Path.Combine(Output, "town", "assets", "notes.txt");
        File.WriteAllText(notes, "Keep these notes.");
        Assert.Throws<IOException>(() => CampaignBuild.Stage(Recipe, Output));
        Assert.Equal("Keep these notes.", File.ReadAllText(notes));
        Assert.Single(Read().Packages);
    }

    [Theory]
    [InlineData("duplicate-project")]
    [InlineData("duplicate-map")]
    [InlineData("outside")]
    [InlineData("invalid-image")]
    [InlineData("empty")]
    [InlineData("version")]
    public void RejectedBuildLeavesThePreviousCampaignReadable(string failure)
    {
        string town = Project("town", "MAP_TOWN");
        WriteRecipe(town);
        string manifest = CampaignBuild.Stage(Recipe, Output);
        byte[] original = File.ReadAllBytes(manifest);
        switch (failure)
        {
            case "duplicate-project":
                WriteRecipe(town, town);
                break;
            case "duplicate-map":
                WriteRecipe(town, Project("road", "MAP_TOWN"));
                break;
            case "outside":
                WriteRecipe("../project.json");
                break;
            case "invalid-image":
                File.WriteAllBytes(Path.Combine(_root, "maps", "town", "tiles.png"), [1]);
                break;
            case "empty":
                WriteRecipe();
                break;
            case "version":
                File.WriteAllText(Recipe, """{"schemaVersion":2,"projects":["maps/town/project.json"]}""");
                break;
        }
        Action stage = () => CampaignBuild.Stage(Recipe, Output);
        if (failure == "invalid-image")
            Assert.Throws<NativeContentException>(stage);
        else
            Assert.Throws<InvalidDataException>(stage);
        Assert.Equal(original, File.ReadAllBytes(manifest));
        Assert.Single(Read().Packages);
        Assert.Empty(Directory.EnumerateDirectories(_root, ".forge-stage-*"));
    }

    private InstalledNativeCampaign Read() => InstalledNativeCampaign.Open((path, limit) =>
        NativeContentFiles.Read(Path.Combine(Output, path.EndsWith(".png", StringComparison.Ordinal)
            ? path + ".bytes" : path), limit));

    private void WriteRecipe(params string[] projects) =>
        File.WriteAllBytes(Recipe, NativeContentFiles.Encode(new { schemaVersion = 1, projects }));

    private string Project(string id, string mapId, string? campaignBase = null)
    {
        string directory = Directory.CreateDirectory(Path.Combine(_root, "maps", id)).FullName;
        File.WriteAllBytes(Path.Combine(directory, "tiles.png"), ForgePng.Write(new(16, 16, new byte[16 * 16 * 4])));
        var map = new NativeMap(mapId, "Sample", 5, 5, "tiles", new(2, 2), new NativeTerrain[25],
            [new("base", false, Enumerable.Repeat<string?>("floor", 25).ToArray())]) { CampaignBase = campaignBase };
        var project = new NativeProject(1, id, "Example",
            [new("tiles", "tiles.png", "Test fixture", [new("floor", 0, 0)])], [map])
        {
            Authoring = new(1, [], [])
        };
        ForgeWorkspace.Save(Path.Combine(directory, "project.json"), project, "");
        return $"maps/{id}/project.json";
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);
}
