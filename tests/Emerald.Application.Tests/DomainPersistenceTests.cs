using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using Emerald.MapImport;
using Emerald.World;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class DomainPersistenceTests
{
    [Fact]
    public void TransitionFloorPreservesSourcePreviousElevationAndExistingSaveFieldWithoutMigration()
    {
        var session=Create();var state=session.CaptureGameSave();
        var original=session.Catalogue.Find(state.World.Map)!;
        var zero=original with{Cells=original.Cells.Select(c=>c.X==state.World.X&&c.Y==state.World.Y?c with{Elevation=0}:c).ToArray()};
        var maps=new WorldMapCatalogue([zero]);
        var retained=state with{World=state.World with{Elevation=3}};
        GameSaveValidation.Validate(retained,maps);
        var decoded=HistoricalSaveFixtures.ReadExpected(HistoricalSaveFixtures.EncodeDomain(retained), 1).Domain;
        GameSaveValidation.Validate(decoded,maps);
        Assert.Equal((byte)3,decoded.World.Elevation);
        Assert.Equal(JsonSerializer.Serialize(retained),JsonSerializer.Serialize(decoded));
        var ordinary=original with{Cells=original.Cells.Select(c=>c.X==state.World.X&&c.Y==state.World.Y?c with{Elevation=3}:c).ToArray()};
        Assert.Throws<InvalidDataException>(()=>GameSaveValidation.Validate(retained with{World=retained.World with{Elevation=4}},new([ordinary])));
    }
    [Fact]
    public void WalkingOverZeroElevationFloorKeepsPreviousNonzeroSourceLevel()
    {
        var original=Create().Catalogue.Find("MAP_ROUTE102")!;
        var map=original with{Objects=[],CoordEvents=[],Warps=[],Connections=[],Cells=original.Cells.Select(c=>
            c.X==1&&c.Y is 1 or 2?c with{Collision=0,Behavior=0,Elevation=c.Y==1?(byte)3:(byte)0}:c).ToArray()};
        var world=new WorldState(map.Id,1,1,Facing.Down,new WorldMapCatalogue([map]));
        Assert.Equal((byte)3,world.Elevation);
        Assert.Equal(WorldMovementResult.Moved,world.Move(Facing.Down));
        Assert.Equal((byte)3,world.Elevation);
        Assert.Equal(WorldMovementResult.Moved,world.Move(Facing.Up));
        Assert.Equal((byte)3,world.Elevation);
    }
    private static string Corpus(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Corpus", name));
    private static string FreshDirectory()
    {
        string root = Path.Combine(Environment.GetEnvironmentVariable("EMERALD_TEST_SAVE_ROOT") ?? Path.GetTempPath(), "DomainPersistenceTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root); return root; // Retained test artifacts; no cleanup of existing files.
    }
    private static TraversalSession Create(bool lose = false, bool sourceBag = false)
    {
        var start = TrainerDevelopmentStart.Read(Corpus(lose ? "loss.json" : "win.json"));
        var map = JsonSerializer.Deserialize<ImportedMap>(Corpus("route102.json"))!;
        var content = new EventContentCatalog(JsonSerializer.Deserialize<SourceEventBundle>(Corpus("trainer-events.json"), EventContentCatalog.JsonOptions)!, trainerBattlesEnabled: true);
        var state = start.CreateState();
        if (sourceBag) state = new(state.Party, state.RandomState, inventory: InventoryState.CreateSourcePockets());
        return new(new([ImportedWorldAdapter.Adapt(map)]), start.Map, start.X, start.Y, start.Facing,
            eventContent: content, gameState: state, trainers: start.Configuration());
    }
    private static void Confirm(TraversalSession s)
    { var d = s.Events!.Snapshot.Dialogue!; Assert.True(s.Events.Confirm(d.ExecutionId, d.Revision).Accepted); }
    private static void Win(TraversalSession s)
    {
        Assert.True(s.Interact().Accepted); string id = s.Events!.Snapshot.ExecutionId!; Confirm(s);
        for (int i = 0; i < 2; i++) Assert.NotNull(s.Events.SubmitTrainerMove(id, MoveId.QuickAttack));
        Confirm(s); Confirm(s); s.Tick(null);
        Assert.Null(s.SaveBlockedReason); Assert.Equal(64u, s.GameState.Wallet.Money);
    }
    private static string Snapshot(TraversalSession s) => JsonSerializer.Serialize(s.CaptureGameSave());
    private static void WriteIndependentEnvelope(string path, JsonObject state)
    {
        // Independent envelope writer, intentionally not HistoricalSaveFixtures.EncodeDomain.
        string payload = state.ToJsonString();
        var root = new JsonObject { ["format"] = "EmeraldDefinitive.GameSave", ["schemaVersion"] = 1,
            ["compatibility"] = "canonical-domain-v1", ["state"] = state.DeepClone(),
            ["integritySha256"] = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload))) };
        File.WriteAllText(path, root.ToJsonString());
    }
    private static JsonObject ValidState(TraversalSession s) => JsonNode.Parse(HistoricalSaveFixtures.EncodeDomain(s.CaptureGameSave()))!["state"]!.AsObject();

    [Fact]
    public void FrontendSummaryReadsTheSelectedSlotWithoutAWorldSessionOrChangesOnDisk()
    {
        string dir = FreshDirectory();
        var store = new GameSaveStore(dir);
        Assert.Null(store.ReadSummary("private.json"));
        Assert.Null(store.ReadSummary("../private.json"));

        string path = Path.Combine(dir, "private.json");
        var state = ValidState(Create());
        state["world"]!["playerName"] = "HOENN";
        WriteIndependentEnvelope(path, state);
        byte[] bytes = File.ReadAllBytes(path);
        var timestamp = new DateTime(2026, 11, 4, 12, 34, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(path, timestamp);
        Assert.Equal(new SavedAdventureSummary("HOENN", "MAP_ROUTE102", timestamp), store.ReadSummary("private.json"));
        Assert.Null(store.ReadSummary("gamesave-v1.json"));
        Assert.Equal(bytes, File.ReadAllBytes(path));
        Assert.Equal(timestamp, File.GetLastWriteTimeUtc(path));

        File.WriteAllText(path, File.ReadAllText(path).Replace("HOENN", "TAMPERED", StringComparison.Ordinal));
        Assert.Null(store.ReadSummary("private.json"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DiskRoundtripPreservesAllExistingPokemonFieldsSparseSlotsInventoryAndOnePartyOwner(bool sourceBag)
    {
        var s = Create(sourceBag: sourceBag);
        s.Party.UpdateSlot(0, p => p with { Nickname = "LEAF", HeldItem = ItemId.OranBerry, Pokerus = 0x21,
            Status = new(PrimaryStatusCondition.Burn), CurrentHp = 42,
            Pokemon = p.Pokemon with { IVs = new(21, 22, 23, 24, 25, 26), EVs = new(2, 3, 4, 5, 6, 7) },
            Moves = [new((int)MoveId.QuickAttack, 17, 30)] });
        s.Party.SetSlot(4, s.Party.Active! with { Personality = 200, Nickname = "SPARE", Status = new(PrimaryStatusCondition.Sleep, SleepTurns: 2) });
        s.Party.SelectActive(4); s.GameState.Wallet.AddCapped(1234); s.GameState.Inventory.TryAdd(ItemId.Potion, 3);
        var store = new GameSaveStore(FreshDirectory()); Assert.True(store.Save("roundtrip.json", s).Success);
        var result = store.Load("roundtrip.json", Create()); Assert.True(result.Success, result.Reason);
        var loaded = result.Candidate!; Assert.Equal(Snapshot(s), Snapshot(loaded));
        Assert.Equal(4, loaded.Party.ActiveSlot); Assert.Null(loaded.Party.Slots[2]); Assert.Equal((byte?)0x21, loaded.Party.Active!.Pokerus);
        Assert.Equal(3, loaded.GameState.Inventory.Count(ItemId.Potion)); Assert.Equal(1234u, loaded.GameState.Wallet.Money);
        Assert.True(loaded.Interact().Accepted); Confirm(loaded);
        Assert.Same(loaded.Party, loaded.Events!.TrainerBattles!.ActiveSession!.PlayerParty);
        Assert.Same(loaded.GameState.Party, loaded.Party);
    }

    [Fact]
    public void RickVictoryPersistsLedgerPartyWorldAndNextRngWithoutRepaymentAfterDiskReload()
    {
        var continuous = Create(); Win(continuous);
        var directory = FreshDirectory(); var store = new GameSaveStore(directory);
        Assert.True(store.Save("rick.json", continuous).Success);
        var result = store.Load("rick.json", Create()); Assert.True(result.Success, result.Reason); var loaded = result.Candidate!;
        Assert.Equal(Snapshot(continuous), Snapshot(loaded)); Assert.Equal(21772u, loaded.Party.Active!.Pokemon.Experience);
        Assert.Equal(28, loaded.Party.Active.Moves[0].CurrentPp); Assert.Equal(100u, loaded.Party.Active.Personality);
        var state = loaded.CaptureGameSave(); Assert.Contains("trainer:FLAG_NATIVE_BIT_1895", state.World.RewardLedger);
        Assert.Contains("FLAG_NATIVE_BIT_1895", state.World.Flags);
        Assert.Equal(new Sfc32State(1939708072, 1841409568, 119490306, 29, 1), loaded.GameState.RandomState);
        foreach (var s in new[] { continuous, loaded })
        { Assert.True(s.Interact().Accepted); Assert.Equal("Route102_Text_RickPostBattle", s.Events!.Snapshot.Dialogue!.MessageId); Confirm(s); }
        Assert.Equal(Snapshot(continuous), Snapshot(loaded)); Assert.Null(loaded.Events!.TrainerBattles!.ActiveSession);
        var random = new Sfc32Random(0); random.Restore(loaded.GameState.RandomState);
        Assert.Equal(3781117669u, random.Next32()); // Independent SFC32 arithmetic from the retained state.
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("corrupt")]
    [InlineData("version")]
    [InlineData("integrity")]
    [InlineData("duplicate")]
    [InlineData("rng")]
    [InlineData("pokemon")]
    [InlineData("inventory")]
    [InlineData("world")]
    [InlineData("ledger")]
    public void InvalidFileCannotPartiallyRestoreOrReplaceTheActiveOwner(string mode)
    {
        var s = Create(); var owner = s.GameState; string before = Snapshot(s); string dir = FreshDirectory();
        string path = Path.Combine(dir, "bad.json"); var state = ValidState(s);
        switch (mode)
        {
            case "missing": break;
            case "corrupt": File.WriteAllText(path, "{\"format\":"); break;
            case "version": File.WriteAllText(path, Encoding.UTF8.GetString(HistoricalSaveFixtures.EncodeDomain(s.CaptureGameSave())).Replace("\"schemaVersion\":1", "\"schemaVersion\":999")); break;
            case "integrity": File.WriteAllText(path, Encoding.UTF8.GetString(HistoricalSaveFixtures.EncodeDomain(s.CaptureGameSave())).Replace("\"money\":0", "\"money\":7")); break;
            case "duplicate": File.WriteAllText(path, Encoding.UTF8.GetString(HistoricalSaveFixtures.EncodeDomain(s.CaptureGameSave())).Replace("\"money\":0", "\"money\":0,\"money\":0")); break;
            case "rng": state["worldRandom"]!.AsObject().Remove("counter"); WriteIndependentEnvelope(path, state); break;
            case "pokemon": state["party"]![0]!["hp"] = 65535; WriteIndependentEnvelope(path, state); break;
            case "inventory": state["inventory"]!["items"] = new JsonArray(new JsonObject { ["id"] = 65535, ["count"] = 1 }); WriteIndependentEnvelope(path, state); break;
            case "world": state["world"]!["map"] = "MAP_DOES_NOT_EXIST"; WriteIndependentEnvelope(path, state); break;
            case "ledger": state["world"]!["rewardLedger"] = new JsonArray("trainer:FLAG_NATIVE_BIT_1895"); WriteIndependentEnvelope(path, state); break;
        }
        var result = new GameSaveStore(dir).Load("bad.json", s);
        Assert.False(result.Success); Assert.Null(result.Candidate); Assert.Same(owner, s.GameState); Assert.Equal(before, Snapshot(s));
        string expected = mode switch
        {
            "missing" => "FileNotFound", "corrupt" => "Json", "version" => "schema version", "integrity" => "integrity",
            "duplicate" => "Duplicate", "rng" => "Missing or unknown", "pokemon" => "ArgumentOutOfRange",
            "inventory" => "inventory", "world" => "map", "ledger" => "defeat flag", _ => throw new ArgumentException()
        };
        Assert.Contains(expected, result.Reason, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void InterruptedPreparationPreservesThePriorSaveAndRetainsDiagnosticTemporary(int phase)
    {
        string dir = FreshDirectory(); var s = Create(); var normal = new GameSaveStore(dir);
        Assert.True(normal.Save("safe.json", s).Success); byte[] old = File.ReadAllBytes(Path.Combine(dir, "safe.json"));
        s.GameState.Wallet.AddCapped(7);
        var failing = new GameSaveStore(dir, where => { if (where == (SaveWritePhase)phase) throw new IOException("Controlled interruption"); });
        var result = failing.Save("safe.json", s); Assert.False(result.Success); Assert.NotNull(result.PreparedFile);
        Assert.True(File.Exists(result.PreparedFile)); Assert.Equal(old, File.ReadAllBytes(Path.Combine(dir, "safe.json")));
        Assert.True(normal.Load("safe.json", Create()).Success);
    }

    [Fact]
    public void RealNtfsReplacementFailurePreservesOldFileAndSuccessfulRetryKeepsVerifiedPreviousCopy()
    {
        string dir = FreshDirectory(); var store = new GameSaveStore(dir); var s = Create();
        Assert.True(store.Save("safe.json", s).Success); string path = Path.Combine(dir, "safe.json"); byte[] old = File.ReadAllBytes(path);
        s.GameState.Wallet.AddCapped(12);
        using (var locked = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
        { var failed = store.Save("safe.json", s); Assert.False(failed.Success); Assert.NotNull(failed.PreparedFile); }
        Assert.Equal(old, File.ReadAllBytes(path));
        var saved = store.Save("safe.json", s); Assert.True(saved.Success, saved.Reason); Assert.NotNull(saved.PreviousFile);
        Assert.Equal(old, File.ReadAllBytes(saved.PreviousFile)); Assert.Equal(12u, store.Load("safe.json", Create()).Candidate!.GameState.Wallet.Money);
    }

    [Fact]
    public void DocumentedPartialReplacementRecoveryRestoresOnlyAMissingTargetWithoutOverwritingAnExistingOne()
    {
        string dir = FreshDirectory(), path = Path.Combine(dir, "safe.json"), previous = path + ".previous-test";
        var store = new GameSaveStore(dir); Assert.True(store.Save("safe.json", Create()).Success);
        byte[] original = File.ReadAllBytes(path); File.Move(path, previous);
        // Controlled private filesystem state corresponding to documented Win32 error1177;
        // this is not represented as a naturally reproduced kernel error.
        Assert.Contains("restored", GameSaveStore.RestorePreviousIfTargetMissing(path, previous));
        Assert.Equal(original, File.ReadAllBytes(path)); Assert.True(store.Load("safe.json", Create()).Success);
        File.WriteAllText(previous, "retain-existing-backup");
        Assert.Equal("", GameSaveStore.RestorePreviousIfTargetMissing(path, previous));
        Assert.Equal("retain-existing-backup", File.ReadAllText(previous)); Assert.Equal(original, File.ReadAllBytes(path));
    }

    [Fact]
    public void FailedDirectoryCreationAndConcurrentWriterNeverReplaceThePriorSave()
    {
        string dir = FreshDirectory(), file = Path.Combine(dir, "not-a-directory"); File.WriteAllText(file, "retain");
        Assert.False(new GameSaveStore(file).Save("a.json", Create()).Success); Assert.Equal("retain", File.ReadAllText(file));
        var store = new GameSaveStore(dir); Assert.True(store.Save("safe.json", Create()).Success);
        byte[] before = File.ReadAllBytes(Path.Combine(dir, "safe.json"));
        using var locked = new FileStream(Path.Combine(dir, "safe.json.lock"), FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        Assert.False(store.Save("safe.json", Create()).Success); Assert.Equal(before, File.ReadAllBytes(Path.Combine(dir, "safe.json")));
    }

    [Fact]
    public void ActiveTrainerAndDialogueOrMovementCannotBeSilentlyDiscardedBySaveOrLoad()
    {
        string dir = FreshDirectory(); var s = Create(); var store = new GameSaveStore(dir);
        Assert.True(store.Save("safe.json", s).Success);
        Assert.True(s.TryCommand(Facing.Down)); Assert.False(store.Save("moving.json", s).Success);
        for (int i = 0; i < 4; i++) s.Tick(null); s.TryCommand(Facing.Up); for (int i = 0; i < 4; i++) s.Tick(null);
        Assert.True(s.Interact().Accepted); Assert.False(store.Save("dialogue.json", s).Success); Assert.False(store.Load("safe.json", s).Success);
        Confirm(s); Assert.False(store.Save("battle.json", s).Success);
        Assert.False(File.Exists(Path.Combine(dir, "battle.json")));
    }

    [Fact]
    public void AConfirmedLossCanPersistItsFaintedActiveSlotWithoutHealingOrReward()
    {
        var s = Create(lose: true); Assert.True(s.Interact().Accepted); string id = s.Events!.Snapshot.ExecutionId!; Confirm(s);
        s.Events.SubmitTrainerMove(id, MoveId.Growl); s.Tick(null);
        var store = new GameSaveStore(FreshDirectory()); Assert.True(store.Save("loss.json", s).Success);
        var loaded = store.Load("loss.json", Create()); Assert.True(loaded.Success, loaded.Reason);
        Assert.True(loaded.Candidate!.Party.Active!.IsFainted); Assert.Equal(0, loaded.Candidate.Party.ActiveSlot);
        Assert.Empty(loaded.Candidate.CaptureGameSave().World.RewardLedger);
    }

    [Fact]
    public void SavePathCannotEscapeItsStorageDirectoryOrWriteInsideProjectSources()
    {
        var store = new GameSaveStore(FreshDirectory()); Assert.False(store.Save("../escape.json", Create()).Success);
        string dir = FreshDirectory(); File.WriteAllText(Path.Combine(dir, "PokemonEmeraldDefinitive.slnx"), "owned-test-marker");
        Assert.False(new GameSaveStore(dir).Save("sources.json", Create()).Success); Assert.False(File.Exists(Path.Combine(dir, "sources.json")));
    }

    [Fact]
    public void WorldNarrativeLedgersRemovedObjectsAndPermanentActorStateAreNotSilentlyDropped()
    {
        var template = Create(); var state = template.CaptureGameSave(); var world = state.World;
        string removed = state.Actors.Active[0].Key; var moved = state.Actors.Active[1] with { Facing = Facing.Left, Cycle = 3, AcceptedMoves = 2 };
        var actors = state.Actors with
        {
            Active = state.Actors.Active.Where(a => a.Key != removed).Select(a => a.Key == moved.Key ? moved : a).ToArray(),
            Removed = [removed], Positions = [new(moved.Key, moved.X, moved.Y)],
            MovementTypes = [new(moved.Key, "MOVEMENT_TYPE_FACE_LEFT")]
        };
        world = world with
        {
            PlayerName = "LEO", PlayerGender = 1,
            Variables = new() { ["VAR_PLAYER_GENDER"] = 1, ["VAR_SAVE_TEST"] = 2718 },
            Flags = ["FLAG_SAVE_TEST"], ItemLedger = ["source-gift:test"], ConsumedItems = ["source-use:test"],
            ConsumedTriggers = ["source-trigger:test"], RemovedObjects = [removed],
            DynamicObjects = world.DynamicObjects.Where(a => a.LocalId != removed).ToArray(),
            Metatiles = [new(20, 16, "METATILE_TEST", false)], HistoricalRoute101Gate = true
        };
        var s = template.CreateGameSaveCandidate(state with { World = world, Actors = actors });
        var store = new GameSaveStore(FreshDirectory()); var saved = store.Save("world.json", s); Assert.True(saved.Success, saved.Reason);
        var loaded = store.Load("world.json", Create()); Assert.True(loaded.Success, loaded.Reason);
        Assert.Equal(Snapshot(s), Snapshot(loaded.Candidate!)); Assert.Equal("LEO", loaded.Candidate!.CaptureGameSave().World.PlayerName);
        Assert.Equal(2718, loaded.Candidate.CaptureGameSave().World.Variables["VAR_SAVE_TEST"]);
    }

    [Fact]
    public void RestoredSessionAndContinuousSessionResolveTheNextRealTrainerTurnIdentically()
    {
        var continuous = Create(); var store = new GameSaveStore(FreshDirectory()); Assert.True(store.Save("before.json", continuous).Success);
        var loaded = store.Load("before.json", Create()); Assert.True(loaded.Success, loaded.Reason);
        foreach (var session in new[] { continuous, loaded.Candidate! })
        {
            Assert.True(session.Interact().Accepted); string execution = session.Events!.Snapshot.ExecutionId!;
            Confirm(session); Assert.NotNull(session.Events.SubmitTrainerMove(execution, MoveId.QuickAttack));
        }
        Assert.Equal(continuous.GameState.RandomState, loaded.Candidate!.GameState.RandomState);
        Assert.Equal(JsonSerializer.Serialize(continuous.Party.Snapshot()), JsonSerializer.Serialize(loaded.Candidate.Party.Snapshot()));
        Assert.Equal(JsonSerializer.Serialize(continuous.Events!.TrainerBattles!.ActiveSession!.TrainerParty.Snapshot()),
            JsonSerializer.Serialize(loaded.Candidate.Events!.TrainerBattles!.ActiveSession!.TrainerParty.Snapshot()));
    }

    [Fact]
    public void CompletedTrainerPostBattleDialogueStillRejectsSaveUntilTheSourceEventEnds()
    {
        var s = Create(); Win(s); string dir = FreshDirectory(); var store = new GameSaveStore(dir);
        Assert.True(store.Save("safe.json", s).Success); byte[] previous = File.ReadAllBytes(Path.Combine(dir, "safe.json"));
        Assert.True(s.Interact().Accepted); Assert.Equal(TrainerCampaignPhase.Completed, s.Events!.TrainerBattles!.Phase);
        Assert.Equal("Route102_Text_RickPostBattle", s.Events.Snapshot.Dialogue!.MessageId);
        Assert.False(store.Save("safe.json", s).Success); Assert.Equal(previous, File.ReadAllBytes(Path.Combine(dir, "safe.json")));
        Confirm(s); Assert.True(store.Save("safe.json", s).Success);
    }
}
