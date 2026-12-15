using Emerald.Battle;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class PokemonMarkings005Tests
{
    private static PartyPokemon Mon(uint identity, byte markings = 0) => PartyPokemon.Create(identity,
        new(SpeciesId.Mudkip, 5, 135, NatureId.Hardy, default, default, 67),
        [new((int)MoveId.Tackle, 3, 56), new((int)MoveId.Growl, 0, 40)]) with
        { OriginalTrainerId = 7, Origin005 = new("HOENN", 0, 5, 16, 3, 1, 50, markings, 0, false, false) };

    [Theory]
    [InlineData(0, 1)][InlineData(1, 2)][InlineData(2, 4)][InlineData(3, 8)]
    public void NativeBitOrderAndOkAreIndependentOfTheOriginal(int selection, int expected)
    {
        var menu = new PokemonMarkingsMenu(0);
        for (int i = 0; i < selection; i++) menu.Handle(CampaignMenuCommand.Down);
        menu.Handle(CampaignMenuCommand.Confirm);
        Assert.Equal((byte)expected, menu.Snapshot.Draft); Assert.Equal((byte)0, menu.Result);
        for (int i = selection; i < 4; i++) menu.Handle(CampaignMenuCommand.Down);
        menu.Handle(CampaignMenuCommand.Confirm);
        Assert.True(menu.IsComplete); Assert.True(menu.Accepted); Assert.Equal((byte)expected, menu.Result);
        Assert.Throws<InvalidOperationException>(() => menu.Handle(CampaignMenuCommand.Confirm));
    }

    [Theory]
    [InlineData(false)][InlineData(true)]
    public void CancelButtonOrCancelRowDiscardsDraftAndCursorWraps(bool row)
    {
        var menu = new PokemonMarkingsMenu(9);
        menu.Handle(CampaignMenuCommand.Left); menu.Handle(CampaignMenuCommand.Right);
        Assert.Equal(new PokemonMarkingsView(9, 0), menu.Snapshot);
        menu.Handle(CampaignMenuCommand.Confirm); Assert.Equal((byte)8, menu.Snapshot.Draft);
        menu.Handle(CampaignMenuCommand.Up); Assert.Equal(5, menu.Snapshot.Selection);
        menu.Handle(CampaignMenuCommand.Down); Assert.Equal(0, menu.Snapshot.Selection);
        if (row) menu.Handle(CampaignMenuCommand.Up);
        menu.Handle(row ? CampaignMenuCommand.Confirm : CampaignMenuCommand.Cancel);
        Assert.True(menu.IsComplete); Assert.False(menu.Accepted); Assert.Equal((byte)9, menu.Result);
        Assert.Throws<ArgumentOutOfRangeException>(() => new PokemonMarkingsMenu(16));
    }

    [Theory]
    [InlineData(false)][InlineData(true)]
    public void ExistingOwnerChangesOnlyMarkingsAndV3PersistsTheSamePokemon(bool boxed)
    {
        var session = LegalNewGameTests.New(); LegalNewGameTests.SettleTruck(session);
        var state = session.GameState; var owner = state.CampaignServices!;
        var member = Mon(11); var slot = new StorageSlot(2, 3);
        if (boxed) owner.Storage.PlaceFromPc(slot, member);
        else { session.Party.Add(member); session.Party.SelectActive(0); }
        var random = state.RandomState;
        owner.SetMarkings(boxed ? null : 0, boxed ? slot : null, member, 15);
        var updated = boxed ? owner.Storage.Get(slot)! : session.Party.Active!;
        Assert.Equal(member with { Origin005 = member.Origin005! with { Markings = 15 } }, updated);
        Assert.Equal(new byte[] { 3, 0 }, updated.Moves.Select(move => move.CurrentPp));
        Assert.Equal(random, state.RandomState);
        owner.SetMarkings(boxed ? null : 0, boxed ? slot : null, updated, 15);
        Assert.Same(updated, boxed ? owner.Storage.Get(slot)! : session.Party.Active!);
        var store = new GameSaveStore(Path.Combine(Path.GetTempPath(), "Markings005", Guid.NewGuid().ToString("N")));
        Assert.True(store.Save("marks.json", session).Success);
        var load = store.Load("marks.json", session); Assert.True(load.Success, load.Reason);
        var restored = boxed ? load.Candidate!.GameState.CampaignServices!.Storage.Get(slot)! : load.Candidate!.Party.Active!;
        Assert.Equal(updated.Personality, restored.Personality); Assert.Equal(updated.OriginalTrainerId, restored.OriginalTrainerId);
        Assert.Equal(updated.Origin005, restored.Origin005); Assert.Equal(updated.Moves, restored.Moves);
        Assert.Equal(random, load.Candidate!.GameState.RandomState);
    }

    [Fact]
    public void MarkingTheHeldPokemonPreservesTheOtherMemberAndFollowsItThroughShift()
    {
        var session=LegalNewGameTests.New();
        LegalNewGameTests.SettleTruck(session);
        var storage=session.GameState.CampaignServices!.Storage;
        var held=Mon(22);var target=Mon(33,8);
        storage.PlaceFromPc(new(0,0),held);storage.PlaceFromPc(new(0,1),target);
        var rng=session.GameState.RandomState;
        var menu=session.Events!.Menus!;
        Assert.False(menu.Execute("held-marks","StorageMenu"));
        void Press(CampaignMenuCommand key)=>Assert.True(menu.Handle(menu.Snapshot.Revision,key));
        Press(CampaignMenuCommand.Confirm);Press(CampaignMenuCommand.Confirm);Press(CampaignMenuCommand.Confirm);
        Press(CampaignMenuCommand.Right);Press(CampaignMenuCommand.Confirm);
        Press(CampaignMenuCommand.Down);Press(CampaignMenuCommand.Down);Press(CampaignMenuCommand.Down);Press(CampaignMenuCommand.Confirm);
        Press(CampaignMenuCommand.Confirm);
        for(int i=0;i<4;i++)Press(CampaignMenuCommand.Down);
        Press(CampaignMenuCommand.Confirm);
        Assert.Equal(1,menu.Snapshot.Storage!.Held!.Origin005!.Markings);
        Assert.Same(target,storage.Get(new(0,1)));
        Press(CampaignMenuCommand.Confirm);Press(CampaignMenuCommand.Confirm);
        Assert.Equal(held.Personality,storage.Get(new(0,1))!.Personality);
        Assert.Equal(1,storage.Get(new(0,1))!.Origin005!.Markings);
        Assert.Equal(8,menu.Snapshot.Storage!.Held!.Origin005!.Markings);
        Assert.Equal(rng,session.GameState.RandomState);
    }

    [Fact]
    public void LegacyMissingOriginAndStaleIdentityFailBeforeMutation()
    {
        var session = LegalNewGameTests.New(); var owner = session.GameState.CampaignServices!;
        var member = Mon(12) with { Origin005 = null }; session.Party.Add(member); session.Party.SelectActive(0);
        Assert.Throws<InvalidOperationException>(() => owner.SetMarkings(0, null, member, 1));
        Assert.Same(member, session.Party.Active);
        var current = Mon(13); session.Party.UpdateSlot(0, _ => current);
        Assert.Throws<InvalidOperationException>(() => owner.SetMarkings(0, null, member, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => owner.SetMarkings(0, null, current, 16));
        Assert.Throws<ArgumentException>(() => owner.SetMarkings(0, new(0, 0), current, 1));
        Assert.Same(current, session.Party.Active);
    }

    [Fact]
    public void PcMarkMenuKeepsChangesTransientUntilOkAndSummaryReadsCommittedBits()
    {
        var session = LegalNewGameTests.New(); LegalNewGameTests.SettleTruck(session);
        var member = Mon(14); var owner = session.GameState.CampaignServices!;
        owner.Storage.PlaceFromPc(new(0, 0), member);
        var menus = session.Events!.Menus!; Assert.False(menus.Execute("mark-test", "StorageMenu"));
        void Press(CampaignMenuCommand command = CampaignMenuCommand.Confirm) =>
            Assert.True(menus.Handle(menus.Snapshot.Revision, command));
        void Mark()
        {
            Press();
            while (menus.Snapshot.Storage!.Actions[menus.Snapshot.Storage.ActionSelection] != "MARK") Press(CampaignMenuCommand.Down);
            Press();
        }
        Press(); Mark(); Assert.Equal("Mark your POKéMON.", menus.Snapshot.Storage!.Notice);
        Press(); Assert.Equal((byte)1, menus.Snapshot.Storage!.Markings!.Draft);
        Assert.Same(member, owner.Storage.Get(new(0, 0))); Press(CampaignMenuCommand.Cancel);
        Assert.Null(menus.Snapshot.Storage!.Markings); Assert.Same(member, owner.Storage.Get(new(0, 0)));
        Mark(); Press(); for (int i = 0; i < 4; i++) Press(CampaignMenuCommand.Down); Press();
        Assert.Equal((byte)1, owner.Storage.Get(new(0, 0))!.Origin005!.Markings);
        Press(); Press(CampaignMenuCommand.Down); Press();
        Assert.Equal("StorageSummary", menus.Page);
        Assert.Equal((byte)1, menus.Snapshot.Storage!.Summary!.Member.Origin005!.Markings);
    }
}
