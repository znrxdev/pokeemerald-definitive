using Emerald.Content;
using Emerald.World;
using Xunit;
using MapPosition = Emerald.World.MapPosition;

namespace Emerald.Application.Tests;

public sealed class NativeCampaignWorldTests
{
    private const string LegacyMapId = "MAP_LEGACY_FIXTURE";
    private const string NativeMapId = "MAP_NATIVE_FIXTURE";

    [Theory]
    [InlineData(2, 4, true)]
    [InlineData(1, 2, false)] // existing native actor
    [InlineData(2, 3, false)] // entry tile
    [InlineData(6, 4, false)] // beyond the wall
    public void NewInteriorKeepsTheOldExitAndActorIdentity(int x, int y, bool valid)
    {
        using var files = new Installation();
        var package = files.Add("room", NativeMapId);
        var original = LegacyMap() with
        {
            AdaptedByPackage = "previous",
            Objects = [new WorldObject("host", "person", 3, 4, 3, "FACE_DOWN", "0", "{}") { AuthoredScript = "host-talk" }],
            Warps = [new(2, 5, "MAP_CITY", 0, "{}")]
        };
        var town = LegacyMap() with { Id = "MAP_CITY", Warps = [new(1, 1, LegacyMapId, 0, "{}")] };
        var installed = files.Install(new(1, [package])
        {
            Interiors = [new(LegacyMapId, NativeMapId, [new(2, 3)], new() { ["host"] = new(x, y) })]
        });
        NativeCampaignWorld Mount() => NativeCampaignWorld.Mount(new([original, town]), Events(), installed);
        if (!valid)
        {
            Assert.Throws<InvalidDataException>(Mount);
            return;
        }
        var maps = Mount().Maps;
        Assert.Equal(NativeMapId, Assert.Single(maps.Find("MAP_CITY")!.Warps).DestinationMap);
        Assert.Equal(original, maps.Find(LegacyMapId));
        var room = maps.Find(NativeMapId)!;
        Assert.Equal("MAP_CITY", Assert.Single(room.Warps).DestinationMap);
        var host = Assert.Single(room.Objects, actor => actor.LocalId == "host");
        Assert.Equal("host-talk", host.AuthoredScript);
        Assert.Equal((x, y), ((int)host.X, (int)host.Y));
    }

    [Fact]
    public void InstalledCampaignConnectsNormalSaveAndKeepsProgressFromEachPackage()
    {
        using var files = new Installation();
        var first = files.Add("first", NativeMapId);
        var second = files.Add("second", "MAP_NATIVE_SECOND");
        var installed = files.Install(new(1, [first, second])
        {
            Connections = [new(LegacyMapId, NativeMapId, NativeFacing.Right, 1),
                new(NativeMapId, "MAP_NATIVE_SECOND", NativeFacing.Right)]
        });
        var legacy = new WorldMapCatalogue([LegacyMap()]);
        var old = Session(new(legacy, Events(), []), LegacyMapId, 5, 3, Facing.Right);
        var oldSave = old.CaptureGameSave();
        var mount = NativeCampaignWorld.Mount(legacy, Events(), installed);
        Assert.Empty(legacy.Find(LegacyMapId)!.Connections);
        Assert.Equal(new NativePoint(7, 1), Assert.Single(mount.ConnectedComponents)[NativeMapId]);
        Assert.NotNull(mount.Events.AuthoredTrainer(NativeWorldAdapter.AuthoredTrainerKey("first", "same-trainer")));
        Assert.NotNull(mount.Events.AuthoredTrainer(NativeWorldAdapter.AuthoredTrainerKey("second", "same-trainer")));
        Assert.True(mount.Events.IsAuthoredProgram($"forge:{NativeMapId}:guide"));
        Assert.True(mount.Events.IsAuthoredProgram("forge:MAP_NATIVE_SECOND:guide"));

        var game = Session(mount, LegacyMapId, 5, 3, Facing.Right).CreateGameSaveCandidate(oldSave);
        Assert.Equal(new MapPosition(LegacyMapId, 5, 3), game.WorldSnapshot.Position);
        Step(game, Facing.Right);
        Step(game, Facing.Right);
        Assert.Equal(new MapPosition(NativeMapId, 0, 2), game.WorldSnapshot.Position);
        Assert.True(EventProductCommands.Activate(game).Accepted);
        Assert.Equal("Welcome to the route.", game.Events!.Snapshot.Dialogue!.RawText);
        Assert.True(EventProductCommands.Activate(game).Accepted);
        game.Tick(null);
        Assert.Contains(NativeWorldAdapter.FlagKey("first:met-guide"), game.WorldSnapshot.Flags);
        Assert.DoesNotContain(NativeWorldAdapter.FlagKey("second:met-guide"), game.WorldSnapshot.Flags);

        var storage = GameLaunchStorage.Resolve(files.Root, []);
        Assert.False(storage.DeveloperMode);
        Assert.Equal("gamesave-v1.json", storage.SaveSlot);
        var store = new GameSaveStore(storage.SaveDirectory);
        Assert.True(store.Save(storage.SaveSlot, game).Success);
        var reload = store.Load(storage.SaveSlot, Session(mount, LegacyMapId, 5, 3, Facing.Right));
        Assert.True(reload.Success, reload.Reason);
        var loaded = reload.Candidate!;
        Assert.Equal(new MapPosition(NativeMapId, 0, 2), loaded.WorldSnapshot.Position);
        Assert.Contains(NativeWorldAdapter.FlagKey("first:met-guide"), loaded.WorldSnapshot.Flags);
        Step(loaded, Facing.Left);
        Assert.Equal(new MapPosition(LegacyMapId, 6, 3), loaded.WorldSnapshot.Position);
        Assert.False(store.Load(storage.SaveSlot, Session(new(legacy, Events(), []), LegacyMapId, 5, 3, Facing.Right)).Success);
    }

    [Fact]
    public void SeparateViewCrossingKeepsReciprocalFieldCoordinatesWithoutJoiningLayouts()
    {
        using var files = new Installation();
        var reference = files.Add("first", NativeMapId);
        var installed = files.Install(new(1, [reference])
        {
            Connections = [new NativeCampaignConnection(LegacyMapId, NativeMapId, NativeFacing.Right, 1)
                { SeparateView = true }]
        });
        var mount = NativeCampaignWorld.Mount(new([LegacyMap()]), Events(), installed);
        Assert.Equal(2, mount.ConnectedComponents.Count);
        Assert.Single(ConnectedMapLayout.Place(mount.Maps, LegacyMapId));
        Assert.True(Assert.Single(mount.Maps.Find(NativeMapId)!.Connections).SeparateView);
        var game = Session(mount, LegacyMapId, 6, 4, Facing.Right);
        Step(game, Facing.Right);
        Assert.Equal(new MapPosition(NativeMapId, 0, 3), game.WorldSnapshot.Position);
        Step(game, Facing.Left);
        Assert.Equal(new MapPosition(LegacyMapId, 6, 4), game.WorldSnapshot.Position);
    }

    [Fact]
    public void CampaignWarpsAreReciprocalAndKeepExistingWarpIndices()
    {
        using var files = new Installation();
        var reference = files.Add("first", NativeMapId);
        var installed = files.Install(new(1, [reference])
        {
            Warps = [new(new(LegacyMapId, new(3, 2)), new(NativeMapId, new(4, 4)))]
        });
        var legacy = LegacyMap() with { Warps = [new(1, 1, "MAP_DYNAMIC", 127, "{}") { AuthoredElevation = 3 }] };
        var mount = NativeCampaignWorld.Mount(new([legacy]), Events(), installed);
        Assert.Equal(legacy.Warps[0], mount.Maps.Find(legacy.Id)!.Warps[0]);
        Assert.Equal(1, mount.Maps.Find(NativeMapId)!.Warps[0].DestinationWarpId);
        var game = Session(mount, LegacyMapId, 3, 3, Facing.Up);
        Step(game, Facing.Up);
        Assert.Equal(new MapPosition(NativeMapId, 4, 4), game.WorldSnapshot.Position);
        Step(game, Facing.Left);
        Step(game, Facing.Right);
        Assert.Equal(new MapPosition(LegacyMapId, 3, 2), game.WorldSnapshot.Position);
    }

    [Fact]
    public void ReplacedEdgesKeepOldSaveCoordinatesAndGateTheNorthernPortalUntilProgressPersists()
    {
        const string oldExitId = "MAP_OLD_EXIT";
        const string variable = "stage";
        using var files = new Installation();
        var reference = files.Add("first", NativeMapId, [new SayAction("The passage is open."), new SetVariableAction(variable, 1)]);
        var legacy = LegacyMap() with { Connections = [new(oldExitId, Facing.Right, 0)] };
        var oldExit = LegacyMap() with { Id = oldExitId, Connections = [new(LegacyMapId, Facing.Left, 0)] };
        var oldWorld = new WorldMapCatalogue([legacy, oldExit]);
        var installed = files.Install(new(1, [reference])
        {
            ReplacedConnections = [new(LegacyMapId, oldExitId, NativeFacing.Right)],
            Connections = [new(LegacyMapId, NativeMapId, NativeFacing.Right)],
            Warps =
            [
                new(new(LegacyMapId, new(3, 4)), new(NativeMapId, new(4, 4))),
                new NativeCampaignWarp(new(LegacyMapId, new(3, 2)), new(NativeMapId, new(4, 2)))
                    { Condition = new("first", variable, 1) }
            ]
        });
        var before = Session(new(oldWorld, Events(), []), LegacyMapId, 3, 2, Facing.Up);
        var mount = NativeCampaignWorld.Mount(oldWorld, Events(), installed);
        Assert.Equal(oldExitId, Assert.Single(oldWorld.Find(LegacyMapId)!.Connections).DestinationMap);
        Assert.Empty(mount.Maps.Find(oldExitId)!.Connections);
        Assert.Equal(new WorldConnection(NativeMapId, Facing.Right, 0), Assert.Single(mount.Maps.Find(LegacyMapId)!.Connections));
        Assert.Equal(new WorldConnection(LegacyMapId, Facing.Left, 0), Assert.Single(mount.Maps.Find(NativeMapId)!.Connections));

        var game = Session(mount, LegacyMapId, 3, 2, Facing.Up).CreateGameSaveCandidate(before.CaptureGameSave());
        Assert.Equal(before.WorldSnapshot.Position, game.WorldSnapshot.Position);
        Step(game, Facing.Up);
        Step(game, Facing.Down);
        Assert.Equal(new MapPosition(LegacyMapId, 3, 2), game.WorldSnapshot.Position);
        Assert.DoesNotContain(game.Signals, signal => signal.Kind == "WarpPreparing");

        Step(game, Facing.Down);
        Step(game, Facing.Down);
        Assert.Equal(new MapPosition(NativeMapId, 4, 4), game.WorldSnapshot.Position);
        Step(game, Facing.Up);
        Step(game, Facing.Up);
        Assert.Equal(new MapPosition(NativeMapId, 4, 2), game.WorldSnapshot.Position);
        Step(game, Facing.Left);
        Step(game, Facing.Left);
        Assert.True(EventProductCommands.Activate(game).Accepted);
        Assert.Equal("The passage is open.", game.Events!.Snapshot.Dialogue!.RawText);
        Assert.True(EventProductCommands.Activate(game).Accepted);
        game.Tick(null);

        Step(game, Facing.Right);
        Step(game, Facing.Right);
        Assert.Equal(new MapPosition(LegacyMapId, 3, 2), game.WorldSnapshot.Position);
        var save = new GameSaveStore(Path.Combine(files.Root, "saves"));
        Assert.True(save.Save("campaign.json", game).Success);
        var loaded = save.Load("campaign.json", Session(mount, LegacyMapId, 3, 2, Facing.Up));
        Assert.True(loaded.Success, loaded.Reason);
        var restored = loaded.Candidate!;
        Assert.Equal(1, restored.WorldSnapshot.Vars[NativeWorldAdapter.VariableKey($"first:{variable}")]);
        Step(restored, Facing.Up);
        Step(restored, Facing.Down);
        Assert.Equal(new MapPosition(NativeMapId, 4, 2), restored.WorldSnapshot.Position);
    }

    [Theory]
    [InlineData("different-offset")]
    [InlineData("missing-reciprocal")]
    [InlineData("replaced-twice")]
    [InlineData("unknown-condition-package")]
    public void RejectsMismatchedEdgeReplacementsAndUnscopedConditions(string failure)
    {
        const string oldExitId = "MAP_OLD_EXIT";
        using var files = new Installation();
        var reference = files.Add("first", NativeMapId);
        var legacy = LegacyMap() with { Connections = [new(oldExitId, Facing.Right, 0)] };
        var exit = LegacyMap() with
        {
            Id = oldExitId,
            Connections = failure == "missing-reciprocal" ? [] : [new(LegacyMapId, Facing.Left, 0)]
        };
        var replacement = new NativeCampaignConnection(LegacyMapId, oldExitId, NativeFacing.Right,
            failure == "different-offset" ? 1 : 0);
        var manifest = new NativeCampaignManifest(1, [reference])
        {
            ReplacedConnections = failure == "replaced-twice" ? [replacement, replacement] : [replacement],
            Warps = failure == "unknown-condition-package"
                ? [new NativeCampaignWarp(new(LegacyMapId, new(3, 2)), new(NativeMapId, new(4, 2)))
                    { Condition = new("other", "stage", 1) }]
                : []
        };
        var original = new WorldMapCatalogue([legacy, exit]);
        Assert.Throws<InvalidDataException>(() => NativeCampaignWorld.Mount(original, Events(), files.Install(manifest)));
        Assert.Same(legacy, original.Find(legacy.Id));
        Assert.Same(exit, original.Find(exit.Id));
    }

    [Theory]
    [InlineData("package-version")]
    [InlineData("package-hash")]
    [InlineData("package-id")]
    [InlineData("package-path")]
    [InlineData("package-missing")]
    public void DeploymentRejectsInvalidPackageDependencies(string failure)
    {
        using var files = new Installation();
        Assert.Null(InstalledNativeCampaign.OpenIfInstalled(files.Root));
        var reference = files.Add("first", NativeMapId);
        reference = failure switch
        {
            "package-hash" => reference with { Sha256 = new('0', 64) },
            "package-id" => reference with { Id = "wrong" },
            "package-path" => reference with { Manifest = "../first/forge-package.json" },
            "package-missing" => reference with { Manifest = "missing/forge-package.json" },
            _ => reference
        };
        Action open = () => files.Install(new(failure == "package-version" ? 2 : 1, [reference]));
        if (failure == "package-missing") Assert.ThrowsAny<IOException>(open);
        else Assert.Throws<InvalidDataException>(open);
    }

    [Fact]
    public void InMemoryCampaignMatchesDiskAndDoesNotReadAgainWhenMountedOrPlayed()
    {
        using var files = new Installation();
        var reference = files.Add("first", NativeMapId);
        var installed = files.Install(new(1, [reference]));
        var disk = Assert.Single(installed.Packages);
        byte[] image = disk.ReadAsset("tiles.png");
        string imageName = $"assets/{NativeContentFiles.Fingerprint(image)}.png";
        const string folder = "hoenn/first/";
        var manifest = new NativeCampaignManifest(1, [reference with { Manifest = folder + NativeContentJson.PackageFileName }]);
        var resources = new Dictionary<string, byte[]>
        {
            [InstalledNativeCampaign.ManifestName] = NativeContentFiles.Encode(manifest),
            [manifest.Packages[0].Manifest] = files.ReadPackage(reference),
            [folder + imageName] = image
        };

        var memory = InstalledNativeCampaign.Open((relative, limit) =>
        {
            Assert.Equal(relative.EndsWith(".png", StringComparison.Ordinal)
                ? NativeContentValidation.MaxAssetBytes : NativeContentValidation.MaxDocumentBytes, limit);
            Assert.True(resources.Remove(relative, out byte[]? bytes), $"Unexpected read of {relative}.");
            return bytes!;
        });
        Assert.Empty(resources);
        var package = Assert.Single(memory.Packages);
        Assert.Equal(disk.Fingerprint, package.Fingerprint);
        Assert.Equal(NativeContentFiles.Encode(disk.Project), NativeContentFiles.Encode(package.Project));
        Assert.Equal(image, package.ReadAsset("tiles.png"));

        var mount = NativeCampaignWorld.Mount(new([LegacyMap()]), Events(), memory);
        var session = Session(mount, NativeMapId, 2, 2, Facing.Right);
        Step(session, Facing.Right);
        Assert.Equal(new MapPosition(NativeMapId, 3, 2), session.WorldSnapshot.Position);
    }

    [Theory]
    [InlineData("../first/forge-package.json")]
    [InlineData("/first/forge-package.json")]
    [InlineData("res://campaign/forge-package.json")]
    [InlineData("first\\forge-package.json")]
    [InlineData("hoenn//forge-package.json")]
    [InlineData("first/other-forge-package.json")]
    public void InMemoryCampaignRejectsUnsafeReferencesBeforeCallingReader(string path)
    {
        var manifest = new NativeCampaignManifest(1, [new("first", path, new string('0', 64))]);
        Assert.Throws<InvalidDataException>(() => InstalledNativeCampaign.Open((relative, _) =>
        {
            Assert.Equal(InstalledNativeCampaign.ManifestName, relative);
            return NativeContentFiles.Encode(manifest);
        }));
    }

    [Fact]
    public void InMemoryCampaignRequiresOriginalImageAndManifestBytes()
    {
        using var files = new Installation();
        var reference = files.Add("first", NativeMapId);
        var manifest = new NativeCampaignManifest(1, [reference]);
        byte[] package = files.ReadPackage(reference);
        byte[] image = NativePackage.Open(Path.Combine(files.Root, InstalledNativeCampaign.DirectoryName,
            reference.Manifest)).ReadAsset("tiles.png");
        byte[] Read(string relative, int limit) => relative switch
        {
            InstalledNativeCampaign.ManifestName => NativeContentFiles.Encode(manifest),
            "first/forge-package.json" => package,
            _ => image
        };

        package = [.. package, (byte)' '];
        Assert.Throws<InvalidDataException>(() => InstalledNativeCampaign.Open(Read));
        package = files.ReadPackage(reference);
        image[^1] ^= 1;
        var corrupt = Assert.Throws<NativeContentException>(() => InstalledNativeCampaign.Open(Read));
        Assert.Contains("integrity", corrupt.Message);
        image = [];
        var empty = Assert.Throws<NativeContentException>(() => InstalledNativeCampaign.Open(Read));
        Assert.Contains("empty", empty.Message);
    }

    [Fact]
    public void InMemoryCampaignRejectsOversizedRootBeforeParsing()
    {
        Assert.Throws<InvalidDataException>(() => InstalledNativeCampaign.Open((_, limit) => new byte[limit + 1]));
    }

    [Fact]
    public void InstalledContentKeepsTheCurrentCampaignSaveEnvelope()
    {
        using var files = new Installation();
        var reference = files.Add("first", NativeMapId);
        var (maps, events, reset, scripts, doors) = LegalNewGameTests.Content();
        var mount = NativeCampaignWorld.Mount(maps, events, files.Install(new(1, [reference])));
        var older = LegalNewGameTests.New();
        LegalNewGameTests.SettleTruck(older);
        var storage = GameLaunchStorage.Resolve(files.Root, []);
        var save = new GameSaveStore(storage.SaveDirectory);
        Assert.True(save.Save(storage.SaveSlot, older).Success);
        var current = NewGameSessionFactory.Create(mount.Maps, mount.Events, new("HOENN", PlayerAvatar.Brendan), reset,
            scripts, doors, _ => WarpResourceStatus.Available, new(TextSpeed.Instant), 2, new WorldClock(() => 0));
        LegalNewGameTests.SettleTruck(current);
        var restored = save.Load(storage.SaveSlot, current);
        Assert.True(restored.Success, restored.Reason);
        var game = restored.Candidate!;
        Assert.True(game.IsCampaign);
        Assert.Equal(older.GameState.PlayerIdentity, game.GameState.PlayerIdentity);
        Assert.Equal(older.WorldSnapshot.Position, game.WorldSnapshot.Position);
        Assert.Equal(older.WorldSnapshot.Flags.Order(), game.WorldSnapshot.Flags.Order());
        Assert.NotNull(game.Catalogue.Find(NativeMapId));
    }

    [Theory]
    [InlineData("duplicate-map")]
    [InlineData("inherited-link")]
    [InlineData("occupied-edge")]
    [InlineData("impassable-edge")]
    [InlineData("occupied-portal")]
    public void MountedContentRejectsUnsafeTopologyChanges(string failure)
    {
        using var files = new Installation();
        var reference = files.Add("first", failure == "duplicate-map" ? LegacyMapId.ToLowerInvariant() : NativeMapId);
        var existing = LegacyMap();
        existing = failure switch
        {
            "inherited-link" => existing with { Connections = [new(NativeMapId, Facing.Right, 0)] },
            "occupied-edge" => existing with { Connections = [new("MAP_ALREADY_CONNECTED", Facing.Right, 0)] },
            "occupied-portal" => existing with { Warps = [new(3, 2, "MAP_DYNAMIC", 127, "{}") { AuthoredElevation = 3 }] },
            _ => existing
        };
        var manifest = new NativeCampaignManifest(1, [reference])
        {
            Connections = failure is "occupied-edge" or "impassable-edge"
                ? [new(LegacyMapId, NativeMapId, NativeFacing.Right, failure == "impassable-edge" ? 12 : 0)] : [],
            Warps = failure == "occupied-portal" ? [new(new(LegacyMapId, new(3, 2)), new(NativeMapId, new(4, 4)))] : []
        };
        var installed = files.Install(manifest);
        var legacy = new WorldMapCatalogue([existing]);
        Assert.Throws<InvalidDataException>(() => NativeCampaignWorld.Mount(legacy, Events(), installed));
        Assert.Same(existing, legacy.Find(existing.Id));
    }

    private static TraversalSession Session(NativeCampaignWorld mount, string map, ushort x, ushort y, Facing facing) =>
        new(mount.Maps, map, x, y, facing, eventContent: mount.Events, warpResources: _ => WarpResourceStatus.Available);

    private static void Step(TraversalSession game, Facing direction)
    {
        long step = game.Snapshot.StepId;
        for (int tick = 0; tick < 28 && game.Snapshot.StepId == step; tick++) game.Tick(direction);
        Assert.Equal(step + 1, game.Snapshot.StepId);
        for (int tick = 0; tick < 180 && game.SaveBlockedReason is not null; tick++) game.Tick(null);
        Assert.Null(game.SaveBlockedReason);
    }

    private static EventContentCatalog Events() => new(new(1, [], [], new string('a', 64)));

    private static WorldMap LegacyMap() => new(LegacyMapId, "Legacy fixture", 7, 7, Enumerable.Range(0, 49)
        .Select(index => new WorldCell(index % 7, index / 7, 0x3000, 0, 0, 3, 0, 0)).ToArray(),
        [], [], [], [], """{"layout":"LAYOUT_FIXTURE"}""",
        """{"id":"LAYOUT_FIXTURE","width":7,"height":7}""", "{}");

    private sealed class Installation : IDisposable
    {
        public string Root { get; } = Directory.CreateTempSubdirectory("EmeraldNativeCampaignTest-").FullName;

        public NativeCampaignPackageReference Add(string id, string map, NativeAction[]? guideActions = null)
        {
            string source = Directory.CreateDirectory(Path.Combine(Root, "source", id)).FullName;
            File.WriteAllBytes(Path.Combine(source, "tiles.png"), ForgePng.Write(new(16, 16, new byte[16 * 16 * 4])));
            var project = new NativeProject(1, id, "Native fixture",
                [new("tiles", "tiles.png", "Synthetic test image.", [new("floor", 0, 0)])],
                [new(map, "Native fixture", 6, 6, "tiles", new(2, 2),
                    Enumerable.Repeat(NativeTerrain.Walk, 36).ToArray(),
                    [new("base", false, Enumerable.Repeat<string?>("floor", 36).ToArray())])
                {
                    Actors = [new("guide", new(1, 2), NativeFacing.Left, "floor", "guide")],
                    Events = [new("guide", guideActions ?? [new SayAction("Welcome to the route."), new SetFlagAction("met-guide")])]
                }])
            {
                Trainers = [new("same-trainer", "Rin", "Trainer", [new(263, 5, [33])])]
            };
            string path = NativePackage.Build(project, source, Path.Combine(Root, InstalledNativeCampaign.DirectoryName, id));
            return new(id, $"{id}/{NativeContentJson.PackageFileName}", NativeContentFiles.Fingerprint(File.ReadAllBytes(path)));
        }

        public byte[] ReadPackage(NativeCampaignPackageReference package) =>
            File.ReadAllBytes(Path.Combine(Root, InstalledNativeCampaign.DirectoryName, package.Manifest));

        public InstalledNativeCampaign Install(NativeCampaignManifest manifest)
        {
            File.WriteAllBytes(Path.Combine(Root, InstalledNativeCampaign.DirectoryName, InstalledNativeCampaign.ManifestName),
                NativeContentFiles.Encode(manifest));
            return InstalledNativeCampaign.OpenIfInstalled(Root)!;
        }

        public void Dispose() => Directory.Delete(Root, recursive: true);
    }
}
