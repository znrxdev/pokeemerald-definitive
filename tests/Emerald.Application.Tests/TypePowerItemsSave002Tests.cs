using Emerald.Battle;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class TypePowerItemsSave002Tests
{
    [Theory]
    [InlineData(ItemId.MysticWater, "Mystic Water", "Water-type moves.")]
    [InlineData(ItemId.PoisonBarb, "Poison Barb", "Poison-type moves.")]
    public void SourceHeldItemTransfersAndRoundTripsWithoutChangingSchemaOrRng(
        ItemId item, string name, string descriptionEnding)
    {
        var session = LegalNewGameTests.New();
        LegalNewGameTests.SettleTruck(session);
        var state = session.GameState;
        var generation = new Sfc32Random(19);
        session.Party.Add(CampaignBattleRules066.Create(SpeciesId.Mudkip, 5, ref generation));
        session.Party.SelectActive(0);
        Assert.True(state.Inventory.TryAdd(item, 1));
        var expectedRandom = state.RandomState;
        var row = CampaignItemServices001.Describe(item);
        Assert.Equal(name, row.Name);
        Assert.Equal(3000u, row.Price);
        Assert.EndsWith(descriptionEnding, row.Description);
        Assert.True(row.OrdinaryTransferReviewed);

        var services = new CampaignItemServices001(state);
        Assert.True(services.Deposit(item, 1).Accepted);
        int pcSlot = state.PcItems001.Snapshot().ToList().FindIndex(stack => stack.Item == item);
        Assert.True(pcSlot >= 0);
        Assert.True(services.Withdraw(pcSlot, 1).Accepted);
        Assert.Equal(1u, state.PcItems001.Count(ItemId.Potion));
        Assert.True(services.ChangeHeld005(0, null, item).Accepted);
        Assert.Equal(0, state.Inventory.Count(item));
        Assert.Equal(item, session.Party.Active!.HeldItem);
        Assert.Equal(expectedRandom, state.RandomState);

        var store = new GameSaveStore(Path.Combine(Path.GetTempPath(), "TypePowerItems002", Guid.NewGuid().ToString("N")));
        var save = store.Save("campaign.json", session);
        Assert.True(save.Success, save.Reason);
        var load = store.Load("campaign.json", session);
        Assert.True(load.Success, load.Reason);
        var restored = load.Candidate!;
        Assert.Equal(item, restored.Party.Active!.HeldItem);
        Assert.Equal(0, restored.GameState.Inventory.Count(item));
        Assert.Equal(expectedRandom, restored.GameState.RandomState);
        Assert.True(new CampaignItemServices001(restored.GameState).ChangeHeld005(0, null, null).Accepted);
        Assert.Equal(1, restored.GameState.Inventory.Count(item));
        Assert.Null(restored.Party.Active!.HeldItem);
    }
}
