using System.Text.Json;
using Emerald.Battle;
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
        string map = "MAP_ROUTE102", ushort x = 39, ushort y = 2, uint seed = 1, Sfc32State? encounterRandom = null)
    {
        var original = LegalNewGameTests.New(avatar, seed);
        LegalNewGameTests.SettleTruck(original);
        var bundle = JsonSerializer.Deserialize<SourceEventBundle>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Corpus/surf-002.json")), EventContentCatalog.JsonOptions)!;
        var content = new EventContentCatalog(bundle, movementEnabled: true, sourceObjectsEnabled: true, sceneServicesEnabled: true);
        var shell = new TraversalSession(original.Catalogue, map, x, y, Facing.Right, eventContent: content,
            options: new(TextSpeed.Instant), clockState: original.Events!.ClockState.Fork002());
        var random = new Sfc32Random(7);
        var mon = CampaignBattleRules066.Create(SpeciesId.Mudkip, 5, ref random);
        if (learned) mon = mon with { Moves = [.. mon.Moves, new(57, 15, 15)] };
        original.Party.SetSlot(0, mon);
        original.Party.SelectActive(0);
        var owner = original.CaptureGameSave();
        if (encounterRandom is { } prepared)
            owner = owner with { WorldRandom = new(prepared.A, prepared.B, prepared.C, prepared.Counter, prepared.Stream) };
        var location = shell.CaptureGameSave();
        var world = location.World with
        {
            PlayerName = owner.World.PlayerName, PlayerGender = owner.World.PlayerGender,
            Variables = owner.World.Variables, Flags = badge ? ["FLAG_BADGE05_GET"] : []
        };
        return shell.CreateGameSaveCandidate(owner with { World = world, Actors = location.Actors },
            original.GameState.PlayerIdentity, services: original.CaptureCampaignServices005(),
            acquisition: original.GameState.CampaignServices005!.Acquisition006!.Capture(),
            stacks008: original.GameState.Inventory.StackSnapshot008().ToArray(),
            campaignBerries002: original.CaptureCampaignStateV2());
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
            if (!session.SurfOwnsInput002) session.Tick(null);
        }
        Assert.False(events.IsActive, events.Snapshot.LastResult);
        Assert.Equal(accept, session.SurfOwnsInput002);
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
        Assert.False(session.IsSurfing002);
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
        Assert.True(session.IsSurfing002);
        Assert.Equal(personality, session.FollowerPersonality);

        Assert.True(session.TryCommand(Facing.Left));
        for (int tick = 0; tick < TraversalSession.TurnTicks; tick++) session.Tick(null);
        Assert.True(session.TryCommand(Facing.Left));
        Assert.Equal("SurfDismount", session.Snapshot.Phase);
        for (int tick = 0; tick < SourceSurfRules002.JumpTicks; tick++)
        {
            Assert.Null(session.Follower);
            session.Tick(null);
        }
        Assert.False(session.IsSurfing002);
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
        var windows = new Dictionary<(string Phase,int Elapsed),SurfFieldEffectSnapshot002>();
        while (session.SurfOwnsInput002)
        {
            var effect = session.SurfEffect002!;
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
        Assert.True(session.IsSurfing002);
        Assert.Equal("MUS_SURF", session.SourceMapMusic005);
        Assert.Same(member, session.Party.Active);
        Assert.Equal(before, session.GameState.RandomState);

        var store = new GameSaveStore(Path.Combine(Path.GetTempPath(), "Surf002", Guid.NewGuid().ToString("N")));
        var saved = store.Save("surf.json", session);
        Assert.True(saved.Success, saved.Reason);
        var loaded = store.Load("surf.json", session);
        Assert.True(loaded.Success, loaded.Reason);
        var copy = loaded.Candidate!;
        Assert.True(copy.IsSurfing002);
        Assert.Equal("MUS_SURF", copy.SourceMapMusic005);
        Assert.Equal(before, copy.GameState.RandomState);
        Assert.Equal(session.GameState.PlayerIdentity, copy.GameState.PlayerIdentity);
        Assert.Equal(member!.Moves.ToArray(), copy.Party.Active!.Moves.ToArray());

        Assert.True(copy.TryCommand(Facing.Left));
        for (int i = 0; i < TraversalSession.TurnTicks; i++) copy.Tick(null);
        Assert.True(copy.TryCommand(Facing.Left));
        Assert.Equal("SurfDismount", copy.Snapshot.Phase);
        Assert.Equal(32, copy.Snapshot.RemainingTicks);
        for (int i = 0; i < 32; i++) copy.Tick(null);
        Assert.False(copy.IsSurfing002);
        Assert.Equal((39, 2, 3), (copy.Snapshot.X, copy.Snapshot.Y, (int)copy.Snapshot.Elevation));
        Assert.Equal("MUS_ROUTE101", copy.SourceMapMusic005);
        Assert.Null(copy.SaveBlockedReason);
    }

    [Fact]
    public void PartyActionStartsTheSameEffectWithItsOwnSelectedMember()
    {
        var session = AtShore(PlayerAvatar.May, true, true, "MAP_ROUTE103", 21, 8);
        var menu = session.Events!.Menus001!;
        void Command(CampaignMenuCommand001 command) => Assert.True(menu.Handle(menu.Snapshot.Revision, command));
        void Choose(string entry)
        {
            for (int i = 0; i < 12 && menu.Snapshot.Entries[menu.Snapshot.Selection] != entry; i++)
                Command(CampaignMenuCommand001.Down);
            Assert.Equal(entry, menu.Snapshot.Entries[menu.Snapshot.Selection]);
            Command(CampaignMenuCommand001.Confirm);
        }
        menu.OpenField();
        Choose("POKéMON");
        Command(CampaignMenuCommand001.Confirm);
        Choose("SURF");
        Assert.False(menu.IsOpen);
        Assert.Null(session.Events.Choice);
        Assert.Equal(SpeciesId.Mudkip, session.SurfEffect002?.Species);
        for (int i = 0; i < 139; i++) session.Tick(null);
        Assert.True(session.IsSurfing002);
        Assert.Equal((22, 8), (session.Snapshot.X, session.Snapshot.Y));
        Assert.True(session.TryCommand(Facing.Right, runHeld: true));
        Assert.Equal(8, session.Snapshot.RemainingTicks);
        Assert.False(session.IsRunningStep002);
    }

    [Theory]
    [InlineData("MAP_ROUTE102",39,2,16,183,21,CampaignBattleTerrain002.Pond)]
    [InlineData("MAP_ROUTE103",21,8,21,72,26,CampaignBattleTerrain002.Water)]
    public void ACompletedOrdinarySurfStepStartsTheSharedBattleWithTheSourceWaterProfile(
        string map, ushort shoreX, ushort y, int behavior, ushort species, byte level, CampaignBattleTerrain002 terrain)
    {
        var session = AtShore(PlayerAvatar.Brendan, true, true, map, shoreX, y, seed: 3,
            encounterRandom: new Sfc32State(999046198, 352751775, 428208637, 17, 1));
        var before = session.GameState.RandomState;
        var member = session.Party.Active;
        AnswerShore(session, true);
        for (int i = 0; i < 139; i++) session.Tick(null);
        Assert.True(session.IsSurfing002);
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
            for (int tick = 1; tick < SourceSurfRules002.StepTicks; tick++) session.Tick(null);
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
        var view = Assert.IsType<EncounterBattleMenu067>(session.WildMenu).Snapshot;
        Assert.Equal((SpeciesId)species, view.Opponent);
        Assert.Equal(level, view.OpponentLevel);
        Assert.Equal(terrain, view.Terrain002);
        Assert.True(session.WildOwnsInput);
        Assert.NotNull(session.SaveBlockedReason);
        Assert.False(session.TryCommand(Facing.Left));
        Assert.Same(member, session.Party.Active);
    }
}
