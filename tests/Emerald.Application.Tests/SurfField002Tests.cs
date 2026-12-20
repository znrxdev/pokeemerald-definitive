using System.Text.Json;
using Emerald.Battle;
using Emerald.Content;
using Emerald.Core;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class SurfField002Tests
{
    [Fact]
    public void SpecialShoreJumpUsesOnePixelOnEvenSourceTimerValues()
    {
        int[] displacements = [0,1,1,2,2,3,3,4,4,5,5,6,6,7,7,8,8,9,9,10,10,11,11,12,12,13,13,14,14,15,15,16,16];
        Assert.Equal(displacements, Enumerable.Range(0, 33).Select(SourceMovementRules.SpecialJumpPixels).ToArray());
    }

    private static TraversalSession AtShore(PlayerAvatar avatar, bool badge, bool learned,
        string map = "MAP_ROUTE102", ushort x = 39, ushort y = 2, uint seed = 1, Sfc32State? encounterRandom = null,
        NativeProject? native = null)
    {
        var original = LegalNewGameTests.New(avatar, seed);
        LegalNewGameTests.SettleTruck(original);
        var bundle = JsonSerializer.Deserialize<SourceEventBundle>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Corpus/surf-002.json")), EventContentCatalog.JsonOptions)!;
        var content = new EventContentCatalog(bundle, movementEnabled: true, sourceObjectsEnabled: true, sceneServicesEnabled: true);
        NativeTraversalContent worldContent = native is null ? new(original.Catalogue, content) :
            NativeWorldAdapter.Adapt(native, new string('a', 64), original.Catalogue.Maps, content);
        var shell = new TraversalSession(worldContent.Maps, map, x, y, Facing.Right, eventContent: worldContent.Events,
            options: new(TextSpeed.Instant), clockState: original.Events!.ClockState.Fork());
        var random = new Sfc32Random(7);
        var mon = CampaignBattleRules.Create(SpeciesId.Mudkip, 5, ref random);
        if (learned) mon = mon with { Moves = [.. mon.Moves, new(57, 15, 15)] };
        original.Party.SetSlot(0, mon);
        original.Party.SelectActive(0);
        var flags = badge ? new List<string> { "FLAG_BADGE05_GET" } : [];
        if (native is not null)
        {
            original.GameState.CampaignServices!.Acquisition!.ReceiveSourcePokedex();
            Assert.True(original.GameState.Inventory.TryAdd(ItemId.MasterBall, 1));
            flags.AddRange(["FLAG_SYS_POKEDEX_GET", "FLAG_ADVENTURE_STARTED"]);
        }
        var owner = original.CaptureGameSave();
        if (encounterRandom is { } prepared)
            owner = owner with { WorldRandom = new(prepared.A, prepared.B, prepared.C, prepared.Counter, prepared.Stream) };
        var location = shell.CaptureGameSave();
        var world = location.World with
        {
            PlayerName = owner.World.PlayerName, PlayerGender = owner.World.PlayerGender,
            Variables = owner.World.Variables, Flags = flags.ToArray()
        };
        return shell.CreateGameSaveCandidate(owner with { World = world, Actors = location.Actors },
            original.GameState.PlayerIdentity, services: original.CaptureCampaignServices(),
            acquisition: original.GameState.CampaignServices!.Acquisition!.Capture(),
            stacks: original.GameState.Inventory.StackSnapshot().ToArray(),
            campaignBerries: original.CaptureCampaignTimeline());
    }

    private static void AnswerShore(TraversalSession session, bool accept)
    {
        var events = session.Events!;
        Assert.True(EventProductCommands.Activate(session).Accepted);
        for (int i = 0; i < 120 && events.IsActive; i++)
        {
            var dialogue = events.Snapshot.Dialogue;
            if (events.Choice is {} choice && (dialogue is null ||
                dialogue is { TextComplete: true } && dialogue.Page == dialogue.PageCount))
                Assert.True(events.SelectChoice(choice.ExecutionId, choice.Revision, accept).Accepted);
            else if (dialogue is not null && events.CanConfirmDialogue)
                Assert.True(EventProductCommands.Activate(session).Accepted);
            if (!session.SurfOwnsInput) session.Tick(null);
        }
        Assert.False(events.IsActive, events.Snapshot.LastResult);
        Assert.Equal(accept, session.SurfOwnsInput);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void MissingPrerequisitesBlockInteractionAndOrdinaryWalking(bool badge, bool learned)
    {
        var session = AtShore(PlayerAvatar.Brendan, badge, learned);
        var before = session.GameState.RandomState;
        Assert.False(EventProductCommands.Activate(session).Accepted);
        Assert.True(session.TryCommand(Facing.Right));
        for (int i = 0; i < 8; i++) session.Tick(null);
        Assert.False(session.IsSurfing);
        Assert.Equal((39, 2), (session.Snapshot.X, session.Snapshot.Y));
        Assert.Equal(before, session.GameState.RandomState);
    }

    [Fact]
    public void DecliningTheOriginalPromptKeepsPartyPositionAndRandomState()
    {
        var session = AtShore(PlayerAvatar.Brendan, true, true);
        var before = session.GameState.RandomState;
        var member = session.Party.Active;
        AnswerShore(session, false);
        Assert.Equal((39, 2), (session.Snapshot.X, session.Snapshot.Y));
        Assert.Same(member, session.Party.Active);
        Assert.Equal(before, session.GameState.RandomState);
        Assert.DoesNotContain(session.Events!.Sounds!.Requests, r => r.Identity == "MUS_SURF");
        Assert.Null(session.SaveBlockedReason);
    }

    [Fact]
    public void FollowingResumesOnLandAfterSurfWithoutLosingTheSelection()
    {
        var session = AtShore(PlayerAvatar.Brendan, true, true, x: 38);
        uint personality = session.Party.Active!.Personality;
        session.SetFollower(personality);

        Assert.True(session.TryCommand(Facing.Right));
        for (int tick = 0; tick < TraversalSession.WalkTicks; tick++) session.Tick(null);
        Assert.NotNull(session.Follower);
        AnswerShore(session, true);
        for (int tick = 0; tick < 139; tick++)
        {
            Assert.Null(session.Follower);
            session.Tick(null);
        }
        Assert.True(session.IsSurfing);
        Assert.Equal(personality, session.FollowerPersonality);

        Assert.True(session.TryCommand(Facing.Left));
        for (int tick = 0; tick < TraversalSession.TurnTicks; tick++) session.Tick(null);
        Assert.True(session.TryCommand(Facing.Left));
        Assert.Equal("SurfDismount", session.Snapshot.Phase);
        for (int tick = 0; tick < SourceSurfRules.JumpTicks; tick++)
        {
            Assert.Null(session.Follower);
            session.Tick(null);
        }
        Assert.False(session.IsSurfing);
        Assert.True(session.TryCommand(Facing.Left));
        for (int tick = 0; tick < TraversalSession.WalkTicks; tick++) session.Tick(null);
        Assert.Equal(personality, session.Follower!.Value.Member.Personality);
        Assert.Equal((39, 2), ((int)session.Follower.Value.Pose.To.X, (int)session.Follower.Value.Pose.To.Y));
    }

    [Theory]
    [InlineData(PlayerAvatar.Brendan)]
    [InlineData(PlayerAvatar.May)]
    public void OriginalShoreFieldMoveOwnsControlsAndSavesOnWaterWithoutAFormatChange(PlayerAvatar avatar)
    {
        var session = AtShore(avatar, true, true);
        var before = session.GameState.RandomState;
        var member = session.Party.Active;
        AnswerShore(session, true);
        var durations = new Dictionary<string, int>();
        var windows = new Dictionary<(string Phase,int Elapsed),SurfFieldEffectSnapshot>();
        while (session.SurfOwnsInput)
        {
            var effect = session.SurfEffect!;
            string phase = effect.Phase;
            if (phase != "Jump") windows.Add((phase,effect.Elapsed),effect);
            durations[phase] = durations.GetValueOrDefault(phase) + 1;
            Assert.True(durations.Values.Sum() < 200);
            Assert.False(session.TryCommand(Facing.Left));
            Assert.NotNull(session.SaveBlockedReason);
            session.Tick(null);
        }
        Assert.Equal(new[]{24,2,20,10,30,12,7,2,32}, durations.Values);
        Assert.Equal(0, windows[("BannerOpen",0)].StreakOffset);
        var opened = windows[("MonEnter",0)];
        Assert.Equal((0,40,120,320,-320),(opened.BannerX,opened.BannerTop,opened.BannerBottom,opened.MonX,opened.StreakOffset));
        Assert.Equal(120, windows[("MonHold",0)].MonX);
        Assert.Equal(-80, windows[("MonExit",10)].MonX);
        Assert.Equal(-80, windows[("MonExit",11)].MonX);
        Assert.Equal(windows[("BannerRestore",0)].StreakOffset, windows[("BannerRestore",1)].StreakOffset);
        Assert.Equal((40, 2, 1), (session.Snapshot.X, session.Snapshot.Y, (int)session.Snapshot.Elevation));
        Assert.True(session.IsSurfing);
        Assert.Equal("MUS_SURF", session.SourceMapMusic);
        Assert.Same(member, session.Party.Active);
        Assert.Equal(before, session.GameState.RandomState);

        var store = new GameSaveStore(Path.Combine(Path.GetTempPath(), "Surf002", Guid.NewGuid().ToString("N")));
        var saved = store.Save("surf.json", session);
        Assert.True(saved.Success, saved.Reason);
        var loaded = store.Load("surf.json", session);
        Assert.True(loaded.Success, loaded.Reason);
        var copy = loaded.Candidate!;
        Assert.True(copy.IsSurfing);
        Assert.Equal("MUS_SURF", copy.SourceMapMusic);
        Assert.Equal(before, copy.GameState.RandomState);
        Assert.Equal(session.GameState.PlayerIdentity, copy.GameState.PlayerIdentity);
        Assert.Equal(member!.Moves.ToArray(), copy.Party.Active!.Moves.ToArray());

        Assert.True(copy.TryCommand(Facing.Left));
        for (int i = 0; i < TraversalSession.TurnTicks; i++) copy.Tick(null);
        Assert.True(copy.TryCommand(Facing.Left));
        Assert.Equal("SurfDismount", copy.Snapshot.Phase);
        Assert.Equal(32, copy.Snapshot.RemainingTicks);
        for (int i = 0; i < 32; i++) copy.Tick(null);
        Assert.False(copy.IsSurfing);
        Assert.Equal((39, 2, 3), (copy.Snapshot.X, copy.Snapshot.Y, (int)copy.Snapshot.Elevation));
        Assert.Equal("MUS_ROUTE101", copy.SourceMapMusic);
        Assert.Null(copy.SaveBlockedReason);
    }

    [Fact]
    public void PartyActionStartsTheSameEffectWithItsOwnSelectedMember()
    {
        var session = AtShore(PlayerAvatar.May, true, true, "MAP_ROUTE103", 21, 8);
        var menu = session.Events!.Menus!;
        void Command(CampaignMenuCommand command) => Assert.True(menu.Handle(menu.Snapshot.Revision, command));
        void Choose(string entry)
        {
            for (int i = 0; i < 12 && menu.Snapshot.Entries[menu.Snapshot.Selection] != entry; i++)
                Command(CampaignMenuCommand.Down);
            Assert.Equal(entry, menu.Snapshot.Entries[menu.Snapshot.Selection]);
            Command(CampaignMenuCommand.Confirm);
        }
        menu.OpenField();
        Choose("POKéMON");
        Command(CampaignMenuCommand.Confirm);
        Choose("SURF");
        Assert.False(menu.IsOpen);
        Assert.Null(session.Events.Choice);
        Assert.Equal(SpeciesId.Mudkip, session.SurfEffect?.Species);
        for (int i = 0; i < 139; i++) session.Tick(null);
        Assert.True(session.IsSurfing);
        Assert.Equal((22, 8), (session.Snapshot.X, session.Snapshot.Y));
        Assert.True(session.TryCommand(Facing.Right, runHeld: true));
        Assert.Equal(8, session.Snapshot.RemainingTicks);
        Assert.False(session.IsRunningStep);
    }

    [Theory]
    [InlineData("MAP_ROUTE102",39,2,16,183,21,CampaignBattleTerrain.Pond)]
    [InlineData("MAP_ROUTE103",21,8,21,72,26,CampaignBattleTerrain.Water)]
    public void ACompletedOrdinarySurfStepStartsTheSharedBattleWithTheSourceWaterProfile(
        string map, ushort shoreX, ushort y, int behavior, ushort species, byte level, CampaignBattleTerrain terrain)
    {
        var session = AtShore(PlayerAvatar.Brendan, true, true, map, shoreX, y, seed: 3,
            encounterRandom: new Sfc32State(999046198, 352751775, 428208637, 17, 1));
        var before = session.GameState.RandomState;
        var member = session.Party.Active;
        AnswerShore(session, true);
        for (int i = 0; i < 139; i++) session.Tick(null);
        Assert.True(session.IsSurfing);
        Assert.Empty(session.WildObservations);
        Assert.Equal(before, session.GameState.RandomState);
        for (int i = 0; i < 12; i++) session.Tick(null);
        Assert.Empty(session.WildObservations);

        for (int i = 0; i < 7; i++)
        {
            Facing direction = i % 2 == 0 ? Facing.Right : Facing.Left;
            if (session.Snapshot.Facing != direction)
            {
                var turnRandom = session.GameState.RandomState;
                Assert.True(session.TryCommand(direction));
                Assert.Equal("Turning", session.Snapshot.Phase);
                for (int tick = 0; tick < TraversalSession.TurnTicks; tick++) session.Tick(null);
                Assert.Equal(i, session.WildObservations.Count);
                Assert.Equal(turnRandom, session.GameState.RandomState);
            }
            Assert.True(session.TryCommand(direction));
            var stepRandom = session.GameState.RandomState;
            for (int tick = 1; tick < SourceSurfRules.StepTicks; tick++) session.Tick(null);
            Assert.Equal(i, session.WildObservations.Count);
            Assert.Equal(stepRandom, session.GameState.RandomState);
            Assert.Null(session.WildBattle);
            session.Tick(null);
            Assert.Null(session.WildFailure);
            Assert.Equal(i + 1, session.WildObservations.Count);
            var observation = session.WildObservations[i];
            Assert.Equal(behavior, observation.Behavior);
            Assert.Equal((shoreX + (i % 2 == 0 ? 2 : 1), (int)y), (observation.X, observation.Y));
            if (i < 4)
            {
                Assert.Equal(WildStepStatus.Immunity, observation.Result.Status);
                Assert.Equal(before, session.GameState.RandomState);
            }
        }

        // Literal seed-3 vectors from the independent native-derived water corpus.
        var result = session.WildObservations[^1].Result;
        Assert.Equal(WildStepStatus.Encountered, result.Status);
        Assert.Equal(new Sfc32State(3855047461, 300280516, 2941492365, 19, 1), result.Before);
        Assert.Equal(new Sfc32State(708127709, 1144982986, 789723575, 25, 1), result.After);
        Assert.Equal(result.After, session.GameState.RandomState);
        Assert.Equal(45, result.RateRoll);
        Assert.Equal(25, result.SlotRoll);
        Assert.Equal(1817935988u, result.Opponent!.Personality);
        var view = Assert.IsType<EncounterBattleMenu>(session.WildMenu).Snapshot;
        Assert.Equal((SpeciesId)species, view.Opponent);
        Assert.Equal(level, view.OpponentLevel);
        Assert.Equal(terrain, view.Terrain);
        Assert.True(session.WildOwnsInput);
        Assert.NotNull(session.SaveBlockedReason);
        Assert.False(session.TryCommand(Facing.Left));
        Assert.Same(member, session.Party.Active);
    }

    [Theory]
    [InlineData(NativeTerrain.Water, CampaignBattleTerrain.Pond)]
    [InlineData(NativeTerrain.DeepWater, CampaignBattleTerrain.Water)]
    [InlineData(NativeTerrain.OceanWater, CampaignBattleTerrain.Water)]
    public void NativeOldRodUsesShoreTableWithoutSurfOrBadge(NativeTerrain water, CampaignBattleTerrain battleTerrain)
    {
        const string id = "MAP_TEST_FISHING";
        var terrain = Enumerable.Repeat(NativeTerrain.Walk, 25).ToArray();
        terrain[13] = water;
        var shore = new NativeMap(id, "Dock", 5, 5, "test", new(2, 2), terrain,
            [new("ground", false, Enumerable.Repeat("tile", terrain.Length).ToArray())])
        {
            CampaignMapType = NativeCampaignMapType.Town, CampaignRegion = "MAPSEC_DEWFORD_TOWN",
            Elevations = terrain.Select(t => t == water ? (byte)1 : (byte)3).ToArray(),
            Encounters = [new(NativeEncounterMethod.OldRod, 100, [new(129, 5, 10, 100)])]
        };
        var project = new NativeProject(NativeContentJson.SchemaVersion, "test-fishing", "Dock",
            [new("test", "test.png", "Generated test pixels", [new("tile", 0, 0)])], [shore]);
        var game = AtShore(PlayerAvatar.Brendan, false, false, map: id, x: 2, native: project);
        var rod = ItemCatalog.ResolveRuntimeId("ITEM_OLD_ROD");
        Assert.True(game.GameState.Inventory.TryAdd(rod, 1));
        game.GameState.ToggleRegisteredKeyItem(rod);
        if (water == NativeTerrain.OceanWater)
        {
            var menu = game.Events!.Menus!;
            void Press(CampaignMenuCommand input) => Assert.True(menu.Handle(menu.Snapshot.Revision, input));
            menu.OpenField();
            for (int i = 0; i < 10 && menu.Snapshot.Entries[menu.Snapshot.Selection] != "BAG"; i++)
                Press(CampaignMenuCommand.Down);
            Press(CampaignMenuCommand.Confirm);
            for (int i = 0; i < 5 && menu.Snapshot.Pocket != 4; i++) Press(CampaignMenuCommand.Right);
            Press(CampaignMenuCommand.Confirm);
            Press(CampaignMenuCommand.Confirm);
            for (int frame = 0; frame < 200 && menu.IsOpen; frame++) game.Events.TickFieldMenuFrame();
            Assert.False(menu.IsOpen);
        }
        else Assert.True(game.UseRegisteredKeyItem().Accepted);
        Assert.Equal(FishingPhase.Casting, game.Fishing?.Phase);
        Assert.NotNull(game.SaveBlockedReason);
        Assert.False(game.TryCommand(Facing.Left));
        Assert.True(game.SubmitFishingCommand(cancel: true));
        Assert.Null(game.WildMenu);
        Assert.Null(game.SaveBlockedReason);
        Assert.True(game.UseRegisteredKeyItem().Accepted);
        for (int tick = 0; tick < 120 && game.Fishing?.Phase != FishingPhase.Waiting; tick++)
            game.Tick(null);
        Assert.Equal(FishingPhase.Waiting, game.Fishing?.Phase);
        Assert.True(game.SubmitFishingCommand(cancel: false));
        Assert.Equal(FishingPhase.Escaped, game.Fishing?.Phase);
        Assert.True(game.SubmitFishingCommand(cancel: false));
        Assert.Null(game.WildMenu);

        Assert.True(game.UseRegisteredKeyItem().Accepted);
        for (int tick = 0; tick < 120 && game.Fishing?.Phase != FishingPhase.Escaped; tick++)
            game.Tick(null);
        Assert.Equal(FishingPhase.Escaped, game.Fishing?.Phase);
        Assert.True(game.SubmitFishingCommand(cancel: false));
        Assert.Null(game.WildMenu);
        Assert.True(game.UseRegisteredKeyItem().Accepted);
        for (int tick = 0; tick < 120 && game.Fishing?.Phase != FishingPhase.Bite; tick++)
            game.Tick(null);
        Assert.Equal(FishingPhase.Bite, game.Fishing?.Phase);
        Assert.True(game.SubmitFishingCommand(cancel: false));
        Assert.Null(game.Fishing);
        Assert.Equal(SpeciesId.Magikarp, game.WildMenu!.Snapshot.Opponent);
        Assert.Equal(battleTerrain, game.WildMenu.Snapshot.Terrain);
        Assert.InRange(game.WildMenu.Snapshot.OpponentLevel, (byte)5, (byte)10);
        Assert.False(game.UseRegisteredKeyItem().Accepted);
        Assert.Equal(1, game.GameState.Inventory.Count(rod));
        Assert.False(game.IsSurfing);
        var position = game.WorldSnapshot.Position;
        for (int attempt = 0; attempt < 100 && game.WildMenu is { } menu; attempt++)
        {
            var view = menu.Snapshot;
            var command = view.Phase == "Actions" ? BattleMenuGrid.Toward(view.ActionSelection, 3) : CampaignBattleCommand.Confirm;
            Assert.True(game.SubmitWildCommand(view.ExecutionId, view.Revision, command));
        }
        game.Tick(null);
        Assert.Null(game.WildMenu);
        Assert.Equal(position, game.WorldSnapshot.Position);
        Assert.Null(game.SaveBlockedReason);
    }

    [Theory]
    [InlineData(NativeTerrain.Water, CampaignBattleTerrain.Pond)]
    [InlineData(NativeTerrain.DeepWater, CampaignBattleTerrain.Water)]
    [InlineData(NativeTerrain.OceanWater, CampaignBattleTerrain.Water)]
    public void NativeWaterTableUsesNormalSurfCaptureAndSaveReturn(NativeTerrain water, CampaignBattleTerrain battleTerrain)
    {
        const string map = "MAP_TEST_NATIVE_POND";
        var terrain = Enumerable.Repeat(NativeTerrain.Walk, 25).ToArray();
        terrain[11] = NativeTerrain.Grass;
        terrain[13] = terrain[14] = water;
        byte[] height = terrain.Select(tile => tile == water ? (byte)1 : (byte)3).ToArray();
        var pond = new NativeMap(map, "Test Pond", 5, 5, "test-tiles", new(2, 2), terrain,
            [new("ground", false, Enumerable.Repeat("tile", terrain.Length).ToArray())])
        {
            CampaignMapType = NativeCampaignMapType.Route, CampaignRegion = "MAPSEC_ROUTE_104", Elevations = height,
            Encounters =
            [
                new(NativeEncounterMethod.Land, 20, [new(261, 4, 5, 100)]),
                new(NativeEncounterMethod.Water, 180, [new(72, 5, 7, 100)])
            ]
        };
        var project = new NativeProject(NativeContentJson.SchemaVersion, "test-pond", "Test Pond",
            [new("test-tiles", "test.png", "Generated test pixels", [new("tile", 0, 0)])], [pond]);
        byte[] image = ForgePng.Write(new(16, 16, new byte[16 * 16 * 4]));
        project = NativeContentFiles.Parse<NativeProject>(NativeContentFiles.Encode(project));
        Assert.Empty(NativeContentValidation.Validate(project, _ => image));

        var session = AtShore(PlayerAvatar.Brendan, badge: true, learned: true, map: map, x: 2, native: project);
        var before = session.GameState.RandomState;
        AnswerShore(session, true);
        for (int tick = 0; tick < 139; tick++) session.Tick(null);
        Assert.True(session.IsSurfing);
        Assert.Equal(before, session.GameState.RandomState);
        Assert.Empty(session.WildObservations);

        void Step(Facing direction, int stepTicks)
        {
            if (session.Snapshot.Facing != direction)
            {
                Assert.True(session.TryCommand(direction));
                for (int tick = 0; tick < TraversalSession.TurnTicks; tick++) session.Tick(null);
            }
            Assert.True(session.TryCommand(direction));
            for (int tick = 0; tick < stepTicks; tick++) session.Tick(null);
        }

        for (int step = 0; step < 5; step++)
            Step(step % 2 == 0 ? Facing.Right : Facing.Left, SourceSurfRules.StepTicks);
        Assert.All(session.WildObservations.Take(4), step => Assert.Equal(WildStepStatus.Immunity, step.Result.Status));
        var encounter = session.WildObservations.Last().Result;
        Assert.Equal(WildStepStatus.Encountered, encounter.Status);
        Assert.Equal(before, encounter.Before);
        Assert.Equal("Authored MAP_TEST_NATIVE_POND water encounter", encounter.Reason);
        Assert.Equal(battleTerrain, session.WildMenu!.Snapshot.Terrain);
        Assert.Equal((SpeciesId)72, session.WildMenu.Snapshot.Opponent);
        Assert.InRange(session.WildMenu.Snapshot.OpponentLevel, (byte)5, (byte)7);
        Assert.False(session.TryCommand(Facing.Left));

        void Press(CampaignBattleCommand command)
        {
            var view = session.WildMenu!.Snapshot;
            Assert.True(session.SubmitWildCommand(view.ExecutionId, view.Revision, command));
        }
        Press(CampaignBattleCommand.Right);
        Press(CampaignBattleCommand.Confirm);
        Press(CampaignBattleCommand.Right);
        Press(CampaignBattleCommand.Confirm);
        Press(CampaignBattleCommand.Confirm);
        for (int i = 0; session.WildMenu is { } menu && i < 10; i++)
            Press(menu.Phase == "CaptureNameQuestion" ? CampaignBattleCommand.Cancel : CampaignBattleCommand.Confirm);
        Assert.Null(session.WildMenu);
        Assert.True(session.IsSurfing);
        Assert.Equal((4, 2), (session.Snapshot.X, session.Snapshot.Y));
        var caught = session.Party.Slots[1]!;
        Assert.Equal(encounter.Opponent!.Personality, caught.Personality);
        Assert.Equal((ushort)19, caught.Origin005!.MetLocationId);
        Assert.Equal((byte)ItemId.MasterBall, caught.Origin005.BallId);
        Assert.Equal(0, session.GameState.Inventory.Count(ItemId.MasterBall));
        session.Tick(null);

        var store = new GameSaveStore(Path.Combine(Path.GetTempPath(), "NativeWater", Guid.NewGuid().ToString("N")));
        var saved = store.Save("surf.json", session);
        Assert.True(saved.Success, saved.Reason);
        var loaded = store.Load("surf.json", session);
        Assert.True(loaded.Success, loaded.Reason);
        session = loaded.Candidate!;
        Assert.True(session.IsSurfing);
        Assert.Equal(caught.Origin005, session.Party.Slots[1]!.Origin005);
        Step(Facing.Left, SourceSurfRules.StepTicks);
        Step(Facing.Left, SourceSurfRules.JumpTicks);
        Assert.False(session.IsSurfing);
        Assert.Equal((2, 2), (session.Snapshot.X, session.Snapshot.Y));
        Assert.Null(session.SaveBlockedReason);
    }
}
