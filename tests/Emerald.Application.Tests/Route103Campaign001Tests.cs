using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using Emerald.World;
using Emerald.Forge.Core;
using System.Text.Json;
using Xunit;
namespace Emerald.Application.Tests;

public sealed class Route103Campaign001Tests
{
    [Theory]
    [InlineData(PlayerAvatar.Brendan, 0)]
    [InlineData(PlayerAvatar.Brendan, 1)]
    [InlineData(PlayerAvatar.Brendan, 2)]
    [InlineData(PlayerAvatar.May, 0)]
    [InlineData(PlayerAvatar.May, 1)]
    [InlineData(PlayerAvatar.May, 2)]
    public void LegalOpeningOrdinaryWildMotherHealSourceConnectionsAndActualRivalPersist(PlayerAvatar avatar, int starter)
    {
        ExerciseRival(LegalNewGameTests.New(avatar), avatar, starter);
    }

    [Theory]
    [InlineData(PlayerAvatar.Brendan, 0)]
    [InlineData(PlayerAvatar.Brendan, 1)]
    [InlineData(PlayerAvatar.Brendan, 2)]
    [InlineData(PlayerAvatar.May, 0)]
    [InlineData(PlayerAvatar.May, 1)]
    [InlineData(PlayerAvatar.May, 2)]
    [InlineData(PlayerAvatar.Brendan, 0, true)]
    public void NativeRivalKeepsOpeningBattleAndOldaleProgress(PlayerAvatar avatar, int starter, bool loseFirst = false)
    {
        var source = LegalNewGameTests.Content();
        var root = Checkout();
        var project = ForgeWorkspace.Open(Path.Combine(root.FullName, "content", "authored", "maps", "NorthRoutes", "project.json"));
        var native = NativeWorldAdapter.Adapt(project.Project, project.Fingerprint, source.Maps.Maps,
            source.Events, scopeProgressToPackage: true);
        var program = native.Events.PrepareScript("Route103_EventScript_Rival");
        Assert.StartsWith("forge://", program.SourcePath);
        var session = NewGameSessionFactory.Create(native.Maps, native.Events, new("HOENN", avatar),
            source.Reset, source.Scripts, source.Doors, _ => new(true, "Test campaign resources"),
            new(TextSpeed.Instant), 1, new WorldClock(() => 0));
        if (loseFirst)
        {
            // Simular una actualización antes del combate con la partida real de la ruta anterior.
            LegalNewGameTests.SettleTruck(session);
            session = ExerciseRival(LegalNewGameTests.New(avatar), avatar, starter, session);
        }
        else
        {
            // Los cuatro accesos comparten el combate y eligen su recorrido al salir.
            Facing approach = (avatar, starter) switch
            {
                (PlayerAvatar.Brendan, 1) => Facing.Right,
                (PlayerAvatar.May, 0) => Facing.Left,
                (PlayerAvatar.May, 2) => Facing.Down,
                _ => Facing.Up
            };
            ExerciseRival(session, avatar, starter, approach: approach);
        }
        Assert.Contains("FLAG_DEFEATED_RIVAL_ROUTE103", session.WorldSnapshot.Flags);
        Assert.DoesNotContain("FLAG_HIDE_OLDALE_TOWN_RIVAL", session.WorldSnapshot.Flags);
        var partner = session.Party.Active!;
        var lab = new PostRivalLabReplay006();
        CampaignAcquisition006Tests.Drive(session, () => lab.Complete(session), () => lab.Decide(session),
            new TrainerBattleMenu098(session.Events!), 30000);
        Assert.Contains("FLAG_RECEIVED_POKEDEX_FROM_BIRCH", session.WorldSnapshot.Flags);
        Assert.Equal(1, session.WorldSnapshot.Vars["VAR_CABLE_CLUB_TUTORIAL_STATE"]);
        var bytes = GameSaveIdentityCodec001.Encode(session);
        var copy = session.CreateGameSaveCandidate(GameSaveIdentityCodec001.Decode(bytes));
        Assert.Equal(bytes, GameSaveIdentityCodec001.Encode(copy));
        for (int i = 0; i < 240; i++) copy.Tick(null);
        Assert.True(lab.Complete(copy));
        Assert.Equal(5, copy.GameState.Inventory.Count(ItemId.PokeBall));
        Assert.Equal(partner.Personality, copy.Party.Active!.Personality);
        Assert.Equal(partner.OriginalTrainerId, copy.Party.Active.OriginalTrainerId);
        var dex = copy.GameState.CampaignServices005!.Acquisition006!.Pokedex!;
        Assert.True(dex.Obtained);
        Assert.Contains(partner.Pokemon.Species, dex.Caught);
    }

    private static TraversalSession ExerciseRival(TraversalSession s, PlayerAvatar avatar, int starter,
        TraversalSession? migrationTarget = null, Facing approach = Facing.Up)
    {
        bool loseFirst = migrationTarget != null;
        var plan = new CampaignRoute103AcceptanceReplay002(avatar, starter);
        var menu = new TrainerBattleMenu098(s.Events!);
        bool sawReaction = false;
        bool battle = false;
        bool recovery = false;
        for (int tick = 0; tick < 150000 && !plan.Complete(s); tick++)
        {
            if (migrationTarget != null && s.Snapshot.Map == "MAP_ROUTE103" && s.SaveBlockedReason is null)
            {
                var checkpoint = GameSaveIdentityCodec001.Decode(GameSaveIdentityCodec001.Encode(s));
                var restored = migrationTarget.CreateGameSaveCandidate(checkpoint, advanceBerryTime002: false);
                Assert.Equal(s.WorldSnapshot.Position, restored.WorldSnapshot.Position);
                Assert.Equal(s.GameState.RandomState, restored.GameState.RandomState);
                s = restored;
                menu = new TrainerBattleMenu098(s.Events!);
                migrationTarget = null;
            }
            var d = plan.Decide(s, menu.Snapshot);
            if (approach != Facing.Up && s.Snapshot.Map == "MAP_ROUTE103" &&
                d.Stage is "Source connections to Route103 rival" or "Original rival interaction")
            {
                var (x, y) = approach switch { Facing.Left => (11, 3), Facing.Right => (9, 3), _ => (10, 2) };
                d = s.Snapshot.X != x || s.Snapshot.Y != y ? new(StoryReplay066.Toward(s, x, y)) :
                    s.Snapshot.Facing != approach ? new(approach) : new(Interact: true);
            }
            var e = s.Events!;
            if (e.Snapshot.EventId == "Route103_EventScript_Rival" && e.Emotes.Any(p => p.ObjectId == "LOCALID_ROUTE103_RIVAL"))
                sawReaction = true;
            if (d.SourceAnswer is { } answer && e.Choice is { } c)
                e.SelectChoice(c.ExecutionId, c.Revision, answer);
            else if (d.CancelNickname && e.Nickname is { } n)
                e.SubmitNickname(n.ExecutionId, null);
            else if (d.BattleCommand is { } command)
            {
                if (e.PokemonSelection is { } selection)
                    Assert.True(e.SubmitPokemonSelection(selection.ExecutionId, selection.Revision, command).Accepted);
                else if (s.WildMenu?.Snapshot is { } v)
                    Assert.True(s.SubmitWildCommand(v.ExecutionId, v.Revision, command));
                else if (menu.Snapshot is { } t)
                {
                    battle = true;
                    // Primer intento solo con movimientos de estado, sin alterar PS ni RNG.
                    if (loseFirst && !recovery && t.Phase == "Moves")
                    {
                        int status = t.Moves.Select((move, slot) => (move, slot))
                            .First(pair => pair.move.Pp > 0 && MoveCatalog.Get(pair.move.Id).Category == MoveCategory.Status).slot;
                        command = t.MoveSelection == status ? CampaignBattleCommand.Confirm :
                            BattleMenuGrid001.Toward(t.MoveSelection, status);
                    }
                    Assert.True(menu.Handle(t.ExecutionId, t.Revision, command));
                }
                else if (e.StarterBattle?.Snapshot is { } starterView)
                    e.SubmitStarterCommand(starterView.ExecutionId, starterView.Revision, command);
            }
            else if (d.Confirm && e.Clock.Snapshot is not null)
                e.Clock.Confirm();
            else if (d.Confirm || d.Interact)
                EventProductCommands.Activate(s);
            s.Tick(d.Direction);
            if (loseFirst && battle && s.RecoveryOwnsInput)
            {
                recovery = true;
                Assert.DoesNotContain("FLAG_DEFEATED_RIVAL_ROUTE103", s.WorldSnapshot.Flags);
                Assert.DoesNotContain("FLAG_HIDE_ROUTE_103_RIVAL", s.WorldSnapshot.Flags);
                Assert.NotEqual(1, s.WorldSnapshot.Vars.GetValueOrDefault("VAR_OLDALE_RIVAL_STATE"));
                Assert.NotEqual(4, s.WorldSnapshot.Vars.GetValueOrDefault("VAR_BIRCH_LAB_STATE"));
            }
            Assert.Null(s.WildFailure);
            Assert.NotEqual("Blocked", s.Lifecycle?.Phase);
            Assert.False(e.Snapshot.LastResult.StartsWith("EventFailed"), e.Snapshot.LastResult + " stage=" + plan.Stage + " " + JsonSerializer.Serialize(s.Snapshot));
        }
        Assert.True(plan.Complete(s), "stage=" + plan.Stage + " " + JsonSerializer.Serialize(s.Snapshot) + " " + s.Events!.Snapshot.LastResult);
        Assert.True(battle);
        Assert.True(sawReaction);
        Assert.Contains(s.Events!.MovementSignals, signal => signal.ObjectId == "LOCALID_ROUTE103_RIVAL" &&
            signal.Command == "jump_2_down" && signal.Kind == "StepStarted");
        Assert.Null(migrationTarget);
        if (loseFirst) Assert.True(recovery);
        Assert.Contains(s.Signals, x => x.Kind == "WildBattleReturned" && x.Detail == "Won");
        Assert.Equal("MAP_ROUTE103", s.Snapshot.Map);
        Assert.Equal(4, s.WorldSnapshot.Vars["VAR_BIRCH_LAB_STATE"]);
        Assert.Equal(1, s.WorldSnapshot.Vars["VAR_OLDALE_RIVAL_STATE"]);
        Assert.Contains("FLAG_HIDE_ROUTE_103_RIVAL", s.WorldSnapshot.Flags);
        Assert.DoesNotContain(s.Actors, a => a.LocalId == "LOCALID_ROUTE103_RIVAL");
        if (!loseFirst) Assert.Equal(3300u, s.GameState.Wallet.Money);
        Assert.Empty(s.GameState.Inventory.Snapshot());
        Assert.Equal(s.GameState.PlayerIdentity!.OriginalTrainerId, s.Party.Active!.OriginalTrainerId);
        var request = s.Events!.TrainerBattles!.Request!;
        Assert.True(request.NoIntroContinue131);
        Assert.Equal("TRAINER_" + (avatar == PlayerAvatar.Brendan ? "MAY" : "BRENDAN") + "_ROUTE_103_" + new[] { "TREECKO", "TORCHIC", "MUDKIP" }[starter], request.TrainerSymbol);
        Assert.True(s.Party.Active.Pokemon.Level >= 8);
        string dir = Path.Combine(Path.GetTempPath(), "Route103001", Guid.NewGuid().ToString("N"));
        var store = new GameSaveStore(dir);
        var saved = store.Save("campaign.json", s);
        Assert.True(saved.Success, saved.Reason);
        var loaded = store.Load("campaign.json", s);
        Assert.True(loaded.Success, loaded.Reason);
        Assert.Equal(s.GameState.RandomState, loaded.Candidate!.GameState.RandomState);
        Assert.Equal(JsonSerializer.Serialize(s.CaptureCampaignState()), JsonSerializer.Serialize(loaded.Candidate.CaptureCampaignState()));
        Assert.Equal(JsonSerializer.Serialize(s.CaptureGameSave()), JsonSerializer.Serialize(loaded.Candidate.CaptureGameSave()));
        var copy = loaded.Candidate;
        var rng = copy.GameState.RandomState;
        uint money = copy.GameState.Wallet.Money;
        for (int i = 0; i < 20; i++)
            copy.Tick(null);
        copy.Interact();
        Assert.Equal(money, copy.GameState.Wallet.Money);
        Assert.Equal(rng, copy.GameState.RandomState);
        Assert.DoesNotContain(copy.Actors, a => a.LocalId == "LOCALID_ROUTE103_RIVAL");
        return s;
    }

    private static DirectoryInfo Checkout()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "content", "authored", "hoenn.json")))
            root = root.Parent;
        return root ?? throw new DirectoryNotFoundException("Run campaign tests from a complete checkout.");
    }

    [Fact]
    public void NativeRivalDropsHistoricalProgramFromBothViewsButPreservesSharedTexts()
    {
        const string id = "Route103_EventScript_Rival";
        var root = Checkout();
        var history = HistoricalCampaign.Load(
            name => File.ReadAllBytes(Path.Combine(root.FullName, "src", "Emerald.Godot", "Events", name)),
            new HashSet<string> { id });
        Assert.DoesNotContain(history.Merged.Events, e => e.Id == id);
        Assert.DoesNotContain(history.Bundles.SelectMany(bundle => bundle.Events), e => e.Id == id);
        Assert.Contains(history.Merged.Events, e => e.Id == "Route103_OnLoad");
        Assert.Contains(history.Merged.Dialogues, text => text.Id == "Route103_Text_MayDefeated");
    }
    [Theory]
    [InlineData("TREECKO", 255)]
    [InlineData("TORCHIC", 258)]
    [InlineData("MUDKIP", 252)]
    public void SixSourceRivalTeamsUseOneAppropriateStarterLevelFiveIvZeroAndExactAiFlags(string player, int species)
    {
        foreach (string gender in new[] { "MAY", "BRENDAN" })
        {
            string id = "TRAINER_" + gender + "_ROUTE_103_" + player;
            var team = SourceTrainerParties099.GenerateFromVerifiedLocalState(id, new Sfc32Random(0).Capture());
            var member = team.Party.Active!;
            Assert.Single(team.Party.Slots.OfType<PartyPokemon>());
            Assert.Equal(species, (int)member.Pokemon.Species);
            Assert.Equal(5, member.Pokemon.Level);
            Assert.Equal(NatureId.Hardy, member.Pokemon.Nature);
            Assert.Equal(new IndividualValues(0, 0, 0, 0, 0, 0), member.Pokemon.IVs);
            Assert.Null(member.HeldItem);
            Assert.Equal(gender == "BRENDAN" && player == "TREECKO" ? (TrainerAiFlags)11 : TrainerAiFlags.BasicTrainer, SourceTrainerParties099.CampaignAiFlags(id));
        }
    }
    [Fact]
    public void FarJumpUsesTwoTilesThirtyTwoTicksAndSourceHighArc()
    {
        var i = NativeSourceMovementCompiler.DecodeTimed("jump_2_down");
        Assert.True(i.Supported);
        Assert.Equal(SourceMovementKind.JumpFar, i.Kind);
        Assert.Equal(Facing.Down, i.Direction);
        Assert.Equal(32, i.DurationTicks);
        Assert.Equal(-4, SourceMovementRules.FarJumpOffsetY(1));
        Assert.Equal(-12, SourceMovementRules.FarJumpOffsetY(14));
        Assert.Equal(0, SourceMovementRules.FarJumpOffsetY(32));
    }
    [Fact]
    public void SixRivalGenerationProfilesMatchIndependentSemanticCrcPersonalityAndWorldRngVectors()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Corpus/route103-semantic-oracle-001.json")));
        foreach (var v in doc.RootElement.GetProperty("Vectors").EnumerateArray())
        {
            var r = new Sfc32Random(v.GetProperty("WorldSeed").GetUInt32());
            var (party, trace) = TrainerSeedContractV1.Generate(v.GetProperty("Symbol").GetString()!, v.GetProperty("PlayerOtid").GetUInt32(), ref r);
            var mon = party.Party.Active!;
            Assert.Equal(v.GetProperty("ProfileCrc32").GetUInt32(), trace.ProfileCrc32);
            Assert.Equal(v.GetProperty("ProfileSha256").GetString(), trace.ProfileSha256);
            Assert.Equal(v.GetProperty("LocalSeed").GetUInt32(), trace.LocalSeed);
            Assert.Equal(v.GetProperty("Personality").GetUInt32(), mon.Personality);
            Assert.Equal(v.GetProperty("EnemyOtid").GetUInt32(), Assert.Single(trace.EnemyOtidDraws));
            var after = v.GetProperty("WorldAfter");
            Assert.Equal(new Sfc32State(after[0].GetUInt32(), after[1].GetUInt32(), after[2].GetUInt32(), after[3].GetUInt32(), after[4].GetUInt32()), r.Capture());
            Assert.Equal(v.GetProperty("NextWorld").GetUInt32(), r.Next32());
            Assert.Equal(v.GetProperty("Species").GetUInt16(), (ushort)mon.Pokemon.Species);
            Assert.Equal(v.GetProperty("Ability").GetUInt16(), mon.Pokemon.AbilityId);
            // The retained GEN9 vectors still govern identity and RNG. The opening now uses the separate Emerald move table.
            int[] emeraldMoves = mon.Pokemon.Species switch
            {
                SpeciesId.Treecko => [1, 43],
                SpeciesId.Torchic => [10, 45],
                SpeciesId.Mudkip => [33, 45],
                _ => throw new InvalidDataException()
            };
            Assert.Equal(emeraldMoves, mon.Moves.Select(m => m.MoveId));
            var stats = mon.Pokemon.CalculateStats();
            Assert.Equal(v.GetProperty("Stats").EnumerateArray().Select(e => e.GetInt32()), new[] { (int)stats.Hp, stats.Attack, stats.Defense, stats.Speed, stats.SpecialAttack, stats.SpecialDefense });
        }
    }

    [Fact]
    public void FlagGuardProfileHasExplicitSchemaAndRejectsWritesBeforeAnyEffects()
    {
        string root = Path.Combine(Path.GetTempPath(), "Route103Guards001", Guid.NewGuid().ToString("N"));
        string dir = Path.Combine(root, "data/maps/LittlerootTown");
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "scripts.inc");
        File.WriteAllText(path, "Entry::\n goto_if_set FLAG_LATER, Later\n setvar VAR_EARLY, 1\n end\nLater::\n missing_native_capability\n end\n");
        var program = NativeSourceScriptCompiler.Compile("Entry", root, entryConditions: new Dictionary<string, int> { { "FLAG_LATER", 0 } });
        Assert.True(program.IsSupported);
        var data = DataDrivenEventProgramCodec.FromCompiled(program);
        Assert.Equal(3, data.SchemaVersion);
        Assert.Equal("control-flow-constraints-v2", data.Backend);
        Assert.Throws<NotSupportedException>(() => DataDrivenEventProgramCodec.ToCompiled(data with { SchemaVersion = 2 }));
        var content = new EventContentCatalog(new(1, [new("Entry", data, null)], [], new string('a', 64)));
        var maps = LegalNewGameTests.Content().Maps;
        var world = new WorldState("MAP_INSIDE_OF_TRUCK", 2, 2, Facing.Down, maps);
        Assert.Equal(2, content.GetExecutable("Entry", world).Operations.Count);
        world.SetFlag("FLAG_LATER");
        Assert.Throws<NotSupportedException>(() => content.GetExecutable("Entry", world));
        Assert.Equal(0, world.GetVar("VAR_EARLY"));
        File.WriteAllText(path, "Entry::\n setflag FLAG_LATER\n end\n");
        Assert.Throws<NotSupportedException>(() => NativeSourceScriptCompiler.Compile("Entry", root, entryConditions: new Dictionary<string, int> { { "FLAG_LATER", 0 } }));
        File.WriteAllText(path, "Entry::\n switch VAR_STORY\n end\n");
        Assert.Throws<NotSupportedException>(() => NativeSourceScriptCompiler.Compile("Entry", root, entryConditions: new Dictionary<string, int> { { "VAR_0x8000", 0 } }));
    }

}
