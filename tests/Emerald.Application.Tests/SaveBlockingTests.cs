using Emerald.Battle;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class SaveBlockingTests
{
    [Fact]
    public void EvolutionTakesPriorityUntilTheWildBattleReturnsToNeutralInput()
    {
        const string wildReason = "A wild battle or its input return boundary is unsettled.";
        var session = DeveloperScenarioTests.Create(DeveloperScenarioId.Evolution);
        var beforeBattle = GameSaveIdentityCodec001.Decode(GameSaveIdentityCodec001.Encode(session));
        var opponent = TraversalSession.DeveloperOpponents.Single(entry => entry.Species == SpeciesId.Zigzagoon);
        session.StartDeveloperEncounter(opponent);
        Assert.Equal(wildReason, session.SaveBlockedReason);

        for (int command = 0; command < 96 && session.WildMenu is not null; command++)
        {
            var menu = session.WildMenu.Snapshot;
            Assert.True(session.SubmitWildCommand(menu.ExecutionId, menu.Revision, CampaignBattleCommand.Confirm));
        }

        Assert.Null(session.WildMenu);
        Assert.True(session.WildOwnsInput);
        Assert.True(session.EvolutionOwnsInput105);
        Assert.Equal("An evolution is unsettled.", session.SaveBlockedReason);
        var saveError = Assert.Throws<InvalidOperationException>(() => session.CaptureGameSave());
        Assert.Equal(session.SaveBlockedReason, saveError.Message);
        var loadError = Assert.Throws<InvalidOperationException>(() => session.CreateGameSaveCandidate(beforeBattle));
        Assert.Equal("Load unavailable: " + session.SaveBlockedReason, loadError.Message);

        DeveloperTrainingTests.Advance(session);
        Assert.False(session.WildOwnsInput);
        Assert.True(session.WildRequiresNeutralInput);
        Assert.Equal(wildReason, session.SaveBlockedReason);

        session.Tick(null);
        Assert.Null(session.SaveBlockedReason);
        var afterBattle = session.CaptureGameSave();
        var candidate = session.CreateGameSaveCandidate(beforeBattle);
        Assert.Equal(SpeciesId.Treecko, candidate.Party.Active!.Pokemon.Species);
        Assert.Equal(SpeciesId.Grovyle, (SpeciesId)afterBattle.Party[afterBattle.ActiveSlot]!.Species);
        Assert.Equal(SpeciesId.Grovyle, session.Party.Active!.Pokemon.Species);
    }
}
