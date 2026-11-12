using Emerald.Battle;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class WaterSummaryReminder002Tests
{
    private static PartyPokemon Marill() => PartyPokemon.Create(68608314,
        new((SpeciesId)183, 8, 409, NatureId.Naughty, default, default, 47),
        new[] { MoveId.WaterGun, MoveId.Rollout, MoveId.DefenseCurl, MoveId.BubbleBeam }
            .Select(id => new MoveState((int)id, MoveCatalog.Get(id).Pp, MoveCatalog.Get(id).Pp)));

    [Fact]
    public void SummaryReminderEligibilityUsesSourceDataWithoutEnablingAnUnimplementedBattleMove()
    {
        var member = Marill();
        Assert.False(MoveCatalog.TryGet((MoveId)270, out _));
        Assert.Equal(new[] { 33, 270, 39 }, CampaignMenuSession001.EligibleReminders005(member).Select(id => (int)id));
        var view = CampaignPokemonSummary005.MoveView005((MoveId)270);
        Assert.Equal("Helping Hand", view.Name);
        Assert.Equal("Boosts the power of an\nally's move.", view.Description);
        Assert.Equal((byte)20, view.Pp);
        Assert.Equal((0, 0, PokemonType.Normal, "Status"), (view.Power, view.Accuracy, view.Type, view.Category));
        Assert.Equal(("SMART", 4, 0), (view.ContestCategory, view.Appeal, view.Jam));
        Assert.False(MoveCatalog.TryGet((MoveId)270, out _));
        Assert.Throws<NotSupportedException>(() => MoveLearningSession.ForReminder(member.Moves.Select(m => (MoveId)m.MoveId), (MoveId)270));
        Assert.Throws<NotSupportedException>(() => CampaignPokemonSummary005.MoveView005((MoveId)65535));
    }

    [Fact]
    public void UnsupportedReminderSelectionReturnsAnExplicitNoticeBeforeAnyPartyPpOrRngMutation()
    {
        var session = LegalNewGameTests.New();
        LegalNewGameTests.SettleTruck(session);
        var member = Marill();
        session.Party.Add(member);
        session.Party.SelectActive(0);
        var before = session.GameState.RandomState;
        var menu = session.Events!.Menus001!;
        menu.OpenField();
        void Press(CampaignMenuCommand001 command = CampaignMenuCommand001.Confirm) =>
            Assert.True(menu.Handle(menu.Snapshot.Revision, command));
        Press(); Press(); Press();
        Press(CampaignMenuCommand001.Right); Press(CampaignMenuCommand001.Right);
        Assert.Equal("Marill", menu.Snapshot.Summary!.SpeciesName);
        Press(CampaignMenuCommand001.Start);
        Assert.Equal("Relearn", menu.Page);
        Assert.Equal(new[] { 33, 270, 39 }, menu.Snapshot.Relearner!.Moves.Select(move => move.Id));
        Press(CampaignMenuCommand001.Down);
        Press();
        Assert.Equal("Notice", menu.Page);
        Assert.Contains("Battle support is missing\nfor Helping Hand.", menu.Snapshot.Details);
        Assert.Same(member, session.Party.Active);
        Assert.Equal(before, session.GameState.RandomState);
        Press();
        Assert.Equal("Relearn", menu.Page);
        Assert.Equal(1, menu.Snapshot.Relearner!.Selection);
        Assert.Same(member, session.Party.Active);
        Assert.Equal(before, session.GameState.RandomState);
    }
}
