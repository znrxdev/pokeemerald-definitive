using System.Text.Json;
using Emerald.Battle;
using Emerald.Content;
using Emerald.Core;
using Emerald.Forge.Core;
using Emerald.MapImport;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class PokemonCenterNurse005Tests
{
    private const string Oldale = "MAP_OLDALE_TOWN_POKEMON_CENTER_1F";
    private const string Petalburg = "MAP_PETALBURG_CITY_POKEMON_CENTER_1F";
    private const string Rustboro = "MAP_RUSTBORO_CITY_POKEMON_CENTER_1F";
    private static string Corpus(string file) => Path.Combine(AppContext.BaseDirectory, "Petalburg002", file);
    private static SourceEventBundle ReadBundle(string file) => JsonSerializer.Deserialize<SourceEventBundle>(
        File.ReadAllText(file), EventContentCatalog.JsonOptions)!;
    private static WorldMap ReadPetalburgCenter() => ImportedWorldAdapter.Adapt(
        JsonSerializer.Deserialize<ImportedMap>(File.ReadAllText(Corpus("Center.json")))!);

    private static WorldMap ReadWestMap(string file) => ImportedWorldAdapter.Adapt(
        JsonSerializer.Deserialize<ImportedMap>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "WestWorld", file)))!);

    [Theory]
    [InlineData(Oldale, false)]
    [InlineData(Oldale, true)]
    [InlineData(Petalburg, false)]
    [InlineData(Petalburg, true)]
    [InlineData(Rustboro, false)]
    [InlineData(Rustboro, true)]
    public void SourceNurseChoiceAndHealingWaitUseTheActualParty(string map, bool accept) =>
        CheckNurse(map, accept, null);

    [Theory]
    [InlineData(Oldale, false)]
    [InlineData(Oldale, true)]
    [InlineData(Petalburg, false)]
    [InlineData(Petalburg, true)]
    [InlineData(Rustboro, false)]
    [InlineData(Rustboro, true)]
    public void NativeCenterUsesTheEditedPromptAndPreservesHealingAndRefusal(string map, bool accept)
    {
        string root = CampaignRoot();
        string folder = map switch
        {
            Oldale => "OldaleCampaign",
            Petalburg => "PetalburgServices",
            Rustboro => "RustboroServices",
            _ => throw new ArgumentOutOfRangeException(nameof(map))
        };
        var source = ForgeWorkspace.Open(Path.Combine(root, "content", "authored", "maps", folder, "project.json"));
        var area = Assert.Single(source.Project.Maps, candidate => candidate.Id == map);
        var nurse = Assert.Single(area.Events, item => item.PokemonCenter is not null);
        var edited = ForgeWorkspace.PutEvent(source.Project, map, nurse with { PokemonCenter = new("Rest your team here?") });
        var history = HistoricalCampaign.Load(file => File.ReadAllBytes(Path.Combine(root, "src", "Emerald.Godot", "Events", file)));
        var catalog = map == Rustboro
            ? history.CreateCatalog(ProjectPokemonCenters.Bind(
                new WorldMapCatalogue([ReadWestMap("RustboroCenter.json"), ReadWestMap("RustboroCity.json")]),
                history.CenterBindings, history.Bundles).Bundle, PokemonCenterMaintenance001.Content())
            : history.CreateCatalog();
        var original = catalog.Dialogue(NativeWorldAdapter.NursePrompt);
        var worlds = edited.Maps.Select(item => PokemonCenterMaintenance001.Apply(LegacyWorkspace.Open(root, item.CampaignBase!).World));
        var adapted = NativeWorldAdapter.Adapt(edited, source.Fingerprint, worlds, catalog);
        Assert.Same(original, adapted.Events.Dialogue(original.Id));
        Assert.True(adapted.Events.IsAuthoredProgram(nurse.CampaignScript));
        CheckNurse(map, accept, adapted);
    }

    private static void CheckNurse(string map, bool accept, NativeTraversalContent? native)
    {
        var (source, healLocation) = map switch
        {
            Petalburg => (ReadPetalburgCenter(), "HEAL_LOCATION_PETALBURG_CITY"),
            Rustboro => (ReadWestMap("RustboroCenter.json"), "HEAL_LOCATION_RUSTBORO_CITY"),
            _ => (LegalNewGameTests.Content().Maps.Find(map)!, "HEAL_LOCATION_OLDALE_TOWN")
        };
        bool afterRival = map != Oldale;
        var destination = SourceWhiteoutRules067.Destination(healLocation);
        var nurseId = destination.Healer;
        var nurse = source.Objects.Single(actor => actor.LocalId == nurseId);
        var entry = TraversalSession.ScriptFor(nurse);
        var center = PokemonCenterMaintenance001.Apply(source);
        var maps = new WorldMapCatalogue(map == Rustboro ? [center, ReadWestMap("RustboroCity.json")] : [center]);
        var bundle = ReadBundle(Path.Combine(LegalNewGameTests.Root, "Events", "oldale-healing-005.json"));
        if (afterRival)
        {
            var extras = ReadBundle(Corpus("CenterEvents.json"));
            bundle = bundle with
            {
                Events = [.. bundle.Events, .. extras.Events],
                Dialogues = bundle.Dialogues.Concat(extras.Dialogues).GroupBy(dialogue => dialogue.Id)
                    .Select(group => group.Last()).ToArray()
            };
        }
        var resume = ReadBundle(Path.Combine(LegalNewGameTests.Root,"Events","center-resume-002.json"));
        bundle = bundle with { Events = [..bundle.Events,..resume.Events] };
        SourceMapScriptDefinition[]? scripts = null;
        if (map == Rustboro)
        {
            string bindings = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "WestWorld", "center-bindings.json"));
            var bound = ProjectPokemonCenters.Bind(maps, bindings, [bundle]);
            scripts = bound.MapScripts;
            bundle = bundle with { Events = [..bundle.Events, ..bound.Bundle.Events] };
        }
        else if (map == Petalburg)
        {
            scripts = JsonSerializer.Deserialize<SourceMapScriptDefinition[]>(File.ReadAllText(Corpus("CenterLifecycle.json")))!;
        }
        var content = new EventContentCatalog(bundle, movementEnabled: true, sourceObjectsEnabled: true,
            sceneServicesEnabled: true);
        if (native is not null)
        {
            content = native.Events;
            maps = native.Maps;
        }
        var world = new WorldState(map, 7, 4, Facing.Up, maps);
        world.MarkFreshNewGame();
        world.SetPlayerIdentity("HOENN", 1);
        var objects = new NativeObjectRegistry();
        objects.EnterMap(map, world,
            [new(map, nurse.LocalId, nurse.GraphicsId, nurse.X, nurse.Y, Facing.Down,
                nurse.MovementType, entry, "", "source", nurse.Flag)]);

        var generator = new Sfc32Random(7);
        var member = CampaignBattleRules066.Create(map == Petalburg ? SpeciesId.Treecko : SpeciesId.Mudkip, 5, ref generator) with
        {
            CurrentHp = 0,
            Status = new(PrimaryStatusCondition.Poison),
            OriginalTrainerId = 75
        };
        member = member with { Moves = member.Moves.Select(move => move with { CurrentPp = 0 }).ToArray() };
        var party = new PartyState([member]);
        if (afterRival)
        {
            var second = SourceProgressionRules067.CreateOrdinaryWild(SpeciesId.Lotad, 3, ref generator);
            party.Add(second with { CurrentHp = 1, Status = new(PrimaryStatusCondition.Paralysis) });
        }
        var owner = new ApplicationGameState(party, generator.Capture());
        if (afterRival)
        {
            owner.CampaignServices005 = new(party) { Acquisition006 = CampaignAcquisitionState006.Fresh() };
            owner.CampaignServices005.Acquisition006.ReceiveSourcePokedex();
            world.SetFlag("FLAG_ADVENTURE_STARTED");
            world.SetFlag("FLAG_SYS_POKEDEX_GET");
            world.SetVar("VAR_BIRCH_LAB_STATE", 5);
        }
        var before = owner.RandomState;
        var events = new WorldEventSession(world, objects, content, owner, options: new(TextSpeed.Instant));
        if (scripts is not null)
        {
            var lifecycle = new MapLifecycleSession(world, events, scripts, full: true);
            lifecycle.EnterMap();
            for(int tick=0;tick<6;tick++)lifecycle.Tick();
            Assert.Equal("Ready", lifecycle.Snapshot.Phase);
            Assert.Equal("CableClub_OnResume",events.Snapshot.EventId);
            Assert.Equal("EventCompleted",events.Snapshot.LastResult);
            Assert.Equal(healLocation, world.Respawn);
            Assert.Equal(new HealPosition067(map, 7, 4), destination.Arrival);
            Assert.Equal(nurseId, destination.Healer);
            var blocked = Assert.Single(maps.Find(map)!.Objects, actor => actor.LocalId == PokemonCenterMaintenance001.LocalId);
            Assert.Equal((1, 6), ((int)blocked.X, (int)blocked.Y));
            Assert.Equal(1, PokemonCenterMaintenance001.SourceVisualPriority(maps.Find(map)!, blocked));
        }

        var start = events.Interact(avatarBusy: false);
        Assert.True(start.Accepted, start.Reason);
        if (native is not null)
        {
            Assert.Equal("Rest your team here?", events.Snapshot.Dialogue?.Text);
            Assert.EndsWith("/pokemonCenter", events.LastActionSource);
        }
        int? firstBall = null, fanfareStart = null, healed = null;
        bool selected = false, sawBow = false;
        for (int tick = 1; tick <= 900 && events.IsActive; tick++)
        {
            events.Tick(tick, null);
            Assert.False(events.Snapshot.LastResult.StartsWith("EventFailed", StringComparison.Ordinal),
                events.Snapshot.LastResult);
            if (events.PokemonCenterHeal005?.Balls.Count > 0) firstBall ??= tick;
            if (events.Fanfare?.Snapshot?.Identity == "MUS_HEAL") fanfareStart ??= tick;
            if (party.Slots[0]!.CurrentHp > 0) healed ??= tick;
            sawBow |= events.MovementPoses.Any(pose => pose.Command == "nurse_joy_bow");
            if (events.Choice is { } choice)
            {
                // Acknowledge each printed intro page before submitting the source choice.
                if (events.Snapshot.Dialogue is { } text && (!text.TextComplete || text.Page < text.PageCount))
                    events.Confirm(text.ExecutionId, text.Revision);
                else
                {
                    var result = events.SelectChoice(choice.ExecutionId, choice.Revision, accept);
                    Assert.True(result.Accepted, result.Reason + " " + JsonSerializer.Serialize(events.Snapshot.Trace));
                    selected = true;
                }
            }
            else if (events.Snapshot is { Dialogue: { } text } snapshot &&
                snapshot.Phase is "SuspendedForChoice" or "SuspendedForText")
                events.Confirm(text.ExecutionId, text.Revision);
        }

        Assert.True(selected);
        Assert.False(events.IsActive, events.Snapshot.LastResult);
        Assert.Equal("EventCompleted", events.Snapshot.LastResult);
        Assert.Equal(owner.RandomState, before);
        Assert.Equal(member.Personality, party.Slots[0]!.Personality);
        Assert.Equal(member.OriginalTrainerId, party.Slots[0]!.OriginalTrainerId);
        Assert.Equal(accept ? 1 : 0, world.GetVar("GAME_STAT_GAME_STAT_USED_POKECENTER"));

        if (!accept)
        {
            Assert.Same(member, party.Slots[0]);
            Assert.Null(firstBall);
            Assert.Null(fanfareStart);
            Assert.Null(healed);
            Assert.False(sawBow);
            return;
        }

        Assert.Equal(32 + (party.Count - 1) * 25, fanfareStart - firstBall);
        Assert.True(healed - fanfareStart >= 161);
        Assert.True(sawBow);
        var restored = party.Slots[0]!;
        Assert.Equal(restored.MaxHp, restored.CurrentHp);
        Assert.Equal(PrimaryStatusCondition.None, restored.Status.Condition);
        Assert.All(restored.Moves, move => Assert.Equal(move.MaxPp, move.CurrentPp));
        Assert.Equal(party.Count, events.Sounds!.Requests.Count(cue => cue.Identity == "SE_BALL"));
        Assert.All(party.Slots.OfType<PartyPokemon>(), pokemon =>
        {
            Assert.Equal(pokemon.MaxHp, pokemon.CurrentHp);
            Assert.Equal(PrimaryStatusCondition.None, pokemon.Status.Condition);
        });
    }

    [Fact]
    public void SourceCenterConsolesOpenTheSameOriginalPcMenu()
    {
        var owner = LegalNewGameTests.New(PlayerAvatar.May).GameState;
        var content = new EventContentCatalog(
            ReadBundle(Path.Combine(LegalNewGameTests.Root, "Events", "pc-opening-005-r3.json")),
            movementEnabled: true, sourceObjectsEnabled: true, sceneServicesEnabled: true);
        var sources = new[] { LegalNewGameTests.Content().Maps.Find(Oldale)!, ReadPetalburgCenter(),
            ReadWestMap("RustboroCenter.json") };
        var before = owner.RandomState;
        foreach (var map in sources)
        {
            var pc = Assert.Single(map.Cells, cell => cell.Behavior == 0x83);
            var world = new WorldState(map.Id, checked((ushort)pc.X), checked((ushort)(pc.Y + 1)), Facing.Up,
                new WorldMapCatalogue([map]));
            world.MarkFreshNewGame();
            world.SetPlayerIdentity("HOENN", 1);
            var registry = new NativeObjectRegistry();
            registry.EnterMap(map.Id, world, []);
            var events = new WorldEventSession(world, registry, content, owner, options: new(TextSpeed.Instant));
            Assert.True(events.Interact(false).Accepted, events.Snapshot.LastResult);
            var menus = events.Menus001!;
            int tick = 0;
            while (++tick < 220 && menus.Page != "PCMain")
            {
                if (events.Snapshot.Dialogue is { } dialogue)
                    events.Confirm(dialogue.ExecutionId, dialogue.Revision);
                events.Tick(tick, null);
            }
            Assert.Equal("PCMain", menus.Page);
            Assert.Equal(new[] { "SOMEONE'S PC", "HOENN's PC", "LOG OFF" }, menus.Snapshot.Entries);
            Assert.Contains(events.Sounds!.Requests, cue => cue.Identity == "SE_PC_ON");
            Assert.True(menus.Handle(menus.Snapshot.Revision, CampaignMenuCommand001.Cancel));
            while (++tick < 400 && events.IsActive) events.Tick(tick, null);
            Assert.False(events.IsActive, events.Snapshot.LastResult);
            Assert.Equal(before, owner.RandomState);
            Assert.Equal(0, owner.CampaignServices005!.Storage.Count);
        }
    }

    private static string CampaignRoot()
    {
        var checkout = new DirectoryInfo(AppContext.BaseDirectory);
        while (checkout is not null && !File.Exists(Path.Combine(checkout.FullName, "content", "authored", "hoenn.json")))
            checkout = checkout.Parent;
        Assert.NotNull(checkout);
        return checkout.FullName;
    }

    [Theory]
    [InlineData(Petalburg, "HEAL_LOCATION_PETALBURG_CITY")]
    [InlineData(Rustboro, "HEAL_LOCATION_RUSTBORO_CITY")]
    public void WhiteoutReturnsToTheSharedNurseAndReloadsTheSourceLocation(string center, string heal)
    {
        const string route = "MAP_ROUTE102";
        var routeMap = LegalNewGameTests.Content().Maps.Find(route)!;
        var maps = new WorldMapCatalogue([routeMap, PokemonCenterMaintenance001.Apply(ReadPetalburgCenter())]);
        var sourceBundles = new[]
        {
            ReadBundle(Path.Combine(LegalNewGameTests.Root, "Events", "whiteout-events-067.json")),
            ReadBundle(Path.Combine(LegalNewGameTests.Root, "Events", "oldale-healing-005.json")),
            ReadBundle(Path.Combine(LegalNewGameTests.Root, "Events", "center-resume-002.json")),
            ReadBundle(Corpus("CenterEvents.json"))
        };
        var content = new EventContentCatalog(new(1,
            sourceBundles.SelectMany(bundle => bundle.Events).GroupBy(eventEntry => eventEntry.Id).Select(group => group.Last()).ToArray(),
            sourceBundles.SelectMany(bundle => bundle.Dialogues).GroupBy(dialogue => dialogue.Id).Select(group => group.Last()).ToArray(),
            sourceBundles[0].MacroSourceSha256), movementEnabled: true, sourceObjectsEnabled: true, sceneServicesEnabled: true);
        var mapScripts = JsonSerializer.Deserialize<SourceMapScriptDefinition[]>(File.ReadAllText(Corpus("CenterLifecycle.json")))!;
        if (center == Rustboro)
        {
            string root = CampaignRoot();
            var source = ForgeWorkspace.Open(Path.Combine(root, "content", "authored", "maps", "RustboroServices", "project.json"));
            var history = HistoricalCampaign.Load(file => File.ReadAllBytes(Path.Combine(root, "src", "Emerald.Godot", "Events", file)));
            var worlds = source.Project.Maps.Select(item => PokemonCenterMaintenance001.Apply(
                LegacyWorkspace.Open(root, item.CampaignBase!).World)).Append(routeMap).Append(ReadWestMap("RustboroCity.json")).ToArray();
            var bound = ProjectPokemonCenters.Bind(new WorldMapCatalogue(worlds), history.CenterBindings, history.Bundles);
            var native = NativeWorldAdapter.Adapt(source.Project, source.Fingerprint, worlds,
                history.CreateCatalog(bound.Bundle, PokemonCenterMaintenance001.Content()));
            mapScripts = bound.MapScripts;
            content = native.Events;
            maps = native.Maps;
            Assert.Equal(source.Project.Id, maps.Find(center)!.AdaptedByPackage);
        }
        var rng = new Sfc32Random(3);
        var starter = CampaignBattleRules066.Create(SpeciesId.Mudkip, 5, ref rng);
        var member = starter with
        {
            CurrentHp = 1,
            Moves = starter.Moves.Where(move => move.MoveId == (int)MoveId.Growl).ToArray()
        };
        var party = new PartyState([member]);
        party.SelectActive(0);
        var bootstrap = new TraversalSession(maps, route, 39, 4, Facing.Left, eventContent: content,
            warpResources: _ => new(true, "verified source maps"), gameState: new(party, rng.Capture(), new(3000)),
            mapScripts: mapScripts, options: new(TextSpeed.Instant));
        // Controlled setup represents the previous source center visit. The
        // encounter, loss, warp, healing and disk reload use product services.
        var scene = new WorldScenePersistentState(true, null, heal, [], [], null, null, []);
        var campaign = new CampaignStateV1(NewGameSessionFactory.RngContract, scene, new(true, 720), [],
            [1234, null, null, null, null, null]);
        var session = bootstrap.CreateGameSaveCandidate(bootstrap.CaptureGameSave(), new(1234), campaign);
        for (int i = 0; i < 100 && session.WildMenu is null; i++)
        {
            Facing direction = session.Snapshot.X == 39 ? Facing.Left : Facing.Right;
            for (int tick = 0; tick < TraversalSession.WalkTicks && session.WildMenu is null; tick++)
                session.Tick(direction);
        }
        Assert.NotNull(session.WildMenu);
        Sfc32State? defeatedRandom = null;
        for (int i = 0; i < 32 && !session.RecoveryOwnsInput; i++)
        {
            var wild = session.WildMenu!.Snapshot;
            if (wild.Outcome == nameof(EncounterOutcome.Lost)) defeatedRandom ??= session.GameState.RandomState;
            Assert.True(session.SubmitWildCommand(wild.ExecutionId, wild.Revision, CampaignBattleCommand.Confirm));
        }
        Assert.NotNull(defeatedRandom);
        Assert.True(session.RecoveryOwnsInput, session.WildFailure);
        for (int i = 0; i < 900 && session.RecoveryOwnsInput; i++)
        {
            if (session.Events?.Snapshot.Dialogue is { } dialogue)
                session.Events.Confirm(dialogue.ExecutionId, dialogue.Revision);
            session.Tick(null);
        }
        Assert.Equal("Completed", session.Whiteout?.Phase);
        Assert.Equal(new Emerald.World.MapPosition(center, 7, 4), session.WorldSnapshot.Position);
        Assert.Equal(2960u, session.GameState.Wallet.Money);
        Assert.Equal(defeatedRandom, session.GameState.RandomState);
        Assert.Equal(member.Personality, session.Party.Active!.Personality);
        Assert.Equal(session.Party.Active.MaxHp, session.Party.Active.CurrentHp);
        Assert.Contains(session.Events!.Sounds!.Requests, cue => cue.Identity == "SE_BALL");
        Assert.Equal("MUS_HEAL", session.Events.Fanfare!.Snapshot?.Identity);

        var store = new GameSaveStore(Path.Combine(Path.GetTempPath(), "Campaign002Center", Guid.NewGuid().ToString("N")));
        Assert.True(store.Save("whiteout.json", session).Success);
        var load = store.Load("whiteout.json", session);
        Assert.True(load.Success, load.Reason);
        Assert.Equal(heal, load.Candidate!.Respawn);
        Assert.Equal(session.GameState.PlayerIdentity, load.Candidate.GameState.PlayerIdentity);
        Assert.Equal(session.GameState.RandomState, load.Candidate.GameState.RandomState);
        Assert.Equal(session.WorldSnapshot.Position, load.Candidate.WorldSnapshot.Position);
    }
}
