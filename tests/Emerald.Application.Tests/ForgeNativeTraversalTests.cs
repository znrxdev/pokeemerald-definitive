using Emerald.Content;
using Emerald.Core;
using Emerald.World;
using Xunit;
using MapPosition = Emerald.World.MapPosition;

namespace Emerald.Application.Tests;

public sealed class ForgeNativeTraversalTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AuthoredDialogueConditionsItemsAndTreatmentUseTheExistingEventExecutor(bool bagFull)
    {
        var game = Create();
        var creature = new PersistentPokemon(SpeciesId.Zigzagoon, 5, 125, NatureId.Hardy, new(), new(), 0);
        var partner = PartyPokemon.Create(23, creature, [new(33, 1, 35)]) with
        { CurrentHp = 1, Status = new(PrimaryStatusCondition.Poison) };
        game.Party.Add(partner);
        if (bagFull) Assert.True(game.GameState.Inventory.TryAdd(ItemId.Potion, ushort.MaxValue));

        FaceUp(game);
        Assert.True(EventProductCommands.Activate(game).Accepted);
        Assert.Equal(bagFull ? "Make room first." : "Take a potion.", game.Events!.Snapshot.Dialogue!.Text);
        Assert.True(game.Events.Snapshot.InputLocked);
        Assert.Throws<InvalidOperationException>(() => game.CaptureGameSave());
        Assert.Equal(Facing.Left, Assert.Single(game.Actors).Facing);
        Assert.True(EventProductCommands.Activate(game).Accepted);
        game.Tick(null);
        Assert.False(game.Events.IsActive);
        Assert.Equal(partner.MaxHp, game.Party.Slots[0]!.CurrentHp);
        Assert.Equal(35, Assert.Single(game.Party.Slots[0]!.Moves).CurrentPp);
        Assert.Equal(PrimaryStatusCondition.None, game.Party.Slots[0]!.Status.Condition);
        Assert.Equal(bagFull ? ushort.MaxValue : 1, game.GameState.Inventory.Count(ItemId.Potion));
        Assert.Contains(NativeWorldAdapter.FlagKey("met-guide"), game.WorldSnapshot.Flags);
        Assert.Equal(bagFull ? 2 : 1, game.WorldSnapshot.Vars[NativeWorldAdapter.VariableKey("received")]);

        Assert.True(EventProductCommands.Activate(game).Accepted);
        Assert.Equal(bagFull ? "Room was unavailable." : "Good to see you again.", game.Events.Snapshot.Dialogue!.Text);
        Assert.True(EventProductCommands.Activate(game).Accepted);
        game.Tick(null);
        Assert.DoesNotContain(NativeWorldAdapter.FlagKey("met-guide"), game.WorldSnapshot.Flags);
        Assert.Equal(Facing.Right, game.Snapshot.Facing);
    }

    [Fact]
    public void AuthoredAndHistoricalMapsShareCatalogueAndNativeStateSurvivesSave()
    {
        var (maps, _, _, _, _) = LegalNewGameTests.Content();
        var current = Create(maps.Maps);
        Assert.Same(maps.Find("MAP_LITTLEROOT_TOWN"), current.Catalogue.Find("MAP_LITTLEROOT_TOWN"));
        Assert.Equal("native-fixture", current.Catalogue.Find("MAP_FORGE_FIXTURE")!.AuthoredPackageId);
        Assert.False(current.IsCampaign);
        FaceUp(current);
        EventProductCommands.Activate(current);
        EventProductCommands.Activate(current);
        current.Tick(null);

        Step(current, Facing.Right);
        Step(current, Facing.Right);
        Step(current, Facing.Right);
        Step(current, Facing.Right);
        Assert.Equal(new MapPosition("MAP_FORGE_NEIGHBOR", 0, 2), current.WorldSnapshot.Position);
        Step(current, Facing.Left);
        Assert.Equal(new MapPosition("MAP_FORGE_FIXTURE", 4, 2), current.WorldSnapshot.Position);

        Step(current, Facing.Down);
        Assert.Equal(new MapPosition("MAP_FORGE_INTERIOR", 1, 1), current.WorldSnapshot.Position);
        Step(current, Facing.Down);
        Step(current, Facing.Up);
        Assert.Equal(new MapPosition("MAP_FORGE_FIXTURE", 4, 3), current.WorldSnapshot.Position);

        var saved = GameSaveSerializer.Decode(GameSaveSerializer.Encode(current));
        var loaded = current.CreateGameSaveCandidate(saved, advanceBerryTime: false);
        Assert.Equal(current.WorldSnapshot.Position, loaded.WorldSnapshot.Position);
        Assert.Contains(NativeWorldAdapter.FlagKey("met-guide"), loaded.WorldSnapshot.Flags);
        Assert.Equal(1, loaded.GameState.Inventory.Count(ItemId.Potion));
    }

    [Fact]
    public void PackagePathsUseDistinctPreferencesAndSaveDirectories()
    {
        string root = Path.GetFullPath("fixture");
        string[] arguments = ["--developer-mode"];
        var ordinary = GameLaunchStorage.Resolve(root, []);
        var developer = GameLaunchStorage.Resolve(root, arguments);
        var forge = GameLaunchStorage.ResolveForge(root, arguments, "native-fixture");
        var second = GameLaunchStorage.ResolveForge(root, arguments, "Native-fixture");
        Assert.NotEqual(ordinary.SaveDirectory, forge.SaveDirectory);
        Assert.NotEqual(developer.SaveDirectory, forge.SaveDirectory);
        Assert.False(forge.SaveDirectory.Equals(second.SaveDirectory, StringComparison.OrdinalIgnoreCase));
        Assert.False(forge.PreferencesDirectory.Equals(second.PreferencesDirectory, StringComparison.OrdinalIgnoreCase));
        Assert.Equal("world.json", forge.SaveSlot);
        Assert.Throws<InvalidOperationException>(() => GameLaunchStorage.ResolveForge(root, [], "native-fixture"));
    }

    [Fact]
    public void StepTriggerUsesCompletedMovementAndRetainsItsVariableConditionAfterReload()
    {
        var project = TriggerProject();
        var content = NativeWorldAdapter.Adapt(project, new string('a', 64));
        string map = project.Maps[0].Id;
        string variable = NativeWorldAdapter.VariableKey("trail-state");
        var ineligible = new TraversalSession(content.Maps, map, 1, 2, Facing.Right,
            diagnosticVariables: new Dictionary<string, int> { [variable] = 2 }, eventContent: content.Events);
        Step(ineligible, Facing.Right);
        Assert.False(ineligible.Events!.IsActive);
        Assert.Equal(2, ineligible.WorldSnapshot.Vars[variable]);

        var game = new TraversalSession(content.Maps, map, 1, 2, Facing.Right, eventContent: content.Events);
        game.Tick(Facing.Right);
        Assert.Equal("Walking", game.Snapshot.Phase);
        Assert.False(game.Events!.IsActive);
        while (game.Snapshot.Phase == "Walking") game.Tick(null);
        Assert.True(game.Events.IsActive);
        Assert.Equal("Follow the trail.", game.Events.Snapshot.Dialogue?.Text);
        Assert.NotNull(game.SaveBlockedReason);
        long step = game.Snapshot.StepId;
        game.Tick(Facing.Right);
        Assert.Equal(step, game.Snapshot.StepId);
        Assert.True(EventProductCommands.Activate(game).Accepted);
        game.Tick(null);
        Assert.Equal(1, game.WorldSnapshot.Vars[variable]);

        var restored = game.CreateGameSaveCandidate(GameSaveSerializer.Decode(GameSaveSerializer.Encode(game)));
        Assert.Equal(new MapPosition(map, 2, 2), restored.WorldSnapshot.Position);
        Assert.Equal(1, restored.WorldSnapshot.Vars[variable]);
        Step(restored, Facing.Left);
        Step(restored, Facing.Right);
        Assert.False(restored.Events!.IsActive);
    }

    [Theory]
    [InlineData("missing-event", "unknown-event")]
    [InlineData("outside", "unsafe-step-trigger")]
    [InlineData("actor-cell", "unsafe-step-trigger")]
    [InlineData("blocked-cell", "unsafe-step-trigger")]
    [InlineData("invalid-variable", "step-trigger-variable")]
    [InlineData("overlap", "ambiguous-step-trigger")]
    public void InvalidStepTriggerConfigurationReportsAnAuthoringDiagnostic(string change, string diagnostic)
    {
        var project = TriggerProject();
        var map = project.Maps[0];
        var trigger = Assert.Single(map.StepTriggers!);
        map = change switch
        {
            "missing-event" => map with { StepTriggers = [trigger with { Event = "missing" }] },
            "outside" => map with { StepTriggers = [trigger with { At = new(-1, 1) }] },
            "actor-cell" => map with { Actors = [new("guide", trigger.At, NativeFacing.Down, "ground", trigger.Event)] },
            "invalid-variable" => map with { StepTriggers = [trigger with { Variable = "trail state" }] },
            "overlap" => map with { StepTriggers = [trigger, trigger with { Id = "different-checkpoint", Variable = "other-state" }] },
            _ => map
        };
        if (change == "blocked-cell") map.Terrain[map.Index(trigger.At)] = NativeTerrain.Blocked;
        Assert.Contains(NativeContentValidation.Validate(project with { Maps = [map] }, ReadFixtureArt), issue => issue.Code == diagnostic);
    }

    [Fact]
    public void OptionalStepTriggersKeepExistingMapJsonAndAllowExclusiveStatesOnOneCell()
    {
        var project = TriggerProject();
        var map = project.Maps[0];
        var trigger = Assert.Single(map.StepTriggers!);
        byte[] originalMap = NativeContentFiles.Encode(map with { StepTriggers = null });
        Assert.Null(NativeContentFiles.Parse<NativeMap>(originalMap).StepTriggers);
        Assert.DoesNotContain("stepTriggers", System.Text.Encoding.UTF8.GetString(originalMap));
        var multiple = map with { StepTriggers = [trigger, trigger with { Id = "next-stage", Value = 1 }] };
        Assert.Empty(NativeContentValidation.Validate(project with { Maps = [multiple] }, ReadFixtureArt));
    }

    [Fact]
    public void InteractPointIsWalkableAndConsumesItsPickupOnlyAfterInventoryAcceptsIt()
    {
        var project = TriggerProject();
        var map = project.Maps[0] with
        {
            StepTriggers = null,
            InteractPoints = [new("buried-item", new(2, 2), "pickup", "collected")],
            Events = [new("pickup", [
                new GiveItemAction((ushort)ItemId.Revive, 1, [new EndEventAction()]),
                new SetFlagAction("collected")
            ])]
        };
        project = project with { Maps = [map] };
        Assert.Empty(NativeContentValidation.Validate(project, ReadFixtureArt));
        var content = NativeWorldAdapter.Adapt(project, new string('a', 64));
        var game = new TraversalSession(content.Maps, map.Id, 1, 2, Facing.Right, eventContent: content.Events);
        string receipt = NativeWorldAdapter.FlagKey("collected");
        Assert.Equal("Revive", CampaignItemServices.Describe(ItemId.Revive).Name);
        Assert.Equal("Ether", CampaignItemServices.Describe(ItemId.Ether).Name);
        Assert.Empty(game.Actors);
        Step(game, Facing.Right);
        Assert.Equal(new MapPosition(map.Id, 2, 2), game.WorldSnapshot.Position);
        Assert.Equal(0, game.GameState.Inventory.Count(ItemId.Revive));

        Step(game, Facing.Left);
        game.TryCommand(Facing.Right);
        while (game.Snapshot.Phase == "Turning") game.Tick(null);
        Assert.True(game.GameState.Inventory.TryAdd(ItemId.Revive, ushort.MaxValue));
        Assert.True(EventProductCommands.Activate(game).Accepted);
        game.Tick(null);
        Assert.DoesNotContain(receipt, game.WorldSnapshot.Flags);
        Assert.True(game.GameState.Inventory.TryRemove(ItemId.Revive, ushort.MaxValue));
        Assert.True(EventProductCommands.Activate(game).Accepted);
        game.Tick(null);

        var loaded = game.CreateGameSaveCandidate(GameSaveSerializer.Decode(GameSaveSerializer.Encode(game)));
        Assert.Contains(receipt, loaded.WorldSnapshot.Flags);
        Assert.False(EventProductCommands.Activate(loaded).Accepted);
        Assert.Equal(1, loaded.GameState.Inventory.Count(ItemId.Revive));
    }


    [Fact]
    public void AStatueCanBeReadFromItsAdjacentCellWhileItStillBlocksWalking()
    {
        var project = TriggerProject();
        var map = project.Maps[0] with
        {
            StepTriggers = null,
            InteractPoints = [new("statue", new(2, 2), "read-statue")],
            Events = [new("read-statue", [new SetFlagAction("read")])]
        };
        map.Terrain[map.Index(new(2, 2))] = NativeTerrain.Blocked;
        project = project with { Maps = [map] };
        Assert.Empty(NativeContentValidation.Validate(project, ReadFixtureArt));
        var content = NativeWorldAdapter.Adapt(project, new string('a', 64));
        var game = new TraversalSession(content.Maps, map.Id, 1, 2, Facing.Right, eventContent: content.Events);
        Assert.Equal((byte)1, game.EffectiveCell(2, 2)!.Collision);
        Assert.True(EventProductCommands.Activate(game).Accepted);
        game.Tick(null);
        Assert.Contains(NativeWorldAdapter.FlagKey("read"), game.WorldSnapshot.Flags);
        Assert.Equal(new MapPosition(map.Id, 1, 2), game.WorldSnapshot.Position);
    }

    private static NativeProject TriggerProject()
    {
        string?[] tiles = Enumerable.Repeat<string?>("ground", 25).ToArray();
        var map = new NativeMap("MAP_FORGE_TRAIL", "Forge Trail", 5, 5, "tiles", new(1, 2),
            Enumerable.Repeat(NativeTerrain.Walk, 25).ToArray(), [new("ground", false, tiles)])
        {
            Events = [new("trail-checkpoint", [new SetVariableAction("trail-state", 1), new SayAction("Follow the trail.")])],
            StepTriggers = [new("checkpoint", new(2, 2), "trail-checkpoint", "trail-state", 0)]
        };
        return new(1, "native-trigger", "Step trigger fixture",
            [new("tiles", "tiles.png", "Synthetic PNG for trigger validation tests.", [new("ground", 0, 0)])], [map]);
    }

    private static byte[] ReadFixtureArt(string _) => ForgePng.Write(new(16, 16, new byte[16 * 16 * 4]));

    private static TraversalSession Create(IEnumerable<WorldMap>? historical = null)
    {
        static NativeMap Map(string id) => new(id, id, 5, 5, "tiles", new(1, 2),
            Enumerable.Repeat(NativeTerrain.Walk, 25).ToArray(), []);
        var garden = Map("MAP_FORGE_FIXTURE") with
        {
            Actors = [new("guide", new(1, 1), NativeFacing.Down, "npc", "talk")],
            Connections = [new(NativeFacing.Right, "MAP_FORGE_NEIGHBOR")],
            Warps = [new("inside", new(4, 3), "MAP_FORGE_INTERIOR", "outside")],
            Events = [new("talk",
            [new IfFlagAction("met-guide", false,
            [
                new FaceActorAction("guide", NativeFacing.Left),
                new SetVariableAction("received", 1),
                new GiveItemAction((ushort)ItemId.Potion, 1, [new SetVariableAction("received", 2)]),
                new SetFlagAction("met-guide"),
                new IfVariableAction("received", 1, [new SayAction("Take a potion.")], [new SayAction("Make room first.")]),
                new HealPartyAction()
            ],
            [
                new IfVariableAction("received", 1, [new SayAction("Good to see you again.")], [new SayAction("Room was unavailable.")]),
                new FaceActorAction("PLAYER", NativeFacing.Right),
                new SetFlagAction("met-guide", false)
            ])])]
        };
        var neighbor = Map("MAP_FORGE_NEIGHBOR") with { Connections = [new(NativeFacing.Left, garden.Id)] };
        var inside = Map("MAP_FORGE_INTERIOR") with { Warps = [new("outside", new(1, 1), garden.Id, "inside")] };
        garden.Terrain[garden.Index(new(4, 3))] = NativeTerrain.Portal;
        inside.Terrain[inside.Index(new(1, 1))] = NativeTerrain.Portal;
        var content = NativeWorldAdapter.Adapt(new(1, "native-fixture", "Fixture", [], [garden, neighbor, inside]), new string('a', 64), historical);
        return new TraversalSession(content.Maps, garden.Id, 1, 2, eventContent: content.Events,
            warpResources: map => map.AuthoredPackageId is not null
                ? WarpResourceStatus.Available : new(false, "Destination is outside the Forge package."));
    }

    private static void FaceUp(TraversalSession game)
    {
        game.Tick(Facing.Up);
        for (int tick = 0; tick < TraversalSession.TurnTicks; tick++) game.Tick(null);
        Assert.Equal(Facing.Up, game.Snapshot.Facing);
    }

    private static void Step(TraversalSession game, Facing direction)
    {
        long from = game.Snapshot.StepId;
        for (int tick = 0; tick < 32 && game.Snapshot.StepId == from; tick++) game.Tick(direction);
        Assert.Equal(from + 1, game.Snapshot.StepId);
        for (int tick = 0; tick < 180 && game.SaveBlockedReason is not null; tick++) game.Tick(null);
        Assert.Null(game.SaveBlockedReason);
    }
}
