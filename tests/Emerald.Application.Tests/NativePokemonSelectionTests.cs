using Emerald.Battle;
using Emerald.Content;
using Emerald.Core;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class NativePokemonSelectionTests
{
    private const ushort Seedot = (ushort)SpeciesId.Seedot;
    private const ushort Lotad = (ushort)SpeciesId.Lotad;
    private static string Fixture => Path.Combine(AppContext.BaseDirectory, "ForgeCampaign");

    [Fact]
    public void SelectionRunsOnlyItsBranchAndDoesNotAcquireOrStartAnEncounter()
    {
        var session = Enter(new ChoosePokemonAction(
        [
            new("woodland", Seedot, 8, [new SetFlagAction("woodland")]),
            new("pond", Lotad, 17, [new SetFlagAction("pond")])
        ]));
        var events = session.Events!;
        var random = session.GameState.RandomState;
        var party = session.Party.Snapshot();
        var world = session.WorldSnapshot;
        var first = Assert.IsType<EventPokemonSelectionView>(events.PokemonSelection);
        Assert.True(events.Snapshot.InputLocked);
        Assert.NotNull(session.SaveBlockedReason);

        Assert.True(events.SubmitPokemonSelection(first.ExecutionId, first.Revision, CampaignBattleCommand.Right).Accepted);
        var next = Assert.IsType<EventPokemonSelectionView>(events.PokemonSelection);
        Assert.Equal(new EventPokemonCandidate("pond", Lotad, 17), next.Candidate);
        Assert.False(events.SubmitPokemonSelection(first.ExecutionId, first.Revision, CampaignBattleCommand.Confirm).Accepted);
        Submit(events, CampaignBattleCommand.Confirm);
        Assert.True(events.PokemonSelection!.Confirming);
        Submit(events, CampaignBattleCommand.Confirm);

        Assert.False(events.IsActive);
        Assert.False(events.Snapshot.InputLocked);
        Assert.Null(events.PokemonSelection);
        Assert.Contains(NativeWorldAdapter.FlagKey("pond"), session.WorldSnapshot.Flags);
        Assert.DoesNotContain(NativeWorldAdapter.FlagKey("woodland"), session.WorldSnapshot.Flags);
        Assert.Equal(world.Position, session.WorldSnapshot.Position);
        Assert.Equal(world.Vars, session.WorldSnapshot.Vars);
        Assert.Equal(party.Slots, session.Party.Snapshot().Slots);
        Assert.Equal(random, session.GameState.RandomState);
        Assert.Null(events.StarterBattle?.Snapshot);
        Assert.Null(session.WildMenu);

        session.Tick(null);
        long steps = session.Snapshot.CompletedSteps;
        for (int tick = 0; tick < 60 && session.Snapshot.CompletedSteps == steps; tick++)
            session.Tick(Facing.Down);
        Assert.Equal(steps + 1, session.Snapshot.CompletedSteps);
    }

    [Fact]
    public void CandidateBranchCanGrantBattleAndNameTheSamePartyMember()
    {
        const string receipt = "trail-partner";
        const ushort species = (ushort)SpeciesId.Zigzagoon;
        var game = Enter(new ChoosePokemonAction(
            [new("trail", species, 5,
            [
                new GivePokemonAction(species, 5, receipt),
                new WildBattleAction((ushort)SpeciesId.Magikarp, 1,
                    OnEscape: [new NicknamePokemonAction(receipt)])
            ])]));
        var events = game.Events!;
        string owner = events.Snapshot.ExecutionId!;
        Submit(events, CampaignBattleCommand.Confirm);
        Submit(events, CampaignBattleCommand.Confirm);
        Assert.Equal(owner, events.Snapshot.ExecutionId);
        var partner = Assert.IsType<PartyPokemon>(game.Party.Active);
        Assert.Equal(SpeciesId.Zigzagoon, partner.Pokemon.Species);
        Assert.NotNull(game.WildBattle);

        Wild(CampaignBattleCommand.Down);
        Wild(CampaignBattleCommand.Right);
        Wild(CampaignBattleCommand.Confirm);
        Assert.Equal(EncounterOutcome.Escaped, game.WildBattle!.Outcome);
        for (int i = 0; i < 30 && game.WildMenu is not null; i++)
            Wild(CampaignBattleCommand.Confirm);
        game.Tick(null);
        game.Tick(null);

        Assert.NotNull(events.Nickname);
        Assert.Equal(owner, events.Nickname.ExecutionId);
        Assert.True(events.SubmitNickname(owner, "Sprout"));
        game.Tick(null);
        game.Tick(null);

        Assert.False(events.IsActive);
        Assert.Equal(1, game.Party.Count);
        Assert.Equal(partner.Personality, game.Party.Active!.Personality);
        Assert.Equal("Sprout", game.Party.Active.Nickname);
        Assert.Null(game.SaveBlockedReason);

        void Wild(CampaignBattleCommand command)
        {
            var view = game.WildMenu!.Snapshot;
            Assert.True(game.SubmitWildCommand(view.ExecutionId, view.Revision, command));
        }
    }

    [Fact]
    public void BackFromConfirmationReturnsToTheListAndCancellationResumesTheEvent()
    {
        var session = Enter(new ChoosePokemonAction(
            [new("woodland", Seedot, 8, [new SetFlagAction("chosen")])],
            IfCancelled: [new SetFlagAction("declined")]), new SetFlagAction("continued"));
        var events = session.Events!;

        Submit(events, CampaignBattleCommand.Confirm);
        Submit(events, CampaignBattleCommand.Down);
        Assert.False(events.PokemonSelection!.Yes);
        Submit(events, CampaignBattleCommand.Confirm);
        Assert.False(events.PokemonSelection!.Confirming);
        Assert.True(events.PokemonSelection.CanCancel);
        Submit(events, CampaignBattleCommand.Cancel);

        Assert.False(events.IsActive);
        Assert.Contains(NativeWorldAdapter.FlagKey("declined"), session.WorldSnapshot.Flags);
        Assert.Contains(NativeWorldAdapter.FlagKey("continued"), session.WorldSnapshot.Flags);
        Assert.DoesNotContain(NativeWorldAdapter.FlagKey("chosen"), session.WorldSnapshot.Flags);
    }

    [Fact]
    public void MandatorySelectionSurvivesCancelAndClearsOnEventAbort()
    {
        var session = Enter(new ChoosePokemonAction([new("woodland", Seedot, 8, [new SetFlagAction("chosen")])]));
        var events = session.Events!;

        Submit(events, CampaignBattleCommand.Cancel);
        var request = Assert.IsType<EventPokemonSelectionView>(events.PokemonSelection);
        Assert.False(request.CanCancel);
        Assert.True(events.DiagnosticAbort(request.ExecutionId).Accepted);
        Assert.Null(events.PokemonSelection);
        Assert.False(events.Snapshot.InputLocked);
        Assert.DoesNotContain(NativeWorldAdapter.FlagKey("chosen"), session.WorldSnapshot.Flags);
        Assert.False(events.SubmitPokemonSelection(request.ExecutionId, request.Revision, CampaignBattleCommand.Confirm).Accepted);
    }

    [Fact]
    public void SharedContractRejectsInvalidCandidatesAndValidatesNestedBranches()
    {
        var errors = Validate(Project(
            new ChoosePokemonAction([]),
            new ChoosePokemonAction(
                [new("duplicated", 0, 101, []), new("duplicated", Seedot, 8, [])],
                IfCancelled: [new SayAction("")])));

        Assert.Contains(errors, issue => issue.Code == "pokemon-selection-options");
        Assert.Contains(errors, issue => issue.Code == "pokemon-selection-id");
        Assert.Contains(errors, issue => issue.Code == "pokemon-selection-candidate");
        Assert.Contains(errors, issue => issue.Location.Contains("/ifCancelled/", StringComparison.Ordinal));
    }

    private static void Submit(WorldEventSession events, CampaignBattleCommand command)
    {
        var request = Assert.IsType<EventPokemonSelectionView>(events.PokemonSelection);
        Assert.True(events.SubmitPokemonSelection(request.ExecutionId, request.Revision, command).Accepted);
    }

    private static NativeProject Project(params NativeAction[] actions)
    {
        var project = NativeContentFiles.Parse<NativeProject>(File.ReadAllBytes(Path.Combine(Fixture, "native-campaign.json")));
        var map = project.Maps[0];
        map.Events[0] = map.Events[0] with { Actions = actions };
        return NativeContentFiles.Parse<NativeProject>(NativeContentFiles.Encode(project));
    }

    private static IReadOnlyList<ContentDiagnostic> Validate(NativeProject project) =>
        NativeContentValidation.Validate(project, image => NativeContentFiles.ReadImage(Fixture, image));

    private static TraversalSession Enter(params NativeAction[] actions)
    {
        var project = Project(actions);
        Assert.Empty(Validate(project));
        var content = NativeWorldAdapter.Adapt(project, new string('a', 64));
        var session = new TraversalSession(content.Maps, project.Maps[0].Id, 3, 5, Facing.Up,
            eventContent: content.Events, gameState: ApplicationGameState.Empty(1));
        for (int tick = 0; tick < 60 && !session.Events!.IsActive; tick++)
            session.Tick(Facing.Up);
        Assert.True(session.Events!.IsActive);
        return session;
    }
}
