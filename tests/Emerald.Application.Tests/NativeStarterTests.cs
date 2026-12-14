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
    public void LinkedBagKeepsOriginalPreparationAndExitAtTheSameAddresses()
    {
        var original = ForgeWorkspace.Open(Path.Combine(NorthRoutesFolder, "project.json"));
        var history = LegalNewGameTests.Content();
        var linked = NativeWorldAdapter.Adapt(original.Project, original.Fingerprint, history.Maps.Maps, history.Events);
        var fallback = history.Events.PrepareScript(ChooseStarterAction.EventId);
        var compiled = linked.Events.PrepareScript(ChooseStarterAction.EventId);
        Assert.Equal(fallback.Operations, compiled.Operations);
        int slot = Array.FindIndex(compiled.Operations.ToArray(), op =>
            op is { Code: EventOpCode.Special, Argument: "ChooseStarter" });
        Assert.True(slot > 0);
        Assert.EndsWith($"/{ChooseStarterAction.EventId}/0", compiled.ActionSource(slot));
        Assert.All(Enumerable.Range(0, slot).Select(compiled.ActionSource), path => Assert.EndsWith("/scene", path));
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
