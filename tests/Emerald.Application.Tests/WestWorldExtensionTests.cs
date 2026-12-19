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
    private const string SupplyCoop = "MAP_RUSTBORO_SUPPLY_COOP";
    private static string Read(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "WestWorld", name));
    private static ImportedMap Imported(string name) => JsonSerializer.Deserialize<ImportedMap>(Read(name + ".json"))!;
    private static ProjectWorldExtensions ExtensionManifest() => ProjectWorldExtensions.Read(Read("WorldExtensions.json"));
    private static WorldMap[] ImportedMaps() => new[] { "PetalburgCity", "RustboroCity" }
        .Concat(ExtensionManifest().Maps.Select(map => map.Name))
        .Select(name => ImportedWorldAdapter.Adapt(Imported(name))).ToArray();

    private static WorldMapCatalogue Catalogue() => ExtensionManifest().Apply(ImportedMaps());

    [Fact]
    public void OriginalRouteAndInteriorIdsRemainFreeAndDoorChangesFailClosed()
    {
        var manifest = ExtensionManifest();
        var originals = manifest.Maps.Select(m => m.ReplacesInterior).OfType<string>()
            .Concat(["MAP_ROUTE115", "MAP_ROUTE116"]).ToHashSet();
        Assert.DoesNotContain(manifest.Maps, m => originals.Contains(m.Id));
        var imported = ImportedMaps();
        var city = imported.Single(m => m.Id == Rustboro);
        var graph = manifest.Apply(imported);
        Assert.Contains(city.Warps, w => w.DestinationMap == "MAP_RUSTBORO_CITY_DEVON_CORP_1F");
        Assert.DoesNotContain(graph.Find(Rustboro)!.Warps, w => originals.Contains(w.DestinationMap));
        var wrong = manifest with { Maps = manifest.Maps.Select(m => m.Id == SupplyCoop
            ? m with { ReplacesInterior = "MAP_RUSTBORO_CITY_GYM" } : m).ToArray() };
        Assert.Throws<InvalidDataException>(() => wrong.Apply(imported));
    }

    [Fact]
    public void MountedOriginalsKeepTheirExitsAndConfirmOpensSeparateBranches()
    {
        var maps = ImportedMaps();
        const string ridge = "MAP_RUSTBORO_QUARRY_RIDGE";
        const string survey = "MAP_RUSTBORO_SURVEY_TRAIL";
        const string hall = "MAP_RUSTBORO_SURVEY_HALL";
        const string devon = "MAP_RUSTBORO_CITY_DEVON_CORP_1F";
        // Independent stand-ins exercise mounting and return paths without any reference artwork.
        WorldMap StandIn(string template, string id, Facing? reverse = null)
        {
            var map = maps.Single(m => m.Id == template);
            var original = maps.Single(m => m.Id == Rustboro).Connections.SingleOrDefault(c => c.DestinationMap == id);
            if (reverse.HasValue)
            {
                const int size = 24;
                map = map with { Width = size, Height = size,
                    Cells = Enumerable.Range(0, size * size).Select(i =>
                        new WorldCell(i % size, i / size, 0x3000, 0, 0, 3, 0, 0)).ToArray() };
            }
            return map with { Id = id, Name = "Fixture" + id, Objects = [],
                Connections = reverse is { } direction ? [new(Rustboro, direction, -original!.Offset)] : [] };
        }
        var graph = ExtensionManifest().Apply([.. maps, StandIn(ridge, "MAP_ROUTE115", Facing.Down),
            StandIn(survey, "MAP_ROUTE116", Facing.Left), StandIn(hall, devon)]);
        var city = graph.Find(Rustboro)!;
        Assert.Contains(city.Connections, link => link.Direction == Facing.Up && link.DestinationMap == "MAP_ROUTE115");
        Assert.Contains(city.Connections, link => link.Direction == Facing.Right && link.DestinationMap == "MAP_ROUTE116");
        Assert.Equal(2, city.Warps.Count(w => w.DestinationMap == devon));
        Assert.Equal(4, city.SecondaryAccesses.Count);
        var north = new TraversalSession(graph, Rustboro, 20, 0, Facing.Up);
        Step(north, Facing.Up);
        Assert.Equal("MAP_ROUTE115", north.WorldSnapshot.Position.Map);
        Step(north, Facing.Down);
        Assert.Equal(Rustboro, north.WorldSnapshot.Position.Map);
        var east = new TraversalSession(graph, Rustboro, 39, 11, Facing.Right);
        Step(east, Facing.Right);
        Assert.Equal("MAP_ROUTE116", east.WorldSnapshot.Position.Map);
        Step(east, Facing.Left);
        Assert.Equal(Rustboro, east.WorldSnapshot.Position.Map);
        foreach (var access in city.SecondaryAccesses)
        {
            var game = new TraversalSession(graph, Rustboro, (ushort)access.X, (ushort)access.Y, access.Facing,
                warpResources: _ => WarpResourceStatus.Available);
            Assert.Equal("SecondaryAccess", game.Interact().Reason);
            for (int n = 0; n < 80; n++) game.Tick(null);
            Assert.Equal(access.Destination, game.WorldSnapshot.Position);
            if (access.Destination.Map == hall)
            {
                var back = WorldWarpResolver.Resolve(graph, access.Destination, 3, Facing.Down);
                Assert.Equal(new MapPosition(Rustboro, (ushort)access.X, (ushort)access.Y), back.Warp!.ArrivalPosition);
            }
            else
            {
                var back = Assert.Single(graph.Find(access.Destination.Map)!.SecondaryAccesses);
                Assert.Equal(new MapPosition(Rustboro, (ushort)access.X, (ushort)access.Y), back.Destination);
                game.Tick(back.Facing);
                for (int n = 0; n < 24; n++) game.Tick(null);
                Assert.Equal("SecondaryAccess", game.Interact().Reason);
                for (int n = 0; n < 80; n++) game.Tick(null);
                Assert.Equal(back.Destination, game.WorldSnapshot.Position);
            }
        }
    }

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

        Assert.Equal("Estuary Trail", session.SourceLocationName());
        Assert.Equal("Estuary Trail", session.SaveLocationName(Trail));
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
        Assert.Equal(stock.Items, SourceCampaignServiceLowering.ReadPublishedPokemart(operation));
        Assert.Equal(10, SourceShopCatalog.RegionSection(SupplyCoop));
    }

    [Theory]
    [InlineData(27, 19, "MAP_RUSTBORO_QUARRY_GYM", 7, 16)]
    [InlineData(27, 34, "MAP_RUSTBORO_STONEWORK_SCHOOL", 7, 9)]
    [InlineData(11, 15, "MAP_RUSTBORO_SURVEY_HALL", 7, 9)]
    [InlineData(12, 15, "MAP_RUSTBORO_SURVEY_HALL", 8, 9)]
    [InlineData(33, 19, "MAP_RUSTBORO_TRAILKEEPER_HOUSE", 7, 9)]
    [InlineData(9, 38, "MAP_RUSTBORO_TOOL_WORKSHOP", 7, 9)]
    [InlineData(30, 28, "MAP_RUSTBORO_CANAL_HOUSE", 7, 9)]
    [InlineData(5, 51, "MAP_RUSTBORO_ARCHIVE_FLATS", 7, 10)]
    [InlineData(26, 46, "MAP_RUSTBORO_GARDEN_HOME", 7, 9)]
    public void RustboroDoorReturnsToItsOwnExteriorLanding(ushort x, ushort y, string building, ushort innerX, ushort innerY)
    {
        var graph = Catalogue();
        var inner = new MapPosition(building, innerX, innerY);
        var entry = WorldWarpResolver.Resolve(graph, new(Rustboro, x, y), 3, Facing.Up);
        Assert.True(entry.Accepted, entry.Reason);
        Assert.Equal(inner, entry.Warp!.ArrivalPosition);

        var exit = WorldWarpResolver.Resolve(graph, inner, 3, Facing.Down);
        Assert.True(exit.Accepted, exit.Reason);
        Assert.Equal(new MapPosition(Rustboro, x, (ushort)(y + 1)), exit.Warp!.ArrivalPosition);
    }

    [Theory]
    [InlineData(20, 0, Facing.Up, "MAP_RUSTBORO_QUARRY_RIDGE", 7, 17, Facing.Down)]
    [InlineData(39, 11, Facing.Right, "MAP_RUSTBORO_SURVEY_TRAIL", 0, 8, Facing.Left)]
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
        var gym = Catalogue().Find("MAP_RUSTBORO_QUARRY_GYM")!;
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
        var start = Assert.Single(operations, op => op.Code == EventOpCode.SetVar &&
            op.Argument == "VAR_RUSTBORO_CITY_STATE");
        Assert.Equal(1, start.Value);
        Assert.Equal(start, operations[battleAt + 3]);
        var awarded = Assert.Single(operations, op => op.Code == EventOpCode.BranchIfFlagSet &&
            op.Argument == "FLAG_BADGE01_GET");
        Assert.True(int.Parse(awarded.Target) > battleAt + 3);
        Assert.Equal(EventOpCode.Message, operations[int.Parse(awarded.Target)].Code);
    }

    [Theory]
    [InlineData(10)]
    [InlineData(11)]
    public void SurveyCampKeepsBothTrailLanesWalkableAndReversible(ushort y)
    {
        const string surveyTrail = "MAP_RUSTBORO_SURVEY_TRAIL";
        const string surveyCamp = "MAP_SURVEY_CAMP";
        var session = new TraversalSession(Catalogue(), surveyTrail, 17, y, Facing.Right);
        Step(session, Facing.Right);
        Assert.Equal(new MapPosition(surveyCamp, 0, y), session.WorldSnapshot.Position);
        Assert.Equal("Survey Camp", session.SaveLocationName(surveyCamp));
        Step(session, Facing.Left);
        Assert.Equal(new MapPosition(surveyTrail, 17, y), session.WorldSnapshot.Position);
    }

    [Fact]
    public void TheSurveyScoutChecksTheQuarryWinAndOwnsAnIndependentDefeatFlag()
    {
        var raw = JsonSerializer.Deserialize<SourceEventBundle>(Read("project-world.json"), EventContentCatalog.JsonOptions)!;
        var content = new EventContentCatalog(raw, trainerBattlesEnabled: true, sourceObjectsEnabled: true, sceneServicesEnabled: true);
        var scout = Catalogue().Find("MAP_SURVEY_CAMP")!.Objects.Single(actor => actor.LocalId == "LOCALID_PROJECT_NOA");
        var operations = content.GetExecutable(TraversalSession.ScriptFor(scout)).Operations;
        var completed = Assert.Single(operations, operation => operation.Code == EventOpCode.BranchIfFlagSet
            && operation.Argument == "FLAG_PROJECT_TRAINER_SURVEY_NOA");
        var prerequisite = Assert.Single(operations, operation => operation.Code == EventOpCode.BranchIfFlagSet
            && operation.Argument == "FLAG_PROJECT_TRAINER_QUARRY_IRIA");
        var battleAt = int.Parse(prerequisite.Target);
        Assert.Equal(EventOpCode.StartTrainerBattle, operations[battleAt].Code);
        Assert.Equal("TRAINER_PROJECT_SURVEY_NOA", operations[battleAt].Argument);
        Assert.Equal(EventOpCode.BranchIfFlagSet, operations[int.Parse(completed.Target)].Code);
        Assert.Equal(TrainerBattleEntry.WithVictoryScript, operations[battleAt].Value);
        Assert.Equal(EventOpCode.Message, operations[operations[battleAt].Value2].Code);
        Assert.DoesNotContain(operations, operation => operation.Code == EventOpCode.SetFlag);
    }

    [Fact]
    public void SurveyScoutOffersOneOptionalRematchThroughTheCampaignAfterReload()
    {
        var raw = JsonSerializer.Deserialize<SourceEventBundle>(Read("project-world.json"), EventContentCatalog.JsonOptions)!;
        var content = new EventContentCatalog(raw, trainerBattlesEnabled: true, sourceObjectsEnabled: true, sceneServicesEnabled: true);
        var start = TrainerDevelopmentStart.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Corpus", "win.json")));
        var session = new TraversalSession(Catalogue(), "MAP_SURVEY_CAMP", 17, 13, Facing.Up,
            startup: new(0, ["FLAG_PROJECT_TRAINER_QUARRY_IRIA"], "rematch-test", []), eventContent: content,
            gameState: start.CreateState(), trainers: new(_ => new Sfc32Random(start.TrainerLocalSeed).Capture()),
            options: new(TextSpeed.Instant));

        void Confirm()
        {
            var dialogue = session.Events!.Snapshot.Dialogue!;
            Assert.True(session.Events.Confirm(dialogue.ExecutionId, dialogue.Revision).Accepted);
        }

        void Win(string expectedSymbol)
        {
            var events = session.Events!;
            var trainer = events.TrainerBattles!;
            Assert.Equal(expectedSymbol, trainer.Request!.TrainerSymbol);
            for (int page = 0; trainer.Phase == TrainerCampaignPhase.Intro && page < 4; page++) Confirm();
            for (int turn = 0; trainer.Phase == TrainerCampaignPhase.Active && turn < 15; turn++)
                Assert.NotNull(events.SubmitTrainerMove(trainer.Request.ExecutionId, MoveId.QuickAttack));
            Assert.Equal(TrainerCampaignPhase.DefeatText, trainer.Phase);
            Confirm();
            for (int page = 0; events.IsActive && page < 4; page++)
            {
                Assert.Null(events.Choice);
                Assert.NotNull(events.Snapshot.Dialogue);
                Confirm();
            }
            Assert.False(events.IsActive);
            session.Tick(null);
        }

        void Choose(bool yes)
        {
            Assert.True(session.Interact().Accepted);
            var events = session.Events!;
            var prompt = Assert.IsType<SourceChoiceSnapshot>(events.Choice);
            Assert.Contains("Ready for a rematch?", prompt.Prompt);
            Assert.True(events.SelectChoice(prompt.ExecutionId, prompt.Revision, yes).Accepted);
        }

        Assert.True(session.Interact().Accepted);
        Win("TRAINER_PROJECT_SURVEY_NOA");
        session = session.CreateGameSaveCandidate(session.CaptureGameSave());
        uint firstPayout = session.GameState.Wallet.Money;
        var random = session.GameState.RandomState;

        Choose(false);
        while (session.Events!.Snapshot.Dialogue is not null) Confirm();
        Assert.False(session.Events.IsActive);
        Assert.Equal(random, session.GameState.RandomState);
        Assert.Equal(firstPayout, session.GameState.Wallet.Money);
        session.Tick(null);

        Choose(true);
        Win("TRAINER_PROJECT_SURVEY_NOA_REMATCH");
        uint finalPayout = session.GameState.Wallet.Money;
        Assert.True(finalPayout > firstPayout);
        var saved = session.CaptureGameSave();
        Assert.Contains("FLAG_PROJECT_TRAINER_SURVEY_NOA_REMATCH", saved.World.Flags);
        session = session.CreateGameSaveCandidate(saved);
        Assert.True(session.Interact().Accepted);
        Assert.Null(session.Events!.Choice);
        while (session.Events.Snapshot.Dialogue is not null) Confirm();
        Assert.False(session.Events.IsActive);
        Assert.Equal(finalPayout, session.GameState.Wallet.Money);
    }

    [Theory]
    [InlineData("TRAINER_PROJECT_QUARRY_TIMO", 1)]
    [InlineData("TRAINER_PROJECT_QUARRY_IRIA", 2)]
    [InlineData("TRAINER_PROJECT_SURVEY_NOA", 2)]
    [InlineData("TRAINER_PROJECT_SURVEY_NOA_REMATCH", 3)]
    public void AuthoredPartiesCanCompleteOrdinaryBattlesWithTheirConfiguredAi(string symbol, int opponents)
    {
        var start = TrainerDevelopmentStart.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Corpus", "win.json")));
        var owned = start.CreateState().Party;
        var random = new Sfc32Random(start.WorldSeed);
        var (projection, _) = TrainerSeedContractV1.Generate(symbol, 7, ref random);
        var flags = SourceTrainerParties.CampaignAiFlags(symbol);
        Assert.Equal(TrainerAiFlags.BasicTrainer, flags);
        var battle = new TrainerBattleSession(owned, symbol, projection, new SourceBackedTrainerActionPolicy(flags, editionUniformBestV1: true));
        battle.PrepareEntryEvents(ref random);

        for (int turn = 0; turn < 12 && battle.Phase == TrainerBattlePhase.Active; turn++)
        {
            _ = new SourceFaintPresentation(battle.Battle.Opponent.Species, player: false);
            foreach (var move in battle.Battle.OpponentPp.Keys)
                Assert.Equal(move, battle.Battle.PrepareOpponentMove(move));
            battle.ResolveTurn(MoveId.QuickAttack, ref random);
            battle.PrepareEntryEvents(ref random);
        }

        Assert.Equal(TrainerBattlePhase.Won, battle.Phase);
        Assert.Equal(opponents, battle.SentOutTrainerSlots.Count);
        Assert.Equal(opponents, battle.ExperienceAwardedByTrainerSlot.Count);
    }

    [Fact]
    public void MissingAuthoredMapFailsBeforeApplyingEitherConnection()
    {
        var manifest = ProjectWorldExtensions.Read(Read("WorldExtensions.json"));
        Assert.Throws<InvalidDataException>(() => manifest.Apply(ImportedMaps().Where(map => map.Id != Trail)));
    }
}
