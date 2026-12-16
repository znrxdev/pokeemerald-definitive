using Emerald.Battle;
using Emerald.Core;
using Emerald.World;
using Xunit;
using MapPosition = Emerald.World.MapPosition;

namespace Emerald.Application.Tests;

public sealed class FollowerTests
{
    [Theory]
    [InlineData(Facing.Right)]
    [InlineData(Facing.Left)]
    [InlineData(Facing.Up)]
    [InlineData(Facing.Down)]
    public void RepeatedReversalsKeepTheFollowerOnItsInterpolatedPath(Facing first)
    {
        var session = new TraversalSession(new([Arena()]), "Arena", 2, 2, first,
            startup: new(0, ["FLAG_SYS_B_DASH"], "", []), gameState: Create().GameState);
        session.SetFollower(session.Party.Active!.Personality);
        Walk(session, first);

        for (int step = 0; step < 6; step++)
        {
            var before = session.Snapshot;
            var prior = session.Follower!.Value.Pose;
            var expected = new FollowerPose(prior.To, before.To, before.Facing);
            VerifyMovingFrameSequence(session, TerrainRules.Opposite(before.Facing), expected, running: step % 2 == 1);
            Assert.Equal(prior.To, session.Snapshot.To);
        }
    }

    [Fact]
    public void AConnectedEdgeKeepsItsTrailWhileEntryCallbacksAreQueued()
    {
        var session = new TraversalSession(new([Map("West", "East", Facing.Right), Map("East", "West", Facing.Left)]),
            "West", 1, 1, Facing.Right, gameState: Create().GameState,
            eventContent: new(new(1, [], [], new string('0', 64)), sceneServicesEnabled: true),
            mapScripts: [new("East", "fixture", new string('0', 64), [], [])]);
        session.SetFollower(session.Party.Active!.Personality);
        Walk(session, Facing.Right);
        Walk(session, Facing.Right);

        var outbound = new FollowerPose(new("West", 2, 1), new("West", 3, 1), Facing.Right);
        VerifyMovingFrameSequence(session, Facing.Right, outbound, enteredMap: () =>
        {
            Assert.Equal("EntryPending", session.Lifecycle!.Phase);
            Assert.Equal("East", session.Snapshot.Map);
            Assert.False(session.Events!.IsActive);
        });

        var inbound = new FollowerPose(new("West", 3, 1), new("East", 0, 1), Facing.Right);
        VerifyMovingFrameSequence(session, Facing.Left, inbound);
        Assert.Equal(new MapPosition("West", 3, 1), session.Snapshot.To);
        Assert.Equal(new MapPosition("East", 0, 1), session.Follower!.Value.Pose.To);
    }

    [Fact]
    public void FollowsVacatedCellsAtWalkingAndRunningSpeedThroughAConnectedEdge()
    {
        var session = Create();
        Assert.Null(session.Follower);
        session.SetFollower(session.Party.Active!.Personality);
        var random = session.GameState.RandomState;

        Walk(session, Facing.Right);
        Assert.Equal(new MapPosition("West", 1, 1), session.Follower!.Value.Pose.To);
        session.Tick(Facing.Right, runHeld: true);
        Assert.Equal(TraversalSession.RunTicks, session.Snapshot.DurationTicks);
        Assert.Equal(new FollowerPose(new("West", 1, 1), new("West", 2, 1), Facing.Right),
            session.Follower!.Value.Pose);
        for (int i = 1; i < TraversalSession.RunTicks; i++) session.Tick(null);

        Walk(session, Facing.Right);
        Assert.Equal(new MapPosition("East", 0, 1), session.WorldSnapshot.Position);
        Assert.Equal(new MapPosition("West", 3, 1), session.Follower!.Value.Pose.To);
        session.Tick(Facing.Right);
        Assert.Equal(new FollowerPose(new("West", 3, 1), new("East", 0, 1), Facing.Right),
            session.Follower!.Value.Pose);
        for (int i = 1; i < TraversalSession.WalkTicks; i++) session.Tick(null);

        Assert.Equal(random, session.GameState.RandomState);
        Assert.Empty(session.Occupants);
    }

    [Fact]
    public void BlockedMovementDoesNotAdvanceTheFollowerAndFaintingHidesIt()
    {
        var session = Create();
        var member = session.Party.Active!;
        session.SetFollower(member.Personality);
        Walk(session, Facing.Right);
        var prior = session.Follower!.Value.Pose;
        for (int i = 0; i < 8; i++) session.Tick(Facing.Up);
        Assert.Equal(new MapPosition("West", 2, 1), session.WorldSnapshot.Position);
        Assert.Equal(prior, session.Follower!.Value.Pose);

        session.Party.UpdateSlot(0, creature => creature with { CurrentHp = 0 });
        session.Tick(null);
        Assert.Null(session.Follower);
        Assert.Equal(member.Personality, session.FollowerPersonality);
        session.Party.SetSlot(0, null);
        Assert.Null(session.FollowerPersonality);
    }

    [Fact]
    public void ABlockedNpcStepLeavesTheFollowerInPlaceAndTheActionKeyCanMakeItReact()
    {
        var arena = Arena() with
        {
            Objects = [new("blocker", "fixture", 4, 2, 3, "MOVEMENT_TYPE_FACE_LEFT", "0", "{\"script\":\"0\"}")]
        };
        var session = new TraversalSession(new([arena]), arena.Id, 2, 2, Facing.Right, gameState: Create().GameState);
        session.SetFollower(session.Party.Active!.Personality);
        Walk(session, Facing.Right);

        var pose = session.Follower!.Value.Pose;
        Assert.Equal("Object", session.Tick(Facing.Right).LastOutcome);
        for (int tick = 1; tick < TraversalSession.TurnTicks; tick++) session.Tick(null);
        Assert.Equal(pose, session.Follower!.Value.Pose);
        Assert.False(session.Interact().Accepted);

        session.Tick(Facing.Left);
        Assert.False(session.Interact().Accepted);
        for (int tick = 1; tick < TraversalSession.TurnTicks; tick++) session.Tick(null);
        Assert.Equal("FollowerReacted", session.Interact().Reason);
        Assert.Equal(Facing.Right, session.Follower!.Value.Pose.Facing);
        Assert.Equal(1, session.FollowerReactionElapsed);
        for (int tick = 0; tick < TraversalSession.FollowerReactionTicks; tick++) session.Tick(null);
        Assert.Equal(0, session.FollowerReactionElapsed);
        Assert.Equal(pose.To, session.Follower!.Value.Pose.To);
    }

    [Fact]
    public void TheFollowerRepeatsALedgeJumpOnTheNextAcceptedStep()
    {
        var arena = Arena();
        arena = arena with
        {
            Cells = arena.Cells.Select(cell => cell is { X: 2, Y: 2 } ? cell with { Behavior = 0x3B } : cell).ToArray()
        };
        var session = new TraversalSession(new([arena]), arena.Id, 2, 0, Facing.Down, gameState: Create().GameState);
        session.SetFollower(session.Party.Active!.Personality);
        Walk(session, Facing.Down);
        VerifyMovingFrameSequence(session, Facing.Down, new(new("Arena", 2, 0), new("Arena", 2, 1), Facing.Down),
            durationOverride: TraversalSession.LedgeJumpTicks);
        Assert.Equal(new MapPosition("Arena", 2, 3), session.Snapshot.To);
        VerifyMovingFrameSequence(session, Facing.Right,
            new(new("Arena", 2, 1), new("Arena", 2, 3), Facing.Down, Jumping: true));
    }

    [Fact]
    public void APortalClearsTheOldTrailAndTheNextSafeStepSpawnsTheFollower()
    {
        var west = Map("West", "East", Facing.Right);
        var east = Map("East", "West", Facing.Left);
        west = Portal(west, 3, 1, 0x61, east.Id);
        east = Portal(east, 1, 1, 0x60, west.Id);
        var state = Create().GameState;
        var session = new TraversalSession(new([west, east]), west.Id, 1, 1, Facing.Right,
            warpResources: _ => new(true, "Ready"), gameState: state);
        session.SetFollower(session.Party.Active!.Personality);
        Walk(session, Facing.Right);
        Assert.NotNull(session.Follower);
        Walk(session, Facing.Right);
        Assert.True(session.WarpSnapshot.InputLocked);
        Assert.Null(session.Follower);

        for (int i = 0; i < 30; i++) session.Tick(null);
        Assert.Equal(new MapPosition("East", 1, 2), session.WorldSnapshot.Position);
        Assert.Null(session.Follower);
        Walk(session, Facing.Right);
        Assert.Equal(new MapPosition("East", 1, 2), session.Follower!.Value.Pose.To);
    }

    [Fact]
    public void PartyMenuSelectsAndStopsFollowingThroughItsOrdinaryCommands()
    {
        var session = Create(withMenus: true);
        var menu = session.Events!.Menus!;
        var personality = session.Party.Active!.Personality;
        session.ConfigureFollowerMenu(member => member.Personality == personality);
        menu.OpenField();
        Select(menu, "POKéMON");
        Press(menu, CampaignMenuCommand.Confirm);
        Select(menu, "FOLLOW");
        Assert.Equal(personality, session.FollowerPersonality);
        Press(menu, CampaignMenuCommand.Confirm);
        Select(menu, "STOP FOLLOW");
        Assert.Null(session.FollowerPersonality);
    }

    [Fact]
    public void SavesTheSelectionByIdentityAndLoadsEarlierSavesWithFollowingOff()
    {
        var directory = Directory.CreateTempSubdirectory("EmeraldFollower-");
        try
        {
            var session = Create();
            var identity = session.Party.Active!.Personality;
            var store = new GameSaveStore(directory.FullName);
            File.WriteAllBytes(Path.Combine(directory.FullName, "older.json"), HistoricalSaveFixtures.EncodeHistorical(session));
            Assert.True(store.Save("without-follower.json", session).Success);
            var without = GameSaveSerializer.Decode(File.ReadAllBytes(Path.Combine(directory.FullName, "without-follower.json")));
            Assert.Null(without.FollowerPersonality);
            session.SetFollower(identity);
            session.Party.SwapSlots(0, 1);
            Walk(session, Facing.Right);
            var saved = store.Save("follower.json", session);
            Assert.True(saved.Success, saved.Reason);
            Assert.Contains($"V{GameSave.CurrentSchema}", saved.Reason);
            Assert.NotNull(store.ReadSummary("follower.json"));

            var load = store.Load("follower.json", session);
            Assert.True(load.Success, load.Reason);
            var restored = load.Candidate!;
            Assert.Equal(identity, restored.FollowerPersonality);
            Assert.Equal(identity, restored.Party.Slots[1]!.Personality);
            Assert.Null(restored.Follower);
            Walk(restored, Facing.Right);
            Assert.Equal(identity, restored.Follower!.Value.Member.Personality);

            var legacy = store.Load("older.json", session);
            Assert.True(legacy.Success, legacy.Reason);
            Assert.Null(legacy.Candidate!.FollowerPersonality);
        }
        finally
        {
            foreach (var file in directory.EnumerateFiles()) file.Delete();
            directory.Delete();
        }
    }

    private static void Walk(TraversalSession session, Facing direction)
    {
        int completed = session.Snapshot.CompletedSteps;
        for (int i = 0; i < 24 && session.Snapshot.CompletedSteps == completed; i++) session.Tick(direction);
        Assert.Equal(completed + 1, session.Snapshot.CompletedSteps);
    }

    private static void VerifyMovingFrameSequence(TraversalSession session, Facing direction, FollowerPose expected,
        bool running = false, Action? enteredMap = null, int? durationOverride = null)
    {
        var before = session.Snapshot;
        var stationary = session.Follower!.Value.Pose;
        var step = session.Tick(direction, running);
        for (int turn = 0; step.StepId == before.StepId && turn < TraversalSession.TurnTicks; turn++)
        {
            Assert.Contains(step.Phase, new[] { "Turning", "Idle" });
            Assert.Equal(stationary, session.Follower!.Value.Pose);
            step = session.Tick(direction, running);
        }
        int duration = durationOverride ?? (running ? TraversalSession.RunTicks : TraversalSession.WalkTicks);
        Assert.Equal(before.StepId + 1, step.StepId);
        Assert.Equal(duration, step.DurationTicks);
        enteredMap?.Invoke();
        for (int remaining = duration - 1; remaining > 0; remaining--)
        {
            Assert.Equal(remaining, step.RemainingTicks);
            Assert.Equal(expected, session.Follower!.Value.Pose);
            step = session.Tick(null);
        }
        Assert.Equal(before.CompletedSteps + 1, step.CompletedSteps);
        Assert.Equal(new FollowerPose(expected.To, expected.To, expected.Facing), session.Follower!.Value.Pose);
    }

    private static void Press(CampaignMenuSession menu, CampaignMenuCommand command) =>
        Assert.True(menu.Handle(menu.Snapshot.Revision, command));

    private static void Select(CampaignMenuSession menu, string label)
    {
        Assert.Contains(label, menu.Snapshot.Entries);
        while (menu.Snapshot.Entries[menu.Snapshot.Selection] != label) Press(menu, CampaignMenuCommand.Down);
        Press(menu, CampaignMenuCommand.Confirm);
    }

    private static TraversalSession Create(bool withMenus = false)
    {
        var random = new Sfc32Random(13);
        var party = new PartyState([
            CampaignBattleRules066.Create(SpeciesId.Mudkip, 5, ref random),
            CampaignBattleRules066.Create(SpeciesId.Torchic, 5, ref random)
        ]);
        party.SelectActive(0);
        var state = new ApplicationGameState(party, random.Capture(), inventory: InventoryState.CreateSourcePockets());
        var maps = new WorldMapCatalogue([Map("West", "East", Facing.Right), Map("East", "West", Facing.Left)]);
        return new(maps, "West", 1, 1, Facing.Right,
            diagnosticVariables: null, eventContent: withMenus ? new(new(1, [], [], new string('0', 64)), sceneServicesEnabled: true) : null,
            startup: new(0, ["FLAG_SYS_B_DASH"], "", []), gameState: state);
    }

    private static WorldMap Map(string id, string neighbor, Facing side)
    {
        var cells = Enumerable.Range(0, 12)
            .Select(i => new WorldCell(i % 4, i / 4, 0, 0, i < 4 ? (byte)1 : (byte)0, 3, 0, 0))
            .ToArray();
        return new(id, id, 4, 3, cells, [new(neighbor, side, 0)], [], [], [], "{}", "{}", "{}");
    }

    private static WorldMap Arena()
    {
        const int size = 5;
        var cells = Enumerable.Range(0, size * size)
            .Select(index => new WorldCell(index % size, index / size, 0, 0, 0, 3, 0, 0)).ToArray();
        return new("Arena", "Arena", size, size, cells, [], [], [], [], "{}", "{}", "{}");
    }

    private static WorldMap Portal(WorldMap map, int x, int y, int behavior, string destination) => map with
    {
        Connections = [],
        Cells = map.Cells.Select(cell => cell.X == x && cell.Y == y ? cell with { Behavior = behavior } : cell).ToArray(),
        Warps = [new(x, y, destination, 0, """{"elevation":3}""")],
        OriginalHeaderJson = """{"layout":"Layout"}""",
        OriginalLayoutJson = """{"id":"Layout","width":4,"height":3}"""
    };
}
