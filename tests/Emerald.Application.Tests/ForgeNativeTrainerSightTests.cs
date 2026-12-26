using Emerald.Battle;
using Emerald.Content;
using Emerald.Core;
using Emerald.Forge.Core;
using Emerald.World;
using Xunit;
using MapPosition = Emerald.World.MapPosition;

namespace Emerald.Application.Tests;

public sealed class ForgeNativeTrainerSightTests
{
    private const string Map = "MAP_FORGE_TRAINER_SIGHT";
    private const string DefeatFlag = "FLAG_FORGE_TRAINER_native-sight:lookout";

    [Fact]
    public void MatchCallSurvivesAFullRewardPocketAndDoesNotRepeatOnCollection()
    {
        const string registered = "FLAG_REGISTER_LOOKOUT";
        const string delivered = "FLAG_RECEIVED_REWARD";
        const ItemId reward = ItemId.ShockWaveTm;
        var source = CreateProject();
        var trainer = Assert.Single(source.Trainers!) with
        {
            MatchCall = new("Hilltop", ["How is your team?", "See you soon!"], registered)
        };
        var project = ForgeWorkspace.PutTrainer(source, trainer);
        var map = project.Maps[0];
        var actor = map.Actors[0];
        map.Actors[0] = actor with { TrainerSight = actor.TrainerSight! with { RunInteractionAfterVictory = true } };
        map.Events[0] = new("talk", [
            new IfFlagAction(delivered, false, [
                new GiveItemAction((ushort)reward, 1, [
                    new SetFlagAction(registered), new EndEventAction()
                ]),
                new SetFlagAction(delivered), new SetFlagAction(registered)
            ])
        ]) { Story = new([registered, delivered]) };
        var game = Start(NativeContentFiles.Parse<NativeProject>(NativeContentFiles.Encode(project)));
        var menu = game.Events!.Menus!;
        foreach (string flag in new[] { "FLAG_SYS_POKENAV_GET", "FLAG_HAS_MATCH_CALL", "FLAG_ENABLE_MR_STONE_POKENAV" })
            menu.SetPokenavFlag!(flag);
        Assert.Single(menu.MatchCallTrainers);
        OpenContacts();
        Assert.DoesNotContain("LOOKOUT", menu.Snapshot.Entries);
        CloseMenu();
        var bag = game.GameState.Inventory;
        ushort full = checked((ushort)bag.FreeSpaceForItem(reward));
        Assert.True(bag.TryAdd(reward, full));
        Wait(game, () => game.Events.TrainerBattles?.Phase == TrainerCampaignPhase.Intro, Facing.Up);
        FinishMessage(game);
        Win(game);
        FinishMessage(game);
        Wait(game, () => game.SaveBlockedReason is null);
        Assert.Contains(registered, game.WorldSnapshot.Flags);
        Assert.DoesNotContain(delivered, game.WorldSnapshot.Flags);
        Assert.Equal(full, bag.Count(reward));
        Assert.True(bag.TryRemove(reward, full));

        var restored = game.CreateGameSaveCandidate(GameSaveSerializer.Decode(GameSaveSerializer.Encode(game)));
        menu = restored.Events!.Menus!;
        OpenContacts();
        Assert.Single(menu.Snapshot.Entries, entry => entry == "LOOKOUT");
        Choose("LOOKOUT");
        Assert.Contains("Hilltop", menu.Snapshot.Details);
        Choose("CALL");
        Assert.Contains("How is your team?", menu.Snapshot.Details);
        long revision = menu.Snapshot.Revision;
        Press(CampaignMenuCommand.Confirm);
        Assert.False(menu.Handle(revision, CampaignMenuCommand.Confirm));
        Assert.Contains("See you soon!", menu.Snapshot.Details);
        Press(CampaignMenuCommand.Cancel);
        Assert.Equal("LOOKOUT", menu.Snapshot.Entries[menu.Snapshot.Selection]);
        CloseMenu();
        for (int i = 0; i < 2; i++)
        {
            restored.Tick(null);
            Assert.True(restored.Interact().Accepted);
            Wait(restored, () => restored.SaveBlockedReason is null);
            Assert.Contains(delivered, restored.WorldSnapshot.Flags);
            Assert.Equal(1, restored.GameState.Inventory.Count(reward));
        }
        OpenContacts();
        Assert.Single(menu.Snapshot.Entries, entry => entry == "LOOKOUT");
        CloseMenu();

        void OpenContacts()
        {
            menu.OpenField();
            Choose("POKéNAV");
            Choose("MATCH CALL");
        }

        void Choose(string label)
        {
            var entries = menu.Snapshot.Entries;
            Assert.Contains(label, entries);
            for (int i = 0; i < entries.Count && entries[menu.Snapshot.Selection] != label; i++)
                Press(CampaignMenuCommand.Down);
            Press(CampaignMenuCommand.Confirm);
        }

        void CloseMenu()
        {
            for (int i = 0; menu.IsOpen && i < 4; i++)
                Press(CampaignMenuCommand.Cancel);
            Assert.False(menu.IsOpen);
        }

        void Press(CampaignMenuCommand command) => Assert.True(menu.Handle(menu.Snapshot.Revision, command));
    }

    [Fact]
    public void MatchCallRejectsMissingLocationInvalidPagesAndNonStoryFlags()
    {
        var project = CreateProject();
        var trainer = Assert.Single(project.Trainers!) with { MatchCall = new("", ["One", ""], "local-flag") };
        var errors = NativeContentValidation.Validate(ForgeWorkspace.PutTrainer(project, trainer), ReadArt);
        Assert.Contains(errors, error => error.Code == "trainer-contact-location");
        Assert.Contains(errors, error => error.Code == "trainer-contact-pages");
        Assert.Contains(errors, error => error.Code == "trainer-contact-flag");
    }

    [Fact]
    public void SightUsesTheCampaignApproachAndPersistsOrdinaryBattleRewards()
    {
        var session = Start(CreateProject());
        var events = session.Events!;
        uint money = session.GameState.Wallet.Money;
        uint experience = session.Party.Active!.Pokemon.Experience;
        var random = session.GameState.RandomState;
        session.Tick(null);
        Assert.False(events.IsActive);
        Wait(session, () => events.IsActive, Facing.Up);
        Assert.Equal("SuspendedForMovement", events.Snapshot.Phase);
        Assert.True(events.Snapshot.InputLocked);
        Assert.NotNull(session.SaveBlockedReason);
        Assert.Equal(random, session.GameState.RandomState);
        Assert.Contains(events.Signals, signal => signal.Kind == "TrainerSight" && signal.Detail == "lookout:3");

        Wait(session, () => events.TrainerBattles?.Phase == TrainerCampaignPhase.Intro, Facing.Left);
        Assert.Equal(new MapPosition(Map, 4, 5), session.WorldSnapshot.Position);
        Assert.Equal(Facing.Up, session.WorldSnapshot.Facing);
        Assert.Contains(session.Actors, actor => actor is { LocalId: "lookout", X: 4, Y: 4, Facing: Facing.Down });
        Assert.Contains(events.MovementSignals, signal => signal.Command == "emote_exclamation_mark");
        Assert.Equal("The trail is a good place to practice.", events.Snapshot.Dialogue?.Text);
        FinishMessage(session);
        Win(session);
        Assert.True(session.Party.Active!.Pokemon.Experience > experience);
        Assert.Equal(money, session.GameState.Wallet.Money);
        Assert.Equal("That was a good battle.", events.Snapshot.Dialogue?.Text);
        FinishMessage(session);
        Wait(session, () => session.SaveBlockedReason is null);
        Assert.False(events.IsActive);
        Assert.Equal(money + 120, session.GameState.Wallet.Money);
        Assert.Contains(DefeatFlag, session.WorldSnapshot.Flags);
        Assert.Equal(1, events.Snapshot.ReleaseCount);

        var restored = session.CreateGameSaveCandidate(GameSaveSerializer.Decode(GameSaveSerializer.Encode(session)));
        Assert.Contains(DefeatFlag, restored.WorldSnapshot.Flags);
        Assert.Contains(restored.Actors, actor => actor is { LocalId: "lookout", X: 4, Y: 4 });
        var settled = restored.GameState.RandomState;
        restored.Tick(null);
        Assert.False(restored.Events!.IsActive);
        Assert.True(restored.Interact().Accepted);
        Assert.Equal("Enjoy the rest of the trail.", restored.Events.Snapshot.Dialogue?.Text);
        FinishMessage(restored);
        Assert.Equal(money + 120, restored.GameState.Wallet.Money);
        Assert.Equal(settled, restored.GameState.RandomState);
    }

    [Fact]
    public void TrainerCanRunItsInteractionAfterAnOrdinaryVictory()
    {
        var project = CreateProject();
        var actor = project.Maps[0].Actors[0];
        project.Maps[0].Actors[0] = actor with
        {
            TrainerSight = actor.TrainerSight! with { RunInteractionAfterVictory = true }
        };
        var session = Start(project);
        var events = session.Events!;
        Wait(session, () => events.TrainerBattles?.Phase == TrainerCampaignPhase.Intro, Facing.Up);
        FinishMessage(session);
        Win(session);
        Assert.Equal("That was a good battle.", events.Snapshot.Dialogue?.Text);
        FinishMessage(session);
        Wait(session, () => events.Snapshot.Dialogue?.Text == "Enjoy the rest of the trail.");
        Assert.Contains(DefeatFlag, session.WorldSnapshot.Flags);
        Assert.NotNull(session.SaveBlockedReason);
        FinishMessage(session);
        Wait(session, () => session.SaveBlockedReason is null);
        Assert.Equal(1, events.Snapshot.ReleaseCount);
    }

    [Fact]
    public void ReplacingAnImportedTrainerWithStoryBindingsKeepsItsBattleEntry()
    {
        var project = CreateProject();
        var map = project.Maps[0];
        const string sourceName = "FixtureRoute";
        const string script = "FixtureRoute_EventScript_Trainer";
        const string graphic = "OBJ_EVENT_GFX_YOUNGSTER";
        var actor = map.Actors[0] with { Event = script, Tile = null, CampaignGraphics = graphic };
        var entry = map.Events[0] with { Id = script, Story = new StoryBindings([]) };
        project.Maps[0] = map with { CampaignBase = sourceName, Actors = [actor], Events = [entry] };
        var cells = Enumerable.Range(0, map.Width * map.Height).Select(index =>
            new WorldCell(index % map.Width, index / map.Width, 0, 0, 0, 3, 0, 0)).ToArray();
        var original = new WorldObject(actor.Id, graphic, 4, 2, 3, "MOVEMENT_TYPE_FACE_DOWN", "0",
            """{"script":"FixtureRoute_EventScript_Trainer"}""");
        var registered = new WorldMap(Map, sourceName, map.Width, map.Height, cells, [], [original], [], [],
            """{"layout":"LAYOUT_FIXTURE_ROUTE"}""", """{"id":"LAYOUT_FIXTURE_ROUTE","width":9,"height":9}""", "{}");
        var catalogue = new EventContentCatalog(new(1, [], [], new string('b', 64)));
        var world = NativeWorldAdapter.Adapt(project, new string('a', 64), [registered], catalogue);
        var adapted = Assert.Single(world.Maps.Find(Map)!.Objects);
        Assert.NotEqual(script, adapted.AuthoredScript);
        Assert.Contains(world.Events.GetExecutable(adapted.AuthoredScript!).Operations,
            operation => operation.Code == EventOpCode.StartTrainerBattle);
    }

    [Fact]
    public void TrainerSightUsesAmbientFacingAndOnlyTheFieldResumesNearbyPatrols()
    {
        var project = CreateProject();
        var map = project.Maps[0];
        var lookout = map.Actors[0] with { Facing = NativeFacing.Right, Movement = new(NativeActorMovementKind.RotateClockwise) };
        var patrol = new NativeActor("patrol", new(6, 4), NativeFacing.Down, "ground", "talk")
        {
            Movement = new(NativeActorMovementKind.WalkSequenceDownRightUpLeft, 1, 1)
        };
        project.Maps[0] = map with { Actors = [lookout, patrol] };
        var session = Start(project);
        var events = session.Events!;

        Wait(session, () => session.WorldSnapshot.Position.Y == 5 && session.Snapshot.Phase == "Idle", Facing.Up);
        Assert.Contains(session.Actors, actor => actor is { LocalId: "lookout", Facing: Facing.Right });
        Assert.False(events.IsActive);
        Wait(session, () => events.IsActive);
        Assert.Contains(session.Actors, actor => actor is { LocalId: "lookout", Facing: Facing.Down });
        Assert.Contains(events.Signals, signal => signal.Kind == "TrainerSight" && signal.Detail == "lookout:3");

        ActorSnapshot Patrol() => session.Actors.Single(actor => actor.LocalId == "patrol");
        var paused = Patrol();
        Wait(session, () => events.TrainerBattles?.Phase == TrainerCampaignPhase.Intro);
        Assert.Equal(paused, Patrol());
        FinishMessage(session);
        for (int tick = 0; tick < 80; tick++) session.Tick(null);
        Assert.Equal(TrainerCampaignPhase.Active, events.TrainerBattles?.Phase);
        Assert.Equal(paused, Patrol());
        Win(session);
        FinishMessage(session);
        Wait(session, () => session.SaveBlockedReason is null);
        Wait(session, () => Patrol() != paused);
    }

    [Fact]
    public void NativeTrainerUsesBothLevelSixNincadaAndReturnsToTheField()
    {
        var project = CreateProject();
        project.Trainers![0] = project.Trainers[0] with
        {
            Party = [new((ushort)SpeciesId.Nincada, 6), new((ushort)SpeciesId.Nincada, 6)]
        };
        var session = Start(project);
        var events = session.Events!;
        var torchic = new PersistentPokemon(SpeciesId.Torchic, 12,
            ExperienceTables.For(GrowthRate.MediumSlow, 12), NatureId.Hardy, IndividualValues.Max, new(), 66);
        session.Party.SetSlot(0, PartyPokemon.Create(123, torchic,
            [new((int)MoveId.Growl, 40, 40), new((int)MoveId.Ember, 25, 25)]));
        session.Party.SelectActive(0);

        Wait(session, () => events.TrainerBattles?.Phase == TrainerCampaignPhase.Intro, Facing.Up);
        FinishMessage(session);
        var battle = Assert.IsType<TrainerBattleSession>(events.TrainerBattles?.ActiveSession);
        Assert.Equal(2, battle.TrainerParty.Count);
        Assert.All(battle.TrainerParty.Slots.OfType<PartyPokemon>(), member =>
        {
            Assert.Equal(SpeciesId.Nincada, member.Pokemon.Species);
            Assert.Equal(6, member.Pokemon.Level);
            Assert.Equal(SourceSpeciesAbilityRules.CompoundEyes, member.Pokemon.AbilityId);
            Assert.Equal(new[] { MoveId.SandAttack, MoveId.Scratch, MoveId.Harden },
                member.Moves.Select(move => (MoveId)move.MoveId));
        });
        var position = session.WorldSnapshot.Position;
        var firstTurn = events.SubmitTrainerMove(events.Snapshot.ExecutionId!, MoveId.Growl);
        Assert.True(firstTurn?.Opponent.Executed);
        for (int turn = 0; turn < 12 && events.TrainerBattles!.Phase == TrainerCampaignPhase.Active; turn++)
            Assert.NotNull(events.SubmitTrainerMove(events.Snapshot.ExecutionId!, MoveId.Ember));

        Assert.Equal(TrainerCampaignPhase.DefeatText, events.TrainerBattles!.Phase);
        Assert.Equal(new[] { 0, 1 }, battle.SentOutTrainerSlots);
        Assert.Equal(2, battle.ExperienceAwardedByTrainerSlot.Count);
        Assert.Equal(2, session.Party.Active!.Pokemon.EVs.Defense);
        FinishMessage(session);
        Wait(session, () => session.SaveBlockedReason is null);
        Assert.Equal(position, session.WorldSnapshot.Position);
        Assert.Contains(DefeatFlag, session.WorldSnapshot.Flags);
        Wait(session, () => session.WorldSnapshot.Position.X == position.X + 1, Facing.Right);
    }

    [Theory]
    [InlineData("facing")]
    [InlineData("diagonal")]
    [InlineData("elevation")]
    [InlineData("terrain")]
    [InlineData("actor")]
    [InlineData("hidden")]
    public void SightDoesNotInterruptFieldInputWhenTheTrainerCannotReach(string obstruction)
    {
        var project = CreateProject();
        var map = project.Maps[0];
        switch (obstruction)
        {
            case "facing":
                map.Actors[0] = map.Actors[0] with { Facing = NativeFacing.Up };
                break;
            case "diagonal":
                project.Maps[0] = map with { Spawn = new(3, 6) };
                break;
            case "elevation":
                byte[] elevations = Enumerable.Repeat((byte)3, map.Width * map.Height).ToArray();
                elevations[map.Index(new(4, 4))] = 2;
                project.Maps[0] = map with { Elevations = elevations };
                break;
            case "terrain":
                map.Terrain[map.Index(new(4, 4))] = NativeTerrain.Blocked;
                break;
            case "actor":
                project.Maps[0] = map with { Actors = [.. map.Actors, new("observer", new(4, 4), NativeFacing.Right, "ground", "talk")] };
                break;
            case "hidden":
                map.Actors[0] = map.Actors[0] with { VisibleWhen = new("trainer-shows") };
                break;
        }
        var session = Start(project);
        var random = session.GameState.RandomState;
        Wait(session, () => session.WorldSnapshot.Position.Y == 5 && session.Snapshot.Phase == "Idle", Facing.Up);
        session.Tick(null);
        Assert.False(session.Events!.IsActive);
        Assert.Empty(session.Events.MovementSignals);
        Assert.Equal(random, session.GameState.RandomState);
    }

    [Fact]
    public void AbortingAnApproachRestoresTheActorAndAllowsLeavingItsSight()
    {
        var session = Start(CreateProject());
        var events = session.Events!;
        Wait(session, () => events.TrainerBattles?.Phase == TrainerCampaignPhase.Intro, Facing.Up);
        uint money = session.GameState.Wallet.Money;
        Assert.True(events.DiagnosticAbort(events.Snapshot.ExecutionId!).Accepted);
        Assert.Contains(session.Actors, actor => actor is { LocalId: "lookout", X: 4, Y: 2 });
        Assert.Equal(money, session.GameState.Wallet.Money);
        Assert.DoesNotContain(DefeatFlag, session.WorldSnapshot.Flags);
        session.Tick(null);
        Wait(session, () => session.WorldSnapshot.Position.X == 3 && session.Snapshot.Phase == "Idle", Facing.Left);
        Assert.False(events.IsActive);
        Wait(session, () => events.IsActive, Facing.Right);
        Assert.Equal("SuspendedForMovement", events.Snapshot.Phase);
    }

    [Fact]
    public void LosingASightBattleUsesCampaignWhiteoutWithoutDefeatingTheTrainer()
    {
        var project = CreateProject();
        var trainer = project.Trainers![0];
        trainer.Party[0] = trainer.Party[0] with { Level = 22 };
        var session = Start(project);
        var saved = GameSaveSerializer.Decode(GameSaveSerializer.Encode(session));
        var campaign = saved.Campaign!;
        var timeline = campaign.Timeline!;
        session = session.CreateGameSaveCandidate(saved with
        {
            Campaign = campaign with
            {
                Timeline = timeline with { Scene = timeline.Scene with { Respawn = "HEAL_LOCATION_OLDALE_TOWN" } }
            }
        });
        for (int slot = 1; slot < PartyState.MaxPartySize; slot++) session.Party.SetSlot(slot, null);
        session.Party.UpdateSlot(0, member => member with
        {
            CurrentHp = 1,
            Moves = [new((int)MoveId.Growl, 40, 40)]
        });

        var events = session.Events!;
        uint money = session.GameState.Wallet.Money;
        Wait(session, () => events.TrainerBattles?.Phase == TrainerCampaignPhase.Intro, Facing.Up);
        FinishMessage(session);
        Assert.NotNull(events.SubmitTrainerMove(events.Snapshot.ExecutionId!, MoveId.Growl));
        Assert.Equal(TrainerCampaignPhase.Lost, events.TrainerBattles!.Phase);
        for (int tick = 0; tick < 1200 && session.SaveBlockedReason is not null; tick++)
        {
            if (events.Snapshot.Dialogue is { } page)
                events.Confirm(page.ExecutionId, page.Revision);
            session.Tick(null);
        }
        var recovery = Assert.IsType<WhiteoutSnapshot>(session.Whiteout);
        Assert.Equal("Completed", recovery.Phase);
        Assert.Null(session.SaveBlockedReason);
        Assert.Equal("MAP_OLDALE_TOWN_POKEMON_CENTER_1F", session.WorldSnapshot.Position.Map);
        Assert.DoesNotContain(DefeatFlag, session.WorldSnapshot.Flags);
        Assert.Equal(money - recovery.MoneyLost, session.GameState.Wallet.Money);
    }

    [Fact]
    public void TalkingFromTheSideSupportsTheSameTrainerWithNoIntro()
    {
        var project = CreateProject();
        var map = project.Maps[0];
        project.Maps[0] = map with { Spawn = new(3, 2) };
        map.Actors[0] = map.Actors[0] with { TrainerSight = map.Actors[0].TrainerSight! with { Intro = null } };
        var session = Start(project);
        Wait(session, () => session.WorldSnapshot.Facing == Facing.Right && session.Snapshot.Phase == "Idle", Facing.Right);
        Assert.True(session.Interact().Accepted);
        Assert.Equal(TrainerCampaignPhase.Active, session.Events!.TrainerBattles!.Phase);
        Assert.Contains(session.Actors, actor => actor is { LocalId: "lookout", X: 4, Y: 2, Facing: Facing.Left });
        Win(session);
        FinishMessage(session);
        Wait(session, () => session.SaveBlockedReason is null);
        Assert.Contains(DefeatFlag, session.WorldSnapshot.Flags);
    }

    [Theory]
    [InlineData(0, "lookout", "Fine.", "trainer-sight-range")]
    [InlineData(9, "lookout", "Fine.", "trainer-sight-range")]
    [InlineData(3, "missing", "Fine.", "unknown-trainer")]
    [InlineData(3, "lookout", "", "trainer-dialogue")]
    public void InvalidTrainerSightIsRejectedAtBuildTime(byte range, string trainer, string defeat, string code)
    {
        var project = CreateProject();
        var actors = project.Maps[0].Actors;
        actors[0] = actors[0] with { TrainerSight = new(trainer, range, defeat) };
        Assert.Contains(NativeContentValidation.Validate(project, ReadArt), issue =>
            issue.Code == code && issue.Location.Contains("/trainerSight", StringComparison.Ordinal));
    }

    [Fact]
    public void BadgeEndsChallengesWithoutCreditingAnUnfoughtTrainer()
    {
        var project = CreateProject();
        var actor = project.Maps[0].Actors[0];
        project.Maps[0].Actors[0] = actor with { TrainerSight = actor.TrainerSight! with { StopAfterBadge = 2 } };
        var content = NativeWorldAdapter.Adapt(project, new string('a', 64));
        var session = new TraversalSession(content.Maps, Map, 4, 5, Facing.Up,
            startup: new(0, ["FLAG_BADGE02_GET"], "test", []), eventContent: content.Events,
            gameState: ApplicationGameState.Empty(1));
        Wait(session, () => session.Snapshot.Y == 3 && session.Snapshot.Phase == "Idle", Facing.Up);
        session.Tick(null);
        Assert.True(session.Interact().Accepted);
        Wait(session, () => session.Events!.Snapshot.Dialogue != null);
        FinishMessage(session);
        Wait(session, () => !session.Events!.IsActive);
        Assert.DoesNotContain(session.WorldSnapshot.Flags, f => f.StartsWith("FLAG_FORGE_TRAINER_"));
        Assert.DoesNotContain(session.Events!.Signals, signal => signal.Kind == "TrainerSight");
    }

    private static NativeProject CreateProject()
    {
        const int size = 9;
        var project = new NativeProject(1, "native-sight", "Trainer sight",
            [new("test", "test.png", "Original synthetic tile", [new("ground", 0, 0)])],
            [new(Map, "Trainer sight", size, size, "test", new(4, 6),
                Enumerable.Repeat(NativeTerrain.Walk, size * size).ToArray(),
                [new("ground", false, Enumerable.Repeat<string?>("ground", size * size).ToArray())])
            {
                Actors = [new("lookout", new(4, 2), NativeFacing.Down, "ground", "talk")
                {
                    TrainerSight = new("lookout", 3, "That was a good battle.", "The trail is a good place to practice.")
                }],
                Events = [new("talk", [new SayAction("Enjoy the rest of the trail.")])]
            }])
        {
            Trainers = [new("lookout", "Lookout", "Ranger", [new((ushort)SpeciesId.Poochyena, 3, [(ushort)MoveId.Tackle])], 120)]
        };
        return NativeContentFiles.Parse<NativeProject>(NativeContentFiles.Encode(project));
    }

    private static byte[] ReadArt(string _) => ForgePng.Write(new(16, 16, Enumerable.Repeat((byte)255, 16 * 16 * 4).ToArray()));

    private static TraversalSession Start(NativeProject project)
    {
        Assert.Empty(NativeContentValidation.Validate(project, ReadArt));
        var resources = LegalNewGameTests.Content();
        var content = NativeWorldAdapter.Adapt(project, new string('a', 64), resources.Maps.Maps, resources.Events);
        var session = NewGameSessionFactory.Create(content.Maps, content.Events, new("HOENN", PlayerAvatar.Brendan),
            resources.Reset, resources.Scripts, resources.Doors, _ => new(true, "Test map"),
            new(TextSpeed.Instant), 1, new WorldClock(() => 0));
        var spawn = project.Maps[0].Spawn;
        session.PrepareForgeCampaign(new(Map, (ushort)spawn.X, (ushort)spawn.Y), _ => false);
        return session;
    }

    private static void Win(TraversalSession session)
    {
        var events = session.Events!;
        for (int attempt = 0; attempt < 10 && events.TrainerBattles!.Phase == TrainerCampaignPhase.Active; attempt++)
            Assert.True(events.SubmitTrainerMove(events.Snapshot.ExecutionId!, MoveId.QuickAttack)?.Player.Executed, events.Snapshot.LastResult);
        Assert.Equal(TrainerCampaignPhase.DefeatText, events.TrainerBattles!.Phase);
    }

    private static void FinishMessage(TraversalSession session)
    {
        var events = session.Events!;
        var dialogue = Assert.IsType<DialogueSnapshot>(events.Snapshot.Dialogue);
        for (int attempt = 0; attempt < 8 && events.Snapshot.Dialogue?.MessageId == dialogue.MessageId; attempt++)
        {
            var page = events.Snapshot.Dialogue!;
            Assert.True(events.Confirm(page.ExecutionId, page.Revision).Accepted, events.Snapshot.LastResult);
            session.Tick(null);
        }
        Assert.NotEqual(dialogue.MessageId, events.Snapshot.Dialogue?.MessageId);
    }

    private static void Wait(TraversalSession session, Func<bool> reached, Facing? direction = null)
    {
        for (int tick = 0; tick < 240 && !reached(); tick++) session.Tick(direction);
        Assert.True(reached(), session.Events!.Snapshot.LastResult);
    }
}
