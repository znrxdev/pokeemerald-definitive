using System.Text.Json;
using Emerald.Battle;
using Emerald.Core;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class SurfField002Tests
{
    private static TraversalSession AtShore(PlayerAvatar avatar, bool badge, bool learned,
        string map = "MAP_ROUTE102", ushort x = 39, ushort y = 2, uint seed = 1)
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
        while (session.SurfOwnsInput002)
        {
            string phase = session.SurfEffect002!.Phase;
            durations[phase] = durations.GetValueOrDefault(phase) + 1;
            Assert.True(durations.Values.Sum() < 200);
            Assert.False(session.TryCommand(Facing.Left));
            Assert.NotNull(session.SaveBlockedReason);
            session.Tick(null);
        }
        Assert.Equal(new[]{24,2,20,10,30,11,7,2,32}, durations.Values);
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
        for (int i = 0; i < 138; i++) session.Tick(null);
        Assert.True(session.IsSurfing002);
        Assert.Equal((22, 8), (session.Snapshot.X, session.Snapshot.Y));
        Assert.True(session.TryCommand(Facing.Right, runHeld: true));
        Assert.Equal(8, session.Snapshot.RemainingTicks);
        Assert.False(session.IsRunningStep002);
    }

    [Fact]
    public void PendingWaterBattlesLeaveRngAndPartyIntactAcrossCompletedSurfSteps()
    {
        var session = AtShore(PlayerAvatar.Brendan, true, true, "MAP_ROUTE103", 21, 8, seed: 2);
        var before = session.GameState.RandomState;
        var member = session.Party.Active;
        AnswerShore(session, true);
        for (int i = 0; i < 138; i++) session.Tick(null);
        for (int i = 0; i < 96; i++)
        {
            Facing direction = i % 2 == 0 ? Facing.Right : Facing.Left;
            for (int tick = 0; tick < 16 && session.Snapshot.RemainingTicks != 0; tick++) session.Tick(null);
            int expectedX = direction == Facing.Right ? 23 : 22;
            for (int tick = 0; tick < 16 && (session.Snapshot.X != expectedX || session.Snapshot.RemainingTicks != 0); tick++)
                session.Tick(direction);
            Assert.Equal((expectedX, 8), (session.Snapshot.X, session.Snapshot.Y));
        }
        Assert.True(session.IsSurfing002);
        Assert.True(session.Snapshot.CompletedSteps >= 97);
        Assert.Empty(session.WildObservations);
        Assert.Equal(before, session.GameState.RandomState);
        Assert.Same(member, session.Party.Active);
    }
}
