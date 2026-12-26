using Emerald.Battle;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class MachineTeachingTests
{
    private readonly TraversalSession _session = LegalNewGameTests.New();
    private CampaignMenuSession Menu => _session.Events!.Menus!;
    private InventoryState Bag => _session.GameState.Inventory;

    private PartyPokemon Open(ItemId machine, SpeciesId species, params MoveId[] moves)
    {
        LegalNewGameTests.SettleTruck(_session);
        var profile = SpeciesCatalog.Get(species);
        var member = PartyPokemon.Create(0x12345678,
            new(species, 12, ExperienceTables.For(profile.GrowthRate, 12), NatureId.Hardy, default, default, checked((ushort)profile.Abilities.First())),
            moves.Select(id => new MoveState((int)id, 1, MoveCatalog.Get(id).Pp)));
        _session.Party.Add(member);
        _session.Party.SelectActive(0);
        Assert.True(Bag.TryAdd(machine, 1));
        Menu.OpenField();
        for (int i = 0; i < Menu.Snapshot.Entries.Count && Menu.Snapshot.Entries[Menu.Snapshot.Selection] != "BAG"; i++)
            Press(CampaignMenuCommand.Down);
        Press();
        Assert.Equal("Bag", Menu.Page);
        for (int i = 0; i < 5 && Menu.Snapshot.Pocket != 2; i++) Press(CampaignMenuCommand.Right);
        Press();
        Assert.Equal("USE", Menu.Snapshot.Entries[0]);
        Press();
        Assert.Equal("ItemTarget", Menu.Page);
        Press();
        return member;
    }

    private void Press(CampaignMenuCommand command = CampaignMenuCommand.Confirm) =>
        Assert.True(Menu.Handle(Menu.Snapshot.Revision, command));

    private void AdvanceTo(string state)
    {
        for (int frame = 0; frame < 4000; frame++)
        {
            if (Menu.Page == state || Menu.Snapshot.Relearner?.State == state) return;
            if (Menu.Snapshot.Relearner is { State: "Message", TextComplete: true, AwaitPress: true }) Press();
            _session.Events!.TickFieldMenuFrame();
        }
        Assert.Fail($"Expected {state}, found {Menu.Page} / {Menu.Snapshot.Relearner?.State}");
    }

    [Theory]
    [InlineData(MachineCatalog.CutHm, MoveId.Cut, 1)]
    [InlineData(MachineCatalog.FlashHm, MoveId.Flash, 1)]
    [InlineData(ItemId.RockTombTm, MoveId.RockTomb, 0)]
    [InlineData(MachineCatalog.BulkUpTm, MoveId.BulkUp, 0, SpeciesId.Combusken)]
    [InlineData(ItemId.SteelWingTm, MoveId.SteelWing, 0, SpeciesId.Wingull)]
    [InlineData(ItemId.ShockWaveTm, MoveId.ShockWave, 0, SpeciesId.Electrike)]
    public void TeachIntoFreeSlotAndReload(ItemId item, MoveId move, int remaining, SpeciesId species = SpeciesId.Treecko)
    {
        var member = Open(item, species, MoveId.Growl);
        AdvanceTo("YesNo");
        Assert.Same(member, _session.Party.Active);
        Press();
        AdvanceTo("Bag");
        Assert.Equal(remaining, Bag.Count(item));
        var learned = _session.Party.Active!;
        Assert.Equal(member.Moves[0], learned.Moves[0]);
        Assert.Equal((int)move, learned.Moves[1].MoveId);
        Assert.Equal(MoveCatalog.Get(move).Pp, learned.Moves[1].CurrentPp);
        Press(CampaignMenuCommand.Cancel);
        Press(CampaignMenuCommand.Cancel);
        var directory = Directory.CreateTempSubdirectory("MachineTeaching");
        try
        {
            var store = new GameSaveStore(directory.FullName);
            var save = store.Save("test.json", _session);
            Assert.True(save.Success, save.Reason);
            var load = store.Load("test.json", _session);
            Assert.True(load.Success, load.Reason);
            Assert.Equal(learned.Moves, load.Candidate!.Party.Active!.Moves);
            Assert.Equal(remaining, load.Candidate.GameState.Inventory.Count(item));
        }
        finally { directory.Delete(true); }
    }

    [Theory]
    [InlineData(SpeciesId.Mudkip, MoveId.Growl)]
    [InlineData(SpeciesId.Torchic, MoveId.Cut)]
    public void IncompatibleOrAlreadyKnownReturnsToTarget(SpeciesId species, MoveId known)
    {
        var member = Open(MachineCatalog.CutHm, species, known);
        Assert.Equal("Notice", Menu.Page);
        Press();
        Assert.Equal("ItemTarget", Menu.Page);
        Assert.Same(member, _session.Party.Active);
        Assert.Equal(1, Bag.Count(MachineCatalog.CutHm));
    }

    [Theory]
    [InlineData(SpeciesId.Treecko, MoveId.Leer)]
    [InlineData(SpeciesId.Electrike, MoveId.ShockWave)]
    public void ShockWaveTmRejectsAnIncompatibleOrAlreadyTaughtPokemon(SpeciesId species, MoveId known)
    {
        var member = Open(ItemId.ShockWaveTm, species, known);
        Assert.Equal("Notice", Menu.Page);
        Press();
        Assert.Equal("ItemTarget", Menu.Page);
        Assert.Same(member, _session.Party.Active);
        Assert.Equal(1, Bag.Count(ItemId.ShockWaveTm));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CannotReplaceHiddenMoveAndOnlyConfirmedReplacementCostsOneTm(bool cancel)
    {
        var member = Open(ItemId.RockTombTm, SpeciesId.Torchic, MoveId.Cut, MoveId.Growl, MoveId.Scratch, MoveId.Ember);
        AdvanceTo("YesNo");
        Press();
        AdvanceTo("YesNo");
        Press();
        AdvanceTo("SummaryRelearnPick");
        Press();
        Assert.NotNull(Menu.Snapshot.Relearner!.PickerNotice);
        Press();
        if (cancel)
        {
            Press(CampaignMenuCommand.Cancel);
            AdvanceTo("YesNo");
            Press();
        }
        else
        {
            Press(CampaignMenuCommand.Down);
            Press();
        }
        Assert.Same(member, _session.Party.Active);
        Assert.Equal(1, Bag.Count(ItemId.RockTombTm));
        AdvanceTo("Bag");
        Assert.Equal(cancel ? 1 : 0, Bag.Count(ItemId.RockTombTm));
        if (cancel) Assert.Same(member, _session.Party.Active);
        else
        {
            var moves = _session.Party.Active!.Moves;
            Assert.Equal(member.Moves[0], moves[0]);
            Assert.Equal((int)MoveId.RockTomb, moves[1].MoveId);
            Assert.Equal(member.Moves.Skip(2), moves.Skip(2));
        }
    }

    [Fact]
    public void DecliningKeepsTheMachineAndRetryCannotTeachToAChangedTarget()
    {
        var member = Open(ItemId.RockTombTm, SpeciesId.Torchic, MoveId.Growl);
        AdvanceTo("YesNo");
        Press(CampaignMenuCommand.Cancel);
        Assert.Equal("Bag", Menu.Page);
        Assert.Same(member, _session.Party.Active);
        Assert.Equal(1, Bag.Count(ItemId.RockTombTm));
        Press();
        Press();
        Press();
        AdvanceTo("YesNo");
        var changed = member.WithNickname("New");
        _session.Party.UpdateSlot(0, _ => changed);
        Press();
        Assert.Equal("Notice", Menu.Page);
        Assert.Same(changed, _session.Party.Active);
        Assert.Equal(1, Bag.Count(ItemId.RockTombTm));
    }

    [Fact]
    public void LostMachineCannotCommit()
    {
        var member = Open(ItemId.RockTombTm, SpeciesId.Torchic, MoveId.Growl);
        AdvanceTo("YesNo");
        Assert.True(Bag.TryRemove(ItemId.RockTombTm, 1));
        Press();
        Assert.Same(member, _session.Party.Active);
        Assert.Equal("Notice", Menu.Page);
        Press();
        Assert.Equal("Bag", Menu.Page);
    }
}
