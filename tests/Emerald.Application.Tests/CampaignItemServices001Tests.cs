using System.Text.Json;
using Emerald.Application;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class CampaignItemServices001Tests
{
    private static ApplicationGameState State(uint money = 3000, InventoryState? bag = null)
        => new(new(), new Sfc32Random(17).Capture(), new(money), bag ?? InventoryState.CreateSourcePockets133());

    private static string Fingerprint(ApplicationGameState state) => JsonSerializer.Serialize(new
    {
        state.RandomState, state.Wallet.Money, Bag = state.Inventory.Snapshot(), Pc = state.PcItems001.Snapshot()
    });

    [Fact]
    public void PcOwnerStartsEmptyUntilLegalFactoryAppliesItsSourceInitialization()
    {
        var state = State();
        Assert.Empty(state.PcItems001.Snapshot());
        Assert.True(state.PcItems001.TryAdd(ItemId.Potion, 1));
        var owner = state.PcItems001;
        var bag = state.Inventory;
        var random = state.RandomState;
        var result = new CampaignItemServices001(state).Withdraw(0, 1);
        Assert.True(result.Accepted);
        Assert.Same(owner, state.PcItems001);
        Assert.Same(bag, state.Inventory);
        Assert.Equal((ushort)1, bag.Count(ItemId.Potion));
        Assert.Empty(owner.Snapshot());
        Assert.Equal(random, state.RandomState);
    }

    [Fact]
    public void PcUsesFiftyPhysicalStacksAndCanStoreRepeatedIdsPast999()
    {
        var pc = new PcItemStorage001();
        Assert.True(pc.TryAdd(ItemId.Potion, 1000));
        Assert.Equal(new[] { new PcItemStack001(ItemId.Potion, 999), new(ItemId.Potion, 1) }, pc.Snapshot());
        Assert.True(pc.TryAdd(ItemId.Potion, 48950));
        Assert.Equal(50, pc.SlotCount);
        Assert.All(pc.Snapshot(), row => Assert.Equal((ushort)999, row.Quantity));
        Assert.Equal((uint)49950, pc.Count(ItemId.Potion));
        var before = pc.Snapshot().ToArray();
        Assert.False(pc.TryAdd(ItemId.Potion, 1));
        Assert.False(pc.TryAdd(ItemId.ParalyzeHeal, 1));
        Assert.Equal(before, pc.Snapshot());
    }

    [Fact]
    public void RestoreRetainsStackOrderAndRejectsInvalidCheckpointAtomically()
    {
        var pc = new PcItemStorage001();
        PcItemStack001[] rows = [new(ItemId.Potion, 700), new(ItemId.ParalyzeHeal, 3), new(ItemId.Potion, 999)];
        pc.RestoreInPlace(rows);
        Assert.Equal(rows, pc.Snapshot());
        Assert.Throws<InvalidDataException>(() => pc.RestoreInPlace([new(ItemId.Potion, 1000)]));
        Assert.Throws<InvalidDataException>(() => pc.RestoreInPlace([new(ItemId.Potion, 0)]));
        Assert.Throws<InvalidDataException>(() => pc.RestoreInPlace([new((ItemId)65535, 1)]));
        Assert.Throws<InvalidDataException>(() => pc.RestoreInPlace(Enumerable.Repeat(new PcItemStack001(ItemId.Potion, 1), 51)));
        Assert.Equal(rows, pc.Snapshot());
    }

    [Fact]
    public void DepositWithdrawAndCanceledTossPreserveAllItemsAndRandom()
    {
        var state = State();
        Assert.True(state.Inventory.TryAdd(ItemId.Potion, 4));
        var service = new CampaignItemServices001(state);
        var random = state.RandomState;
        Assert.True(service.Deposit(ItemId.Potion, 3).Accepted);
        Assert.Equal((ushort)1, state.Inventory.Count(ItemId.Potion));
        Assert.Equal((uint)3, state.PcItems001.Count(ItemId.Potion));
        string before = Fingerprint(state);
        Assert.False(service.Toss(0, 2, false).Accepted);
        Assert.Equal(before, Fingerprint(state));
        Assert.True(service.Withdraw(0, 2).Accepted);
        Assert.Equal((ushort)3, state.Inventory.Count(ItemId.Potion));
        Assert.Equal((uint)1, state.PcItems001.Count(ItemId.Potion));
        Assert.True(service.Toss(0, 1, true).Accepted);
        Assert.Empty(state.PcItems001.Snapshot());
        Assert.Equal(random, state.RandomState);
    }

    [Fact]
    public void FullPcRejectsDepositBeforeRemovingFromBag()
    {
        var state = State();
        Assert.True(state.Inventory.TryAdd(ItemId.Potion, 1));
        Assert.True(state.PcItems001.TryAdd(ItemId.Potion, 49950));
        string before = Fingerprint(state);
        Assert.False(new CampaignItemServices001(state).Deposit(ItemId.Potion, 1).Accepted);
        Assert.Equal(before, Fingerprint(state));
    }

    [Fact]
    public void FullBagRejectsWithdrawalBeforeRemovingPcItems()
    {
        var bag = new InventoryState(1);
        Assert.True(bag.TryAdd(ItemId.Potion, 1));
        var state = State(bag: bag);
        Assert.True(state.PcItems001.TryAdd(ItemId.ParalyzeHeal, 1));
        string before = Fingerprint(state);
        Assert.False(new CampaignItemServices001(state).Withdraw(0, 1).Accepted);
        Assert.Equal(before, Fingerprint(state));
    }

    [Fact]
    public void SourceBagWithdrawalCreatesASecondPhysicalPileWithoutLosingItems()
    {
        var state = State();
        Assert.True(state.Inventory.TryAdd(ItemId.Potion, 999));
        Assert.True(state.PcItems001.TryAdd(ItemId.Potion, 1));
        var rng = state.RandomState;
        Assert.True(new CampaignItemServices001(state).Withdraw(0, 1).Accepted);
        Assert.Equal(new[] {new InventoryStack008(ItemId.Potion,999),new(ItemId.Potion,1)},
            state.Inventory.PocketStacks008("POCKET_ITEMS"));
        Assert.Empty(state.PcItems001.Snapshot());
        Assert.Equal(rng,state.RandomState);
    }

    [Fact]
    public void OldaleStockAndEffectivePricesMatchIndependentSourceVector()
    {
        // Independent static oracle from OldaleTown_Mart/scripts.inc and the
        // effective GEN9 branches of src/data/items.h, not service output.
        Assert.Equal(new ushort[] { 28, 43, 44, 47 }, CampaignItemServices001.StockOldale(false).Select(row => (ushort)row.Item));
        Assert.Equal(new ushort[] { 1, 28, 43, 44, 47 }, CampaignItemServices001.StockOldale(true).Select(row => (ushort)row.Item));
        Assert.All(CampaignItemServices001.StockOldale(false), row => Assert.Equal(200u, row.Price));
        var state = State();
        var random = state.RandomState;
        var service = new CampaignItemServices001(state);
        Assert.True(service.BuyOldale(ItemId.Potion, 2, false).Accepted);
        Assert.Equal(2600u, state.Wallet.Money);
        Assert.Equal((ushort)2, state.Inventory.Count(ItemId.Potion));
        Assert.True(service.Sell(ItemId.Potion, 1).Accepted);
        Assert.Equal(2650u, state.Wallet.Money); // GEN9 sale is200/4=50.
        Assert.Equal((ushort)1, state.Inventory.Count(ItemId.Potion));
        Assert.Equal(random, state.RandomState);
    }

    [Theory]
    [InlineData((ushort)43)]
    [InlineData((ushort)44)]
    [InlineData((ushort)47)]
    public void EveryBasicShopMedicineCanBeBoughtStoredWithdrawnAndSold(ushort id)
    {
        var state = State();
        ItemId item = (ItemId)id;
        var service = new CampaignItemServices001(state);
        Assert.True(service.BuyOldale(item, 1, false).Accepted);
        Assert.True(service.Deposit(item, 1).Accepted);
        Assert.Equal((ushort)0, state.Inventory.Count(item));
        Assert.True(service.Withdraw(0, 1).Accepted);
        Assert.True(service.Sell(item, 1).Accepted);
        Assert.Equal(2850u, state.Wallet.Money);
        Assert.Empty(state.PcItems001.Snapshot());
        Assert.Equal((ushort)0, state.Inventory.Count(item));
    }

    [Fact]
    public void InvalidPurchasesAndSalesDoNotChangeAnyOwnedState()
    {
        var state = State(199);
        var service = new CampaignItemServices001(state);
        string before = Fingerprint(state);
        Assert.False(service.BuyOldale(ItemId.Potion, 1, false).Accepted);
        Assert.False(service.BuyOldale(ItemId.PokeBall, 1, false).Accepted);
        Assert.False(service.BuyOldale(ItemId.Potion, 0, false).Accepted);
        Assert.False(service.Sell(ItemId.Potion, 1).Accepted);
        Assert.False(service.Deposit(ItemId.Potion, 1).Accepted);
        Assert.False(service.Withdraw(0, 1).Accepted);
        Assert.False(service.Toss(0, 1, true).Accepted);
        Assert.Equal(before, Fingerprint(state));
    }

    [Fact]
    public void PurchasesRequiringAnUnavailableBagSlotChangeNothing()
    {
        var bag = new InventoryState(1);
        Assert.True(bag.TryAdd(ItemId.Potion, 1));
        var state = State(bag: bag);
        var service = new CampaignItemServices001(state);
        string before = Fingerprint(state);
        Assert.False(service.BuyOldale(ItemId.ParalyzeHeal, 1, false).Accepted);
        Assert.False(service.BuyOldale(ItemId.PokeBall, 10, true).Accepted);
        Assert.Equal(before, Fingerprint(state));
    }

    [Theory]
    [InlineData(998, 1)]
    [InlineData(999, 0)]
    [InlineData(0, 0)]
    public void PremierBonusUsesOnlyFreeSpaceInTheSourceBallPocket(int initial, int granted)
    {
        var bag = InventoryState.CreateSourcePockets133();
        Assert.True(bag.TryAdd(ItemId.PokeBall, 1));
        if (initial > 0) Assert.True(bag.TryAdd(ItemId.PremierBall, (ushort)initial));
        foreach (var id in Enumerable.Range(2, 16).Where(id => id != 5).Take(initial > 0 ? 14 : 15))
            Assert.True(bag.TryAdd((ItemId)id, 1));
        var state = State(5000, bag);
        var service = new CampaignItemServices001(state);
        var purchase = service.BuyOldale(ItemId.PokeBall, 20, true);
        Assert.True(purchase.Accepted, purchase.Reason);
        Assert.Equal(2, purchase.PendingPremierBonus);
        Assert.Equal(granted, service.AwardPremierBonus(purchase.PendingPremierBonus));
        Assert.Equal(initial + granted, bag.Count(ItemId.PremierBall));
        Assert.Equal(21, bag.Count(ItemId.PokeBall));
        Assert.Equal(1000u, state.Wallet.Money);
    }

    [Fact]
    public void PremierBonusCanUseASecondPhysicalPileWhenThePocketHasRoom()
    {
        var state = State(5000);
        Assert.True(state.Inventory.TryAdd(ItemId.PremierBall, 998));
        var service = new CampaignItemServices001(state);
        var result = service.BuyOldale(ItemId.PokeBall, 20, true);
        Assert.True(result.Accepted,result.Reason);
        Assert.Equal(1000u,state.Wallet.Money);
        Assert.Equal(2,service.AwardPremierBonus(result.PendingPremierBonus));
        Assert.Equal(new ushort[] {999,1},state.Inventory.PocketStacks008("POCKET_POKE_BALLS")
            .Where(row=>row.Item==ItemId.PremierBall).Select(row=>row.Quantity));
    }

    [Fact]
    public void PurchaseOccupyingTheLastBallSlotLeavesNoRoomForTheGift()
    {
        var bag = InventoryState.CreateSourcePockets133();
        foreach (var id in Enumerable.Range(2, 16).Where(id => id != 5))
            Assert.True(bag.TryAdd((ItemId)id, 1));
        var service = new CampaignItemServices001(State(3000, bag));
        Assert.Equal(999, bag.FreeSpaceForItem133(ItemId.PremierBall));
        var purchase = service.BuyOldale(ItemId.PokeBall, 10, true);
        Assert.True(purchase.Accepted, purchase.Reason);
        Assert.Equal(0, service.AwardPremierBonus(purchase.PendingPremierBonus));
        Assert.Equal(10, bag.Count(ItemId.PokeBall));
    }

    [Fact]
    public void SalesSaturateMoneyAtSourceMaximumWithoutOverflow()
    {
        var state = State(WalletState.MaxMoney - 10);
        Assert.True(state.Inventory.TryAdd(ItemId.Potion, 2));
        var result = new CampaignItemServices001(state).Sell(ItemId.Potion, 2);
        Assert.True(result.Accepted);
        Assert.Equal(10u, result.MoneyChanged);
        Assert.Equal(WalletState.MaxMoney, state.Wallet.Money);
        Assert.Equal((ushort)0, state.Inventory.Count(ItemId.Potion));
    }
}
