using Emerald.Content;
using Emerald.World;
using Xunit;
using MapPosition = Emerald.World.MapPosition;

namespace Emerald.Application.Tests;

public sealed class NativeCampaignWorldTests
{
    private const string LegacyMapId = "MAP_LEGACY_FIXTURE";
    private const string NativeMapId = "MAP_NATIVE_FIXTURE";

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

        public NativeCampaignPackageReference Add(string id, string map)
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
                    Events = [new("guide", [new SayAction("Welcome to the route."), new SetFlagAction("met-guide")])]
                }])
            {
                Trainers = [new("same-trainer", "Rin", "Trainer", [new(263, 5, [33])])]
            };
            string path = NativePackage.Build(project, source, Path.Combine(Root, InstalledNativeCampaign.DirectoryName, id));
            return new(id, $"{id}/{NativeContentJson.PackageFileName}", NativeContentFiles.Fingerprint(File.ReadAllBytes(path)));
        }

        public InstalledNativeCampaign Install(NativeCampaignManifest manifest)
        {
            File.WriteAllBytes(Path.Combine(Root, InstalledNativeCampaign.DirectoryName, InstalledNativeCampaign.ManifestName),
                NativeContentFiles.Encode(manifest));
            return InstalledNativeCampaign.OpenIfInstalled(Root)!;
        }

        public void Dispose() => Directory.Delete(Root, recursive: true);
    }
}
