using System.Text.Json;
using Emerald.Content;
using Emerald.Forge.Core;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class OldaleCampaignTests
{
    private const string Town = "MAP_OLDALE_TOWN";
    private const string Girl = "OldaleTown_EventScript_Girl";
    private const string Greeting = "OldaleTown_Text_SavingMyProgress";

    // Los atlas se generan localmente. Un checkout nuevo debe poder usar los recursos
    // integrados sin depender de la caché de Godot ni de la ruta del propietario.
    private static string Checkout()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "content", "authored", "hoenn.json")))
                return directory.FullName;
        }
        throw new DirectoryNotFoundException("Run the Oldale integration tests from a complete checkout.");
    }

    private static readonly string Root = Checkout();
    private static readonly string Editable = Path.Combine(Root, "content", "authored", "maps", "OldaleCampaign", "project.json");
    private static readonly NativeProject Project = ForgeWorkspace.Open(Editable).Project;
    private static readonly WorldMap[] Sources = Project.Maps
        .Select(map => PokemonCenterMaintenance001.Apply(LegacyWorkspace.Open(Root, map.CampaignBase!).World)).ToArray();
    private static readonly EventContentCatalog Events = HistoricalCampaign.Load(
        name => File.ReadAllBytes(Path.Combine(Root, "src", "Emerald.Godot", "Events", name))).CreateCatalog();

    private static NativeTraversalContent Adapt(NativeProject project) =>
        NativeWorldAdapter.Adapt(project, new string('0', 64), Sources, Events, scopeProgressToPackage: true);

    [Fact]
    public void TownAndInteriorsPreservePublishedNavigationActorsAndScriptBindings()
    {
        var adapted = Adapt(Project);
        Assert.Equal(5, adapted.Maps.Maps.Count);
        Assert.Equal(14, Project.Maps.Sum(map => map.Actors.Length));
        Assert.Equal(7, Project.Maps.SelectMany(map => map.Events).Count(entry => entry.CampaignDialogue is not null));
        foreach (var source in Sources)
        {
            var map = Assert.IsType<WorldMap>(adapted.Maps.Find(source.Id));
            Assert.Equal(source.Name, map.Name);
            Assert.Equal(Project.Id, map.AdaptedByPackage);
            Assert.Same(source.Cells, map.Cells);
            Assert.Equal(source.Connections.ToArray(), map.Connections.ToArray());
            Assert.Equal(source.CoordEvents.ToArray(), map.CoordEvents.ToArray());
            Assert.Equal(source.Warps.ToArray(), map.Warps.ToArray());
            Assert.Equal(source.OriginalHeaderJson, map.OriginalHeaderJson);
            using var header = JsonDocument.Parse(source.OriginalHeaderJson);
            Assert.Equal(header.RootElement.GetProperty("music").GetString(), map.AuthoredMusic);
            Assert.Equal(source.Objects.Count, map.Objects.Count);
            foreach (var (original, actor) in source.Objects.Zip(map.Objects))
            {
                using var raw = JsonDocument.Parse(original.RawJson);
                if (actor.LocalId == PokemonCenterMaintenance001.LocalId)
                {
                    Assert.Equal(original, actor);
                    continue;
                }
                string script = raw.RootElement.GetProperty("script").GetString()!;
                Assert.Equal(script, actor.AuthoredScript);
                Assert.Equal(SourceNpcFacing002.InitialFacing(original.MovementType), actor.AuthoredFacing);
                Assert.Equal(original, actor with { AuthoredFacing = null, AuthoredScript = null });
                Assert.Equal(Events.PrepareScript(script).Operations, adapted.Events.PrepareScript(script).Operations);
            }
        }
        var center = adapted.Maps.Find(Town + "_POKEMON_CENTER_1F")!;
        Assert.Contains(center.Objects, actor => actor.LocalId == PokemonCenterMaintenance001.LocalId);
        Assert.Equal(Town + "_POKEMON_CENTER_2F", center.Warps[2].DestinationMap);
    }

    [Fact]
    public void StudioEditChangesOnlyTheRequestedDialogueAndDoesNotWriteTheSource()
    {
        const string replacement = "I saved my progress here in OLDALE TOWN.";
        var edited = ForgeWorkspace.SetDialogue(Project, Town, Girl, "0", replacement);
        var adapted = Adapt(edited);
        Assert.Equal(replacement, adapted.Events.Dialogue(Greeting).RawText);
        Assert.NotEqual(replacement, Events.Dialogue(Greeting).RawText);
        Assert.Equal(Events.GetExecutable(Girl).Operations, adapted.Events.GetExecutable(Girl).Operations);
        Assert.Equal(Events.Dialogue(Greeting), Adapt(Project).Events.Dialogue(Greeting));
    }

    [Theory]
    [InlineData("OldaleTown_Mart_EventScript_Woman", "FLAG_ADVENTURE_STARTED")]
    [InlineData("OldaleTown_EventScript_FootprintsMan", "FLAG_ADVENTURE_STARTED")]
    [InlineData("OldaleTown_PokemonCenter_1F_EventScript_Girl", "FLAG_SYS_POKEDEX_GET")]
    public void ConditionalRepliesReadTheExistingStoryFlagAndReturnControl(string script, string flag)
    {
        var map = Project.Maps.Single(area => area.Events.Any(entry => entry.Id == script));
        var entry = map.Events.Single(item => item.Id == script);
        var actor = map.Actors.Single(item => item.Event == script);
        var original = Events.PrepareScript(script);
        var branch = Assert.IsType<NativeConditionalDialogue>(NativeWorldAdapter.ConditionalConversation(original, Events));
        Assert.Equal(flag, branch.Flag);
        var edited = ForgeWorkspace.PutEvent(Project, map.Id, entry with
        {
            ConditionalDialogue = branch with { Before = "Before.", After = "After." }
        });
        var adapted = Adapt(edited);
        Assert.Equal(original.Operations, adapted.Events.PrepareScript(script).Operations);
        var world = new WorldState(map.Id, (ushort)actor.At.X, (ushort)(actor.At.Y + 1), Facing.Up, adapted.Maps);
        var objects = new NativeObjectRegistry();
        var npc = adapted.Maps.Find(map.Id)!.Objects.Single(obj => obj.LocalId == actor.Id);
        objects.EnterMap(map.Id, world, [new(map.Id, actor.Id, npc.GraphicsId, npc.X, npc.Y, Facing.Down,
            npc.MovementType, script, "", "source", npc.Flag)]);
        var events = new WorldEventSession(world, objects, adapted.Events, ApplicationGameState.Empty(1));
        int tick = 0;
        Check("Before.", "before");
        world.SetFlag(flag);
        Check("After.", "after");

        void Check(string expected, string branchName)
        {
            events.Tick(++tick, null);
            var result = events.Interact(avatarBusy: false);
            Assert.True(result.Accepted, result.Reason);
            Assert.Equal(expected, events.Snapshot.Dialogue?.Text);
            Assert.EndsWith("/conditionalDialogue/" + branchName, events.LastActionSource);
            for (int frame = 0; frame < 120 && events.IsActive; frame++)
            {
                events.Tick(++tick, null);
                if (events.Snapshot.Dialogue is { } dialogue)
                    events.Confirm(dialogue.ExecutionId, dialogue.Revision);
            }
            Assert.False(events.Snapshot.InputLocked);
            Assert.Equal("EventCompleted", events.Snapshot.LastResult);
        }
    }

    [Fact]
    public void ChangedSourceIdentityOrWarpAndBorrowedDialogueAreRejectedBeforePlay()
    {
        var town = ForgeWorkspace.Map(Project, Town);
        void Reject(NativeMap changed)
        {
            var project = Project with { Maps = Project.Maps.Select(map => map.Id == Town ? changed : map).ToArray() };
            Assert.Contains(Town, Assert.Throws<InvalidDataException>(() => Adapt(project)).Message);
        }

        Reject(town with { CampaignBase = "LittlerootTown" });
        Reject(town with { Actors = town.Actors[1..] });
        Reject(town with { Warps = town.Warps.Select(warp => warp with { At = new(0, 0) }).ToArray() });
        Reject(town with { Events = town.Events.Select(entry => entry.Id == Girl
            ? entry with { CampaignDialogue = "OldaleTown_House2_Text_PokemonLevelUp" } : entry).ToArray() });
    }

    [Fact]
    public void CleanCheckoutRestoresLocalPalettesAndBuildsTheSameRuntimePackage()
    {
        string work = Directory.CreateTempSubdirectory("ForgeOldale-").FullName;
        try
        {
            string folder = Path.Combine(work, "maps", "OldaleCampaign");
            Directory.CreateDirectory(folder);
            string editable = Path.Combine(folder, "project.json");
            File.Copy(Editable, editable);
            string recipe = Path.Combine(work, "hoenn.json");
            File.WriteAllBytes(recipe, NativeContentFiles.Encode(new
            {
                schemaVersion = 1, projects = new[] { "maps/OldaleCampaign/project.json" }
            }));
            string output = Path.Combine(work, "output");
            var path = CampaignBuild.Stage(recipe, output, Root);
            var bytes = File.ReadAllBytes(path);
            Assert.Equal(File.ReadAllBytes(Editable), File.ReadAllBytes(editable));
            Assert.Equal(bytes, File.ReadAllBytes(CampaignBuild.Stage(recipe, output, Root)));
            var installed = InstalledNativeCampaign.Open((relative, limit) => NativeContentFiles.Read(
                Path.Combine(output, relative.EndsWith(".png", StringComparison.Ordinal) ? relative + ".bytes" : relative), limit));
            var mounted = NativeCampaignWorld.Mount(new(Sources), Events, installed);
            Assert.Equal(Project.Id, mounted.Maps.Find(Town)!.AdaptedByPackage);
            installed.Manifest.Packages[0] = installed.Manifest.Packages[0] with { AdaptMaps = [] };
            Assert.Throws<InvalidDataException>(() => NativeCampaignWorld.Mount(new(Sources), Events, installed));
        }
        finally
        {
            Directory.Delete(work, recursive: true);
        }
    }
}
