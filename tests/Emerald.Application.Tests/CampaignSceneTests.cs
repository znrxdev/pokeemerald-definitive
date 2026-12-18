using Emerald.Core;
using Emerald.Forge.Core;
using Emerald.MapImport;
using System.Text.Json;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class CampaignSceneTests
{
    private const string Town = "MAP_OLDALE_TOWN";
    private const string Gift = "FLAG_RECEIVED_POTION_OLDALE";
    private const string Explanation = "OldaleTown_Text_PotionExplanation";

    private static readonly string Root = FindRoot();
    private static readonly HistoricalCampaign History = HistoricalCampaign.Load(
        file => File.ReadAllBytes(Path.Combine(Root, "src", "Emerald.Godot", "Events", file)));
    private static readonly EventContentCatalog Events = History.CreateCatalog(PokemonCenterMaintenance.Content());
    private static readonly NativeTraversalContent TownContent = Adapt();

    private static string FindRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "content", "authored", "hoenn.json")))
                return dir.FullName;
        throw new DirectoryNotFoundException("Oldale campaign checkout missing.");
    }

    private static NativeTraversalContent Adapt()
    {
        var workspace = ForgeWorkspace.Open(Path.Combine(Root, "content", "authored", "maps", "OldaleCampaign", "project.json"));
        // El rival termina su recorrido sobre la franja vecina de Ruta 101.
        var maps = LegalNewGameTests.Content().Maps.Maps.Select(map => PokemonCenterMaintenance.Apply(map));
        var stories = workspace.Project.Maps.SelectMany(map => map.Events).Where(entry => entry.Story is not null)
            .Select(entry => entry.Id).ToHashSet(StringComparer.Ordinal);
        stories.Add("OldaleTown_OnTransition");
        var active = HistoricalCampaign.Load(file =>
        {
            Assert.NotEqual("oldale-employee008.json", file);
            return File.ReadAllBytes(Path.Combine(Root, "src", "Emerald.Godot", "Events", file));
        }, stories);
        Assert.DoesNotContain(active.Merged.Events, entry => stories.Contains(entry.Id));
        Assert.Contains(active.Merged.Events, entry => entry.Id == "Route103_EventScript_Rival");
        return NativeWorldAdapter.Adapt(workspace.Project, workspace.Fingerprint, maps,
            active.CreateCatalog(PokemonCenterMaintenance.Content()), scopeProgressToPackage: true);
    }

    private static TraversalSession Session(ushort x, ushort y, Facing facing, bool full = false,
        bool historical = false, PlayerAvatar? rivalVisit = null)
    {
        var state = new ApplicationGameState(new(), new Sfc32Random(1).Capture(), inventory: new InventoryState(full ? 1 : 30));
        if (full) Assert.True(state.Inventory.TryAdd(ItemId.PokeBall, 1));
        var session = new TraversalSession(historical ? LegalNewGameTests.Content().Maps : TownContent.Maps, Town, x, y, facing,
            diagnosticVariables: rivalVisit == null ? null : new Dictionary<string, int> { ["VAR_OLDALE_RIVAL_STATE"] = 1 },
            startup: rivalVisit is { } avatar ? new((int)avatar, [], "Oldale", []) : null,
            eventContent: historical ? Events : TownContent.Events, gameState: state,
            mapScripts: History.Scripts.Where(script => script.Map == Town).ToArray());
        for (int tick = 0; tick < 8; tick++) session.Tick(null);
        return session;
    }

    private static string[] Talk(TraversalSession session)
    {
        var start = EventProductCommands.Activate(session);
        Assert.True(start.Accepted, start.ToString());
        return FinishScene(session);
    }

    private static string[] FinishScene(TraversalSession session)
    {
        var messages = new List<string>();
        var events = session.Events!;
        for (int tick = 0; tick < 3000 && events.IsActive; tick++)
        {
            if (events.Snapshot.Dialogue is { } dialogue && messages.LastOrDefault() != dialogue.MessageId)
                messages.Add(dialogue.MessageId);
            if (events.CanConfirmDialogue) Assert.True(EventProductCommands.Activate(session).Accepted);
            session.Tick(null);
        }
        Assert.False(events.IsActive, events.Snapshot.LastResult);
        Assert.False(events.Snapshot.LastResult.StartsWith("EventFailed"), events.Snapshot.LastResult);
        for (int tick = 0; tick < 4; tick++) session.Tick(null);
        return messages.ToArray();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WorkshopGivesCutOnceWithoutBadgeAndAllowsRetry(bool full)
    {
        var project = ForgeWorkspace.Open(Path.Combine(Root, "content", "authored", "maps", "RustboroWorkshopCampaign", "project.json"));
        var maps = new[] { "RustboroCity", "RustboroToolWorkshop" }.Select(name =>
            ImportedWorldAdapter.Adapt(JsonSerializer.Deserialize<ImportedMap>(File.ReadAllText(
                Path.Combine(Root, "src", "Emerald.Godot", "Imported", name, "map.json")))!));
        var content = NativeWorldAdapter.Adapt(project.Project, project.Fingerprint, maps, Events, scopeProgressToPackage: true);
        var state = new ApplicationGameState(new(), new Sfc32Random(1).Capture(), inventory: new InventoryState(1));
        var session = new TraversalSession(content.Maps, "MAP_RUSTBORO_CITY_CUTTERS_HOUSE", 5, 4, Facing.Up,
            eventContent: content.Events, gameState: state);
        for (int tick = 0; tick < 8; tick++) session.Tick(null);
        if (full)
        {
            Assert.True(state.Inventory.TryAdd(ItemId.RockTombTm, 1));
            Assert.Contains("gText_TooBadBagIsFull", Talk(session));
            Assert.DoesNotContain("FLAG_RECEIVED_HM_CUT", session.WorldSnapshot.Flags);
            Assert.Empty(session.CaptureGameSave().World.ItemLedger);
            Assert.True(state.Inventory.TryRemove(ItemId.RockTombTm, 1));
        }

        Assert.Contains("gText_ObtainedTheItem", Talk(session));
        Assert.Equal(1, state.Inventory.Count(MachineCatalog.CutHm));
        Assert.Contains("FLAG_RECEIVED_HM_CUT", session.WorldSnapshot.Flags);
        Assert.DoesNotContain("FLAG_BADGE01_GET", session.WorldSnapshot.Flags);
        var save = GameSaveSerializer.Decode(GameSaveSerializer.Encode(session));
        var restored = session.CreateGameSaveCandidate(save, advanceBerryTime: false);
        Assert.Single(Talk(restored));
        Assert.Equal(1, restored.GameState.Inventory.Count(MachineCatalog.CutHm));
        Assert.Equal("story:rustboro-workshop-hm01", Assert.Single(restored.CaptureGameSave().World.ItemLedger));
    }

    [Theory]
    [InlineData(13, 13, Facing.Down)]
    [InlineData(13, 15, Facing.Up)]
    [InlineData(12, 14, Facing.Right)]
    public void EmployeeGuidesFromEachApproachAndAwardsExactlyOnePotion(ushort x, ushort y, Facing facing)
    {
        Assert.EndsWith("/OldaleTown_EventScript_MartEmployee", TownContent.Events.PrepareScript("OldaleTown_EventScript_MartEmployee").SourcePath);
        var session = Session(x, y, facing);
        var random = session.GameState.RandomState;
        Assert.Equal(new[] { "OldaleTown_Text_IWorkAtPokemonMart", "OldaleTown_Text_ThisIsAPokemonMart",
            "gText_ObtainedTheItem", "gText_PutItemInPocket", Explanation }, Talk(session));
        Assert.Equal((13, 8), ((int)session.Snapshot.X, (int)session.Snapshot.Y));
        var employee = session.Actors.Single(actor => actor.LocalId == "LOCALID_OLDALE_MART_EMPLOYEE");
        Assert.Equal((13, 7), ((int)employee.X, (int)employee.Y));
        Assert.Contains(Gift, session.WorldSnapshot.Flags);
        Assert.Equal(1, session.GameState.Inventory.Count(ItemId.Potion));
        Assert.Equal(new[] { Explanation }, Talk(session));
        Assert.Equal(1, session.GameState.Inventory.Count(ItemId.Potion));
        Assert.Equal("story:oldale-potion", Assert.Single(session.CaptureGameSave().World.ItemLedger));
        Assert.Equal(random, session.GameState.RandomState);
    }

    [Fact]
    public void FullBagLeavesGiftUnclaimed()
    {
        var session = Session(13, 15, Facing.Up, full: true);
        Assert.Equal(new[] { "OldaleTown_Text_IWorkAtPokemonMart", "OldaleTown_Text_ThisIsAPokemonMart",
            "gText_TooBadBagIsFull" }, Talk(session));
        Assert.Equal(new[] { Explanation }, Talk(session));
        Assert.DoesNotContain(Gift, session.WorldSnapshot.Flags);
        Assert.Equal(0, session.GameState.Inventory.Count(ItemId.Potion));
        Assert.Equal(1, session.GameState.Inventory.Count(ItemId.PokeBall));
        Assert.Empty(session.CaptureGameSave().World.ItemLedger);
    }

    [Fact]
    public void HistoricalSaveKeepsClaimedPotionAfterMigration()
    {
        var before = Session(13, 15, Facing.Up, historical: true);
        Assert.Contains("gText_ObtainedTheItem", Talk(before));
        var saved = GameSaveSerializer.Decode(GameSaveSerializer.Encode(before));
        var restored = Session(13, 15, Facing.Up).CreateGameSaveCandidate(saved, advanceBerryTime: false);
        Assert.Equal(new[] { Explanation }, Talk(restored));
        Assert.Equal(1, restored.GameState.Inventory.Count(ItemId.Potion));
        Assert.Contains(Gift, restored.WorldSnapshot.Flags);
        Assert.Equal("story:oldale-potion", Assert.Single(restored.CaptureGameSave().World.ItemLedger));
    }

    [Theory]
    [InlineData(8, PlayerAvatar.Brendan)]
    [InlineData(8, PlayerAvatar.May)]
    [InlineData(9, PlayerAvatar.Brendan)]
    [InlineData(10, PlayerAvatar.May)]
    [InlineData(9, PlayerAvatar.May)]
    [InlineData(10, PlayerAvatar.Brendan)]
    public void RivalMeetsPlayerOnTheFirstEligibleStepOnly(ushort x, PlayerAvatar avatar)
    {
        var session = Session(x, 18, Facing.Down, rivalVisit: avatar);
        var events = session.Events!;
        for (int tick = 0; tick < 30 && !events.IsActive; tick++) session.Tick(Facing.Down);
        Assert.True(events.IsActive, session.Snapshot.ToString());
        Assert.Equal($"OldaleTown_EventScript_RivalTrigger{x - 7}", events.Snapshot.EventId);
        Assert.StartsWith("forge://", TownContent.Events.PrepareScript(events.Snapshot.EventId!).SourcePath);
        string message = avatar == PlayerAvatar.May ? "BrendanLetsGoBack" : "MayLetsGoBack";
        Assert.Equal(new[] { "OldaleTown_Text_" + message }, FinishScene(session));
        Assert.Equal(2, session.WorldSnapshot.Vars["VAR_OLDALE_RIVAL_STATE"]);
        Assert.Contains("FLAG_HIDE_OLDALE_TOWN_RIVAL", session.WorldSnapshot.Flags);
        Assert.DoesNotContain(session.Actors, actor => actor.LocalId == "LOCALID_OLDALE_RIVAL");
        for (int tick = 0; tick < 60; tick++) session.Tick(null);
        Assert.False(events.IsActive);
        Assert.Null(session.SaveBlockedReason);
    }

    [Theory]
    [InlineData(PlayerAvatar.Brendan, "OldaleTown_Text_MayLetsGoBack")]
    [InlineData(PlayerAvatar.May, "OldaleTown_Text_BrendanLetsGoBack")]
    public void RivalWalksOutAndReleasesTheScene(PlayerAvatar avatar, string message)
    {
        Assert.EndsWith("/OldaleTown_EventScript_Rival", TownContent.Events.PrepareScript("OldaleTown_EventScript_Rival").SourcePath);
        var session = Session(11, 18, Facing.Down, rivalVisit: avatar);
        Assert.Equal(new[] { message }, Talk(session));
        Assert.Equal(2, session.WorldSnapshot.Vars["VAR_OLDALE_RIVAL_STATE"]);
        Assert.Contains("FLAG_HIDE_OLDALE_TOWN_RIVAL", session.WorldSnapshot.Flags);
        Assert.DoesNotContain(session.Actors, actor => actor.LocalId == "LOCALID_OLDALE_RIVAL");
    }
}
