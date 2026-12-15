using Emerald.Application;
using Emerald.Content;
using Emerald.Core;
using Emerald.Forge.Core;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class NativeStarterTests
{
    private static string NorthRoutesFolder
    {
        get
        {
            var checkout = new DirectoryInfo(AppContext.BaseDirectory);
            while (checkout is not null)
            {
                string folder = Path.Combine(checkout.FullName, "content/authored/maps/NorthRoutes");
                if (File.Exists(Path.Combine(folder, "project.json"))) return folder;
                checkout = checkout.Parent;
            }
            throw new DirectoryNotFoundException("NorthRoutes campaign checkout is missing.");
        }
    }

    [Theory]
    [InlineData(0, SpeciesId.Treecko)]
    [InlineData(1, SpeciesId.Torchic)]
    [InlineData(2, SpeciesId.Mudkip)]
    public void NormalOpeningAcquiresExactlyOnePartnerThroughTheNativeEncounter(int index, SpeciesId species)
    {
        var original = ForgeWorkspace.Open(Path.Combine(NorthRoutesFolder, "project.json"));
        var source = LegalNewGameTests.Content();
        var world = NativeWorldAdapter.Adapt(original.Project, original.Fingerprint, source.Maps.Maps, source.Events, scopeProgressToPackage: true);
        var game = NewGameSessionFactory.Create(world.Maps, world.Events, new("HOENN", PlayerAvatar.May),
            source.Reset, source.Scripts, source.Doors, _ => new(true, "Test campaign resources"),
            new(TextSpeed.Instant), 1, new WorldClock(() => 0));
        var events = game.Events!;
        var replay = new StoryReplay066(PlayerAvatar.May, rescue: true, battle: true, starter: index, nickname: index == 0);
        int refusals = 0;
        uint? pid = null;
        uint? experience = null;
        bool inspectedPicker = false;
        for (int tick = 0; tick < 8000 && !replay.Complete(game); tick++)
        {
            var d = replay.Decide(game);
            if (d.SourceAnswer is { } answer && events.Choice is { } c)
            {
                if (index == 0 && !c.Prompt.Contains("nickname", StringComparison.OrdinalIgnoreCase) &&
                    game.WorldSnapshot.Vars.GetValueOrDefault("VAR_BIRCH_LAB_STATE") == 2 && refusals < 2)
                {
                    answer = false;
                    refusals++;
                }
                events.SelectChoice(c.ExecutionId, c.Revision, answer);
            }
            else if (d.CancelNickname && events.Nickname is { } n)
                events.SubmitNickname(n.ExecutionId, "HOJA");
            else if (d.BattleCommand is { } command)
            {
                if (events.PokemonSelection is { } picker)
                {
                    Assert.Null(events.StarterBattle?.Snapshot);
                    Assert.Equal(0, game.Party.Count);
                    Assert.False(picker.CanCancel);
                    if (!inspectedPicker)
                    {
                        Assert.Equal(1, picker.Selection);
                        Assert.True(events.SubmitPokemonSelection(picker.ExecutionId, picker.Revision, CampaignBattleCommand.Cancel).Accepted);
                        Assert.NotNull(events.PokemonSelection);
                        inspectedPicker = true;
                        continue;
                    }
                    Assert.True(events.SubmitPokemonSelection(picker.ExecutionId, picker.Revision, command).Accepted);
                }
                else if (game.WildMenu?.Snapshot is { } view)
                {
                    Assert.Null(events.StarterBattle?.Snapshot);
                    Assert.Equal(index, game.WorldSnapshot.Vars["VAR_STARTER_MON"]);
                    Assert.Equal(species, game.Party.Active!.Pokemon.Species);
                    Assert.Equal(1, game.Party.Count);
                    pid ??= game.Party.Active.Personality;
                    experience = game.Party.Active.Pokemon.Experience;
                    Assert.True(game.SubmitWildCommand(view.ExecutionId, view.Revision, command));
                }
                else Assert.Fail("Unexpected encounter owner");
            }
            else if (d.Confirm && events.Clock.Snapshot is not null) events.Clock.Confirm();
            else if (d.Confirm || d.Interact) EventProductCommands.Activate(game);
            game.Tick(d.Direction);
            Assert.False(events.Snapshot.LastResult.StartsWith("EventFailed"), events.Snapshot.LastResult);
        }
        Assert.True(replay.Complete(game), System.Text.Json.JsonSerializer.Serialize(new { events.Snapshot, events.SceneDarkness,
            pid, game.WildOwnsInput, game.WildRequiresNeutralInput, game.WildFailure, game.Party.Count, last = events.Signals.TakeLast(3) }));
        Assert.True(inspectedPicker);
        if (index == 0)
        {
            Assert.Equal(2, refusals);
            Assert.Equal("HOJA", game.Party.Active!.Nickname);
        }
        Assert.NotNull(pid);
        Assert.Equal(pid, game.Party.Active!.Personality);
        Assert.Equal(experience, game.Party.Active.Pokemon.Experience);
        Assert.Equal(game.GameState.PlayerIdentity!.OriginalTrainerId, game.Party.Active.OriginalTrainerId);
        Assert.Equal(index, game.WorldSnapshot.Vars["VAR_STARTER_MON"]);
        Assert.Equal(unchecked((int)pid.Value), game.WorldSnapshot.Vars["forge:pokemon:campaign-route101:first-partner"]);
        Assert.Equal(1, game.Party.Count);
    }

    private static NativeProject StarterOnlyProject()
    {
        var original = ForgeWorkspace.Open(Path.Combine(NorthRoutesFolder, "project.json")).Project;
        return original with
        {
            Maps = original.Maps.Select(map => map.Id == ChooseStarterAction.MapId
                ? map with
                {
                    Events = map.Events.Select(entry => entry.Id == ChooseStarterAction.EventId
                        ? new NativeEvent(entry.Id, [new ChooseStarterAction(), new SetFlagAction("selection-returned")])
                        {
                            Story = new([])
                        } : entry).ToArray()
                } : map).ToArray()
        };
    }

    private static NativeTraversalContent Prepare()
    {
        var original = StarterOnlyProject();
        var roundTrip = NativeContentFiles.Parse<NativeProject>(NativeContentFiles.Encode(original));
        Assert.Empty(NativeContentValidation.Validate(roundTrip, image => NativeContentFiles.ReadImage(NorthRoutesFolder, image)));
        var history = LegalNewGameTests.Content();
        var native = NativeWorldAdapter.Adapt(roundTrip, new string('a', 64), history.Maps.Maps, history.Events);
        var program = native.Events.PrepareScript(ChooseStarterAction.EventId);
        Assert.Contains(program.Operations, op => op is { Code: EventOpCode.Special, Argument: "ChooseStarter" });
        return native;
    }

    [Theory]
    [InlineData(PlayerAvatar.Brendan, 0)]
    [InlineData(PlayerAvatar.Brendan, 1)]
    [InlineData(PlayerAvatar.Brendan, 2)]
    [InlineData(PlayerAvatar.May, 0)]
    [InlineData(PlayerAvatar.May, 1)]
    [InlineData(PlayerAvatar.May, 2)]
    public void NativeActionDrivesOriginalSelectorAndBattleToCompletion(PlayerAvatar avatar, int option)
    {
        var content = Prepare();
        var position = new WorldState(ChooseStarterAction.MapId, 6, 13, Facing.Left, content.Maps);
        position.MarkFreshNewGame();
        position.SetPlayerIdentity("HOENN", (int)avatar);
        position.SetVar("VAR_ROUTE101_STATE", 2);
        position.SetFlag("FLAG_SYS_POKEMON_GET");
        position.SetFlag("FLAG_RESCUED_BIRCH");
        var game = ApplicationGameState.Empty(1);
        game.BeginNewGamePlayerIdentity(1);
        var identity = game.CompleteNewGamePlayerIdentity();
        var session = new WorldEventSession(position, new NativeObjectRegistry(), content.Events, game);
        var beforeSelection = game.RandomState;
        Assert.True(session.RunMapCallback(position.CurrentMap, ChooseStarterAction.EventId).Accepted);

        void Submit(CampaignBattleCommand command)
        {
            var menu = Assert.IsType<CampaignBattleSnapshot>(session.StarterBattle?.Snapshot);
            Assert.True(session.SubmitStarterCommand(menu.ExecutionId, menu.Revision, command));
        }

        Submit(CampaignBattleCommand.Confirm);
        Submit(CampaignBattleCommand.Cancel);
        Assert.Equal("SelectingStarter", session.StarterBattle!.Snapshot?.Phase);
        Assert.Equal(0, game.Party.Count);
        Assert.Equal(beforeSelection, game.RandomState);
        Assert.False(position.HasFlag(NativeWorldAdapter.FlagKey("selection-returned")));
        if (option != 1) Submit(option == 0 ? CampaignBattleCommand.Left : CampaignBattleCommand.Right);
        Submit(CampaignBattleCommand.Confirm);
        Submit(CampaignBattleCommand.Confirm);
        Assert.Equal(1, game.Party.Count);
        var member = Assert.IsType<PartyPokemon>(game.Party.Active);
        Assert.Equal(new[] { SpeciesId.Treecko, SpeciesId.Torchic, SpeciesId.Mudkip }[option], member.Pokemon.Species);
        Assert.Equal(identity.OriginalTrainerId, member.OriginalTrainerId);
        Assert.Equal(option, position.GetVar("VAR_STARTER_MON"));
        Assert.Equal(option, position.GetVar("VAR_RESULT"));

        for (int act = 0; act < 100 && session.IsActive; act++) Submit(CampaignBattleCommand.Confirm);
        Assert.False(session.IsActive);
        Assert.False(session.Snapshot.InputLocked);
        Assert.Contains(session.StarterBattle.LastOutcome, new[] { "Won", "OpponentFled", "Lost" });
        Assert.True(position.HasFlag(NativeWorldAdapter.FlagKey("selection-returned")));

        var afterBattle = game.RandomState;
        Assert.False(session.RunMapCallback(position.CurrentMap, ChooseStarterAction.EventId).Accepted);
        Assert.Equal(afterBattle, game.RandomState);
        Assert.Equal(1, game.Party.Count);
    }

    [Fact]
    public void NativeBagOwnsSelectionAcquisitionEncounterAndLabExit()
    {
        var original = ForgeWorkspace.Open(Path.Combine(NorthRoutesFolder, "project.json"));
        var history = LegalNewGameTests.Content();
        var stories = original.Project.Maps.SelectMany(map => map.Events)
            .Where(entry => entry.Story is not null).Select(entry => entry.Id).ToHashSet();
        foreach (var map in original.Project.Maps.Where(m => m.OnTransition is not null))
            stories.Add(map.CampaignBase + "_OnTransition");
        Assert.Contains(ChooseStarterAction.EventId, stories);
        string root = Path.GetFullPath(Path.Combine(NorthRoutesFolder, "../../../.."));
        var filtered = HistoricalCampaign.Load(
            file => File.ReadAllBytes(Path.Combine(root, "src/Emerald.Godot/Events", file)), stories);
        Assert.DoesNotContain(filtered.Merged.Events, entry => entry.Id == ChooseStarterAction.EventId);
        Assert.DoesNotContain(filtered.Bundles.SelectMany(bundle => bundle.Events), entry => entry.Id == ChooseStarterAction.EventId);
        var linked = NativeWorldAdapter.Adapt(original.Project, original.Fingerprint, history.Maps.Maps, filtered.CreateCatalog());
        var lab = stories.Where(id => id.StartsWith("LittlerootTown_ProfessorBirchsLab_")).ToArray();
        Assert.Equal(4, lab.Length);
        foreach (string id in lab)
        {
            Assert.DoesNotContain(filtered.Merged.Events, entry => entry.Id == id);
            Assert.DoesNotContain(filtered.Bundles.SelectMany(bundle => bundle.Events), entry => entry.Id == id);
            Assert.StartsWith("forge://", linked.Events.PrepareScript(id).SourcePath);
        }
        var relocated = NativeWorldAdapter.Adapt(original.Project with { Id = "other-project" },
            original.Fingerprint, history.Maps.Maps, filtered.CreateCatalog());
        var acknowledgment = relocated.Events.PrepareScript("LittlerootTown_ProfessorBirchsLab_EventScript_GiveStarterEvent");
        const string key = "forge:pokemon:campaign-route101:first-partner";
        Assert.Contains(acknowledgment.Operations, op => op.SpeciesBinding?.Receipt == key);
        Assert.Contains(acknowledgment.Operations, op => op.Code == EventOpCode.AuthoredNicknamePokemon && op.Argument == key);
        Assert.DoesNotContain(acknowledgment.Operations, op => op.Code == EventOpCode.AuthoredGivePokemon);
        var compiled = linked.Events.PrepareScript(ChooseStarterAction.EventId);
        Assert.StartsWith("forge://", compiled.SourcePath);
        Assert.DoesNotContain(compiled.Operations, op => op.Argument == "ChooseStarter");
        var selection = Assert.Single(compiled.Operations, op => op.Code == EventOpCode.AuthoredChoosePokemon);
        Assert.Null(selection.PokemonMenu!.CancelTarget);
        Assert.Equal(1, selection.PokemonMenu.InitialSelection);
        Assert.Equal(3, compiled.Operations.Count(op => op.Code == EventOpCode.AuthoredGivePokemon));
        var battle = Assert.Single(compiled.Operations, op => op.Code == EventOpCode.AuthoredWildBattle);
        Assert.True(battle.WildBattle!.Request is { AllowEscape: false, AllowCapture: false, AllowBag: false,
            AllowPartySwitch: false, FleeOnLowPlayerHp: true, FirstBattle: true, ContinueOnLoss: true });
        Assert.Contains(compiled.Operations, op => op.Code == EventOpCode.WarpToPosition);
    }

    [Fact]
    public void RejectsStarterSelectionOutsideCampaignBagEvenInNestedBranches()
    {
        var original = StarterOnlyProject();
        var routes = original.Maps.Select(map => map.Id == ChooseStarterAction.MapId ? map : map with
        {
            Events = map.Events.Select(entry => entry.Id == "Route103_EventScript_Rival" ? entry with
            {
                Actions = [new IfAction(new FlagCondition("flag"), [new ChooseStarterAction()])]
            } : entry).ToArray()
        }).ToArray();
        var diagnostics = NativeContentValidation.Validate(original with { Maps = routes },
            image => NativeContentFiles.ReadImage(NorthRoutesFolder, image));
        var failure = Assert.Single(diagnostics);
        Assert.Equal("starter-rescue-context", failure.Code);
    }
}
