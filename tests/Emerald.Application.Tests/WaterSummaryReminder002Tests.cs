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
    public void SummaryAndReminderUseTheOriginalHelpingHandMetadata()
    {
        var member = Marill();
        Assert.True(BattleState.HasPrimaryHandler(MoveId.HelpingHand));
        Assert.Equal(new[] { 33, 270, 39 }, CampaignMenuSession001.EligibleReminders005(member).Select(id => (int)id));
        var view = CampaignPokemonSummary005.MoveView005((MoveId)270);
        Assert.Equal("Helping Hand", view.Name);
        Assert.Equal("Boosts the power of an\nally's move.", view.Description);
        Assert.Equal((byte)20, view.Pp);
        Assert.Equal((0, 0, PokemonType.Normal, "Status"), (view.Power, view.Accuracy, view.Type, view.Category));
        Assert.Equal(("SMART", 4, 0), (view.ContestCategory, view.Appeal, view.Jam));
        Assert.Equal(MoveId.HelpingHand, MoveLearningSession.ForReminder(
            member.Moves.Select(m => (MoveId)m.MoveId), MoveId.HelpingHand).PendingMove);
        Assert.Throws<NotSupportedException>(() => CampaignPokemonSummary005.MoveView005((MoveId)65535));
    }

    [Fact]
    public void UnsupportedReminderSelectionReturnsAnExplicitNoticeBeforeAnyPartyPpOrRngMutation()
    {
        var session = LegalNewGameTests.New();
        LegalNewGameTests.SettleTruck(session);
        // The original Route 102 Zigzagoon learns Covet at Lv. 9.
        // Its implementation still needs the item theft contract.
        var member = PartyPokemon.Create(0x12345678,
            new(SpeciesId.Zigzagoon, 9, ExperienceTables.MediumFast(9), NatureId.Hardy, default, default, 53),
            new[] { MoveId.Tackle, MoveId.Growl, MoveId.TailWhip }.Select(move =>
                new MoveState((int)move, 3, MoveCatalog.Get(move).Pp)));
        session.Party.Add(member);
        session.Party.SelectActive(0);
        var before = session.GameState.RandomState;
        var menu = session.Events!.Menus001!;
        menu.OpenField();
        void Press(CampaignMenuCommand001 command = CampaignMenuCommand001.Confirm) =>
            Assert.True(menu.Handle(menu.Snapshot.Revision, command));
        Press(); Press(); Press();
        Press(CampaignMenuCommand001.Right); Press(CampaignMenuCommand001.Right);
        Assert.Equal("Zigzagoon", menu.Snapshot.Summary!.SpeciesName);
        Press(CampaignMenuCommand001.Start);
        Assert.Equal("Relearn", menu.Page);
        Assert.Contains(menu.Snapshot.Relearner!.Moves, move => move.Id == 343 && move.Name == "Covet");
        for (int i = 0; i < menu.Snapshot.Relearner!.Moves.Count && menu.Snapshot.Relearner!.Moves[menu.Snapshot.Relearner.Selection].Id != 343; i++)
            Press(CampaignMenuCommand001.Down);
        int selected=menu.Snapshot.Relearner!.Selection;
        Assert.Equal(343,menu.Snapshot.Relearner.Moves[selected].Id);
        Press();
        Assert.Equal("Notice", menu.Page);
        Assert.Contains("Battle support is missing\nfor Covet.", menu.Snapshot.Details);
        Assert.Same(member, session.Party.Active);
        Assert.Equal(before, session.GameState.RandomState);
        Press();
        Assert.Equal("Relearn", menu.Page);
        Assert.Equal(selected, menu.Snapshot.Relearner!.Selection);
        Assert.Same(member, session.Party.Active);
        Assert.Equal(before, session.GameState.RandomState);
    }
}
