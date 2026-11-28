using SourceShopCatalog = Emerald.Core.SourceShopCatalog;
using Emerald.Battle;
using Sfc32Random = Emerald.Core.Sfc32Random;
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
    private static ProjectWorldExtensions ExtensionManifest() => ProjectWorldExtensions.Read(Read("WorldExtensions.json"));
    private static WorldMap[] ImportedMaps() => new[] { "PetalburgCity", "RustboroCity" }
        .Concat(ExtensionManifest().Maps.Select(map => map.Name))
        .Select(name => ImportedWorldAdapter.Adapt(Imported(name))).ToArray();

    private static WorldMapCatalogue Catalogue() => ExtensionManifest().Apply(ImportedMaps());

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

    [Theory]
    [InlineData(27, 19, "GYM", 7, 16)]
    [InlineData(27, 34, "POKEMON_SCHOOL", 7, 9)]
    [InlineData(11, 15, "DEVON_CORP_1F", 7, 9)]
    [InlineData(12, 15, "DEVON_CORP_1F", 8, 9)]
    [InlineData(33, 19, "HOUSE1", 7, 9)]
    [InlineData(9, 38, "CUTTERS_HOUSE", 7, 9)]
    [InlineData(30, 28, "HOUSE2", 7, 9)]
    [InlineData(5, 51, "FLAT2_1F", 7, 10)]
    [InlineData(26, 46, "HOUSE3", 7, 9)]
    public void RustboroDoorReturnsToItsOwnExteriorLanding(ushort x, ushort y, string building, ushort innerX, ushort innerY)
    {
        var graph = Catalogue();
        var inner = new MapPosition(Rustboro + "_" + building, innerX, innerY);
        var entry = WorldWarpResolver.Resolve(graph, new(Rustboro, x, y), 3, Facing.Up);
        Assert.True(entry.Accepted, entry.Reason);
        Assert.Equal(inner, entry.Warp!.ArrivalPosition);

        var exit = WorldWarpResolver.Resolve(graph, inner, 3, Facing.Down);
        Assert.True(exit.Accepted, exit.Reason);
        Assert.Equal(new MapPosition(Rustboro, x, (ushort)(y + 1)), exit.Warp!.ArrivalPosition);
    }

    [Theory]
    [InlineData(20, 0, Facing.Up, "MAP_ROUTE115", 7, 17, Facing.Down)]
    [InlineData(39, 11, Facing.Right, "MAP_ROUTE116", 0, 8, Facing.Left)]
    public void RustboroRouteSeamCanBeWalkedInBothDirections(ushort x, ushort y, Facing outbound, string route,
        ushort routeX, ushort routeY, Facing inbound)
    {
        var session = new TraversalSession(Catalogue(), Rustboro, x, y, outbound);
        Step(session, outbound);
        Assert.Equal(new MapPosition(route, routeX, routeY), session.WorldSnapshot.Position);
        Step(session, inbound);
        Assert.Equal(new MapPosition(Rustboro, x, y), session.WorldSnapshot.Position);
    }

    [Fact]
    public void QuarryLeaderChecksApprenticeAndAwardsOnlyAfterTheSharedTrainerBattle()
    {
        var raw = JsonSerializer.Deserialize<SourceEventBundle>(Read("project-world.json"), EventContentCatalog.JsonOptions)!;
        var content = new EventContentCatalog(raw, sceneServicesEnabled: true, trainerBattlesEnabled: true, sourceObjectsEnabled: true);
        var gym = Catalogue().Find(Rustboro + "_GYM")!;
        var leader = gym.Objects.Single(actor => actor.LocalId == "LOCALID_PROJECT_IRIA");
        var operations = content.GetExecutable(TraversalSession.ScriptFor(leader)).Operations;
        var gate = Assert.Single(operations, op => op.Code == EventOpCode.BranchIfFlagSet
            && op.Argument == "FLAG_PROJECT_TRAINER_QUARRY_TIMO");
        var battleAt = int.Parse(gate.Target);
        Assert.Equal(EventOpCode.StartTrainerBattle, operations[battleAt].Code);
        Assert.Equal("TRAINER_PROJECT_QUARRY_IRIA", operations[battleAt].Argument);
        Assert.Equal(EventOpCode.SetFlag, operations[battleAt + 1].Code);
        Assert.Equal("FLAG_BADGE01_GET", operations[battleAt + 1].Argument);
        Assert.Equal("FLAG_DEFEATED_RUSTBORO_GYM", operations[battleAt + 2].Argument);
        Assert.Contains(operations, op => op.Code == EventOpCode.BranchIfFlagSet && op.Argument == "FLAG_BADGE01_GET"
            && int.Parse(op.Target) > battleAt + 2);
    }

    [Theory]
    [InlineData(10)]
    [InlineData(11)]
    public void SurveyCampKeepsBothTrailLanesWalkableAndReversible(ushort y)
    {
        const string surveyTrail = "MAP_ROUTE116";
        const string surveyCamp = "MAP_SURVEY_CAMP";
        var session = new TraversalSession(Catalogue(), surveyTrail, 17, y, Facing.Right);
        Step(session, Facing.Right);
        Assert.Equal(new MapPosition(surveyCamp, 0, y), session.WorldSnapshot.Position);
        Assert.Equal("Survey Camp", session.SaveLocationName013(surveyCamp));
        Step(session, Facing.Left);
        Assert.Equal(new MapPosition(surveyTrail, 17, y), session.WorldSnapshot.Position);
    }

    [Fact]
    public void TheSurveyScoutChecksTheQuarryWinAndOwnsAnIndependentDefeatFlag()
    {
        var raw = JsonSerializer.Deserialize<SourceEventBundle>(Read("project-world.json"), EventContentCatalog.JsonOptions)!;
        var content = new EventContentCatalog(raw, trainerBattlesEnabled: true, sourceObjectsEnabled: true);
        var scout = Catalogue().Find("MAP_SURVEY_CAMP")!.Objects.Single(actor => actor.LocalId == "LOCALID_PROJECT_NOA");
        var operations = content.GetExecutable(TraversalSession.ScriptFor(scout)).Operations;
        var completed = Assert.Single(operations, operation => operation.Code == EventOpCode.BranchIfFlagSet
            && operation.Argument == "FLAG_PROJECT_TRAINER_SURVEY_NOA");
        var prerequisite = Assert.Single(operations, operation => operation.Code == EventOpCode.BranchIfFlagSet
            && operation.Argument == "FLAG_PROJECT_TRAINER_QUARRY_IRIA");
        var battleAt = int.Parse(prerequisite.Target);
        Assert.Equal(EventOpCode.StartTrainerBattle, operations[battleAt].Code);
        Assert.Equal("TRAINER_PROJECT_SURVEY_NOA", operations[battleAt].Argument);
        Assert.Equal(EventOpCode.Message, operations[int.Parse(completed.Target)].Code);
        Assert.DoesNotContain(operations, operation => operation.Code == EventOpCode.SetFlag);
    }

    [Theory]
    [InlineData("TRAINER_PROJECT_QUARRY_TIMO", 1)]
    [InlineData("TRAINER_PROJECT_QUARRY_IRIA", 2)]
    [InlineData("TRAINER_PROJECT_SURVEY_NOA", 2)]
    public void AuthoredPartiesCanCompleteOrdinaryBattlesWithTheirConfiguredAi(string symbol, int opponents)
    {
        var start = TrainerDevelopmentStart.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Corpus", "win.json")));
        var owned = start.CreateState().Party;
        var random = new Sfc32Random(start.WorldSeed);
        var (projection, _) = TrainerSeedContractV1.Generate(symbol, 7, ref random);
        var flags = SourceTrainerParties099.CampaignAiFlags(symbol);
        Assert.Equal(TrainerAiFlags.BasicTrainer, flags);
        var battle = new TrainerBattleSession(owned, symbol, projection, new SourceBackedTrainerActionPolicy(flags, editionUniformBestV1: true));
        battle.PrepareEntryEvents109(ref random);

        for (int turn = 0; turn < 12 && battle.Phase == TrainerBattlePhase.Active; turn++)
        {
            _ = new SourceFaintPresentation002(battle.Battle.Opponent.Species, player: false);
            foreach (var move in battle.Battle.OpponentPp.Keys)
                Assert.Equal(move, battle.Battle.PrepareOpponentMove(move));
            battle.ResolveTurn(MoveId.QuickAttack, ref random);
            battle.PrepareEntryEvents109(ref random);
        }

        Assert.Equal(TrainerBattlePhase.Won, battle.Phase);
        Assert.Equal(opponents, battle.SentOutTrainerSlots112.Count);
        Assert.Equal(opponents, battle.ExperienceAwardedByTrainerSlot.Count);
    }

    [Fact]
    public void MissingAuthoredMapFailsBeforeApplyingEitherConnection()
    {
        var manifest = ProjectWorldExtensions.Read(Read("WorldExtensions.json"));
        Assert.Throws<InvalidDataException>(() => manifest.Apply(ImportedMaps().Where(map => map.Id != Trail)));
    }
}
