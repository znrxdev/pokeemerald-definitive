using SourceShopCatalog = Emerald.Core.SourceShopCatalog;
using Emerald.MapImport;
using Emerald.World;
using System.Text.Json;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class WestWorldExtensionTests
{
    private const string Petalburg = "MAP_PETALBURG_CITY";
    private const string Trail = "MAP_ESTUARY_TRAIL";
    private const string Rustboro = "MAP_RUSTBORO_CITY";
    private const string SupplyCoop = "MAP_RUSTBORO_CITY_MART";
    private static string Read(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "WestWorld", name));
    private static ImportedMap Imported(string name) => JsonSerializer.Deserialize<ImportedMap>(Read(name + ".json"))!;
    private static WorldMap[] ImportedMaps() => new[] { "PetalburgCity", "EstuaryTrail", "RustboroCity", "RustboroSupplyCoop" }
        .Select(name => ImportedWorldAdapter.Adapt(Imported(name))).ToArray();

    private static WorldMapCatalogue Catalogue() => ProjectWorldExtensions.Read(Read("WorldExtensions.json"))
        .Apply(ImportedMaps());

    private static void Step(TraversalSession session, Facing direction)
    {
        var prior = session.Snapshot.CompletedSteps;
        for (int tick = 0; tick < 30 && prior == session.Snapshot.CompletedSteps; tick++)
            session.Tick(direction);
        Assert.Equal(prior + 1, session.Snapshot.CompletedSteps);
    }

    [Fact]
    public void ImportedConnectionsRemainAvailableForSourceVerification()
    {
        var baseMaps = ImportedMaps();
        var petalburg = baseMaps.Single(map => map.Id == Petalburg);
        var rustboro = baseMaps.Single(map => map.Id == Rustboro);
        var graph = Catalogue();

        Assert.Equal("MAP_ROUTE104", petalburg.Connections.Single(edge => edge.Direction == Facing.Left).DestinationMap);
        Assert.Equal("MAP_ROUTE104", rustboro.Connections.Single(edge => edge.Direction == Facing.Down).DestinationMap);
        Assert.Equal(Trail, graph.Find(Petalburg)!.Connections.Single(edge => edge.Direction == Facing.Left).DestinationMap);
        Assert.Equal(Trail, graph.Find(Rustboro)!.Connections.Single(edge => edge.Direction == Facing.Down).DestinationMap);
        var placement = ConnectedMapLayout.Place(graph, Petalburg);
        Assert.Equal(new MapPlacement(Trail, -512, -64), placement[Trail]);
        Assert.Equal(new MapPlacement(Rustboro, -512, -1024), placement[Rustboro]);
    }

    [Fact]
    public void ThePlayerCanWalkFromPetalburgToRustboroAndReturnThroughBothSeams()
    {
        var session = new TraversalSession(Catalogue(), Petalburg, 0, 12, Facing.Left);
        Step(session, Facing.Left);
        Assert.Equal(new MapPosition(Trail, 31, 16), session.WorldSnapshot.Position);
        for (int walk = 0; walk < 16; walk++) Step(session, Facing.Left);
        for (int walk = 0; walk < 17; walk++) Step(session, Facing.Up);
        Assert.Equal(new MapPosition(Rustboro, 15, 59), session.WorldSnapshot.Position);
        for (int walk = 0; walk < 17; walk++) Step(session, Facing.Down);
        for (int walk = 0; walk < 17; walk++) Step(session, Facing.Right);
        Assert.Equal(new MapPosition(Petalburg, 0, 12), session.WorldSnapshot.Position);
        Assert.Equal(4, session.Signals.Count(signal => signal.Kind == "MapTransitioned"));
    }

    [Fact]
    public void TheSignUsesWorldDialogueAndNamesTheMapInTheSaveMenu()
    {
        var content = JsonSerializer.Deserialize<SourceEventBundle>(Read("project-world.json"), EventContentCatalog.JsonOptions)!;
        var session = new TraversalSession(Catalogue(), Trail, 18, 16, Facing.Up,
            eventContent: new EventContentCatalog(content), options: new(TextSpeed.Instant));

        Assert.Equal("Estuary Trail", session.SourceLocationName008());
        Assert.Equal("Estuary Trail", session.SaveLocationName013(Trail));
        Assert.True(session.Interact().Accepted);
        string shown = "";
        for (int steps = 0; steps < 100 && session.Events!.IsActive; steps++)
        {
            session.Tick(null);
            if (session.Events.Snapshot.Dialogue is not { } dialogue) continue;
            shown = dialogue.Text;
            session.Events.Confirm(dialogue.ExecutionId, dialogue.Revision);
        }
        Assert.False(session.Events!.IsActive);
        Assert.Contains("North causeway to Rustboro.", shown);
        Assert.Equal(new MapPosition(Trail, 18, 16), session.WorldSnapshot.Position);
    }

    [Fact]
    public void TheSupplyCoopReturnsThroughTheExistingDoorAndUsesTheRegisteredStock()
    {
        var graph = Catalogue();
        var entry = WorldWarpResolver.Resolve(graph, new(Rustboro, 16, 45), 3, Facing.Up);
        Assert.True(entry.Accepted, entry.Reason);
        Assert.Equal(new MapPosition(SupplyCoop, 7, 9), entry.Warp!.ArrivalPosition);
        Assert.Equal(Facing.Up, entry.Warp.Facing);

        var exit = WorldWarpResolver.Resolve(graph, new(SupplyCoop, 7, 9), 3, Facing.Down);
        Assert.True(exit.Accepted, exit.Reason);
        Assert.Equal(new MapPosition(Rustboro, 16, 46), exit.Warp!.ArrivalPosition);

        var raw = JsonSerializer.Deserialize<SourceEventBundle>(Read("project-world.json"), EventContentCatalog.JsonOptions)!;
        var content = new EventContentCatalog(raw, sceneServicesEnabled: true, sourceObjectsEnabled: true);
        var clerk = Assert.Single(graph.Find(SupplyCoop)!.Objects);
        var program = content.GetExecutable(TraversalSession.ScriptFor(clerk));
        var operation = Assert.Single(program.Operations, op => op.Code == EventOpCode.Special);
        var stock = SourceShopCatalog.Select(SupplyCoop, _ => false);
        Assert.Equal("Pokemart:" + stock.Label, operation.Argument);
        Assert.Equal(stock.Items, SourceCampaignServiceLowering001.ReadPublishedPokemart(operation));
        Assert.Equal(10, SourceShopCatalog.RegionSection(SupplyCoop));
    }

    [Fact]
    public void MissingAuthoredMapFailsBeforeApplyingEitherConnection()
    {
        var manifest = ProjectWorldExtensions.Read(Read("WorldExtensions.json"));
        Assert.Throws<InvalidDataException>(() => manifest.Apply(ImportedMaps().Where(map => map.Id != Trail)));
    }
}
