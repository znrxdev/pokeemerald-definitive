using Emerald.Core;

namespace Emerald.Core.Tests;

public sealed class MachineCatalogTests
{
    [Theory]
    [InlineData(MachineCatalog.CutHm, 15, true, SpeciesId.Torchic, SpeciesId.Mudkip)]
    [InlineData(MachineCatalog.FlashHm, 148, true, SpeciesId.Ralts, SpeciesId.Torchic)]
    [InlineData(MachineCatalog.BulkUpTm, 339, false, SpeciesId.Combusken, SpeciesId.Treecko)]
    [InlineData(ItemId.SteelWingTm, 211, false, SpeciesId.Wingull, SpeciesId.Treecko)]
    [InlineData(ItemId.RockTombTm, 317, false, SpeciesId.Mudkip, SpeciesId.Zigzagoon)]
    public void CompatibilityUsesSpeciesAndMachine(ItemId item, int move, bool hidden,
        SpeciesId compatible, SpeciesId incompatible)
    {
        var machine = Assert.IsType<MoveMachine>(MachineCatalog.Find(item));
        Assert.Equal(item, machine.Item);
        Assert.Equal(move, machine.MoveId);
        Assert.Equal(hidden, machine.IsHidden);
        Assert.Equal(!hidden, machine.Consumable);
        Assert.True(machine.CanTeach(compatible));
        Assert.Equal(item is not (MachineCatalog.BulkUpTm or ItemId.SteelWingTm), machine.CanTeach(SpeciesId.Treecko));
        Assert.False(machine.CanTeach(incompatible));
        Assert.False(machine.CanTeach((SpeciesId)ushort.MaxValue));
    }

    [Fact]
    public void ShockWaveTmUsesTheProjectedCompatibilityAndSingleUseRules()
    {
        var machine = Assert.IsType<MoveMachine>(MachineCatalog.Find(ItemId.ShockWaveTm));
        Assert.Equal(351, machine.MoveId);
        Assert.True(machine.Consumable);
        Assert.False(machine.IsHidden);
        Assert.True(machine.CanTeach(SpeciesId.Magnemite));
        Assert.True(machine.CanTeach(SpeciesId.Ralts));
        Assert.True(machine.CanTeach((SpeciesId)151));
        Assert.False(machine.CanTeach(SpeciesId.Treecko));
    }

    [Theory]
    [InlineData("ITEM_HM01", MachineCatalog.CutHm)]
    [InlineData("ITEM_HM05", MachineCatalog.FlashHm)]
    public void CampaignMachinesResolveAndRoundTripWithoutPhysicalStacks(string symbol, ItemId item)
    {
        Assert.Equal(item, ItemCatalog.ResolveRuntimeId(symbol));
        Assert.True(ItemCatalog.IsDefined(item));
        Assert.Contains(item, ItemCatalog.DefinedItems);
        var inventory = InventoryState.FromCheckpoint(new InventoryCheckpoint(30, new() { [item] = 1 }));
        Assert.Equal(1, inventory.Count(item));
    }

    [Fact]
    public void HiddenMoveProtectionIsIndependentOfAvailableMachines()
    {
        Assert.Null(MachineCatalog.Find(ItemId.Potion));
        Assert.True(MachineCatalog.IsHiddenMove(57)); // Surf
        Assert.False(MachineCatalog.IsHiddenMove(0));
    }
}
