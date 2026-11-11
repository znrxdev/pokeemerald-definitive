using Emerald.Core;
using Xunit;
using static Emerald.Application.CampaignMenuCommand001;

namespace Emerald.Application.Tests;

public sealed class OrangeMailPreview002Tests
{
    [Fact]
    public void BlankStationeryUsesTheSharedLooseItemPcAndSaleWithoutChangingRng()
    {
        var state = ApplicationGameState.Empty(7);
        var before = state.RandomState;
        uint money = state.Wallet.Money;
        Assert.True(state.Inventory.TryAdd(ItemId.OrangeMail, 2));
        var items = new CampaignItemServices001(state);
        Assert.True(items.Deposit(ItemId.OrangeMail, 2).Accepted);
        Assert.Equal(0, state.Inventory.Count(ItemId.OrangeMail));
        Assert.Equal(2u, state.PcItems001.Count(ItemId.OrangeMail));
        Assert.True(items.Withdraw(0, 1).Accepted);
        Assert.False(items.Toss(0, 1, false).Accepted);
        Assert.Equal(1u, state.PcItems001.Count(ItemId.OrangeMail));
        Assert.True(items.Toss(0, 1, true).Accepted);
        Assert.True(items.Sell(ItemId.OrangeMail, 1).Accepted);
        Assert.Equal(money + 12, state.Wallet.Money);
        Assert.Equal(0, state.Inventory.Count(ItemId.OrangeMail));
        Assert.Equal(0u, state.PcItems001.Count(ItemId.OrangeMail));
        Assert.Equal(before, state.RandomState);
    }

    [Theory]
    [InlineData(Confirm)]
    [InlineData(Cancel)]
    public void SourceCheckKeepsTheItemAndRestoresTheSameBagSelectionWithEitherExit(CampaignMenuCommand001 exit)
    {
        var state = ApplicationGameState.Empty(7);
        Assert.True(state.Inventory.TryAdd(ItemId.Potion, 1));
        Assert.True(state.Inventory.TryAdd(ItemId.OrangeMail, 2));
        var before = state.RandomState;
        var menu = new CampaignMenuSession001(state, () => true);
        void Press(CampaignMenuCommand001 key) => Assert.True(menu.Handle(menu.Snapshot.Revision, key), key.ToString());
        menu.OpenField();
        Assert.Equal("BAG", menu.Snapshot.Entries[menu.Snapshot.Selection]);
        Press(Confirm);
        int mailIndex = Array.FindIndex(menu.Snapshot.Items.ToArray(), row => row.Id == ItemId.OrangeMail);
        Assert.True(mailIndex >= 0);
        while (menu.Snapshot.Selection != mailIndex) Press(Down);
        int slot = menu.Snapshot.Selection;
        Press(Confirm);
        Assert.Equal(new[] {"CHECK", "GIVE", "TOSS", "CANCEL"}, menu.Snapshot.Entries);
        Press(Confirm);
        Assert.Equal("Bag", menu.Page);
        Assert.False(menu.Handle(menu.Snapshot.Revision, Cancel));
        int seenBlack = 0;
        for (int tick = 0; tick < 100 && menu.Snapshot.MailPreview002?.Ready != true; tick++)
        {
            menu.TickSourceUi005();
            if (menu.Snapshot.MailPreview002 is { BackgroundFade: 16, SpriteFade: 16 }) seenBlack++;
        }
        Assert.True(seenBlack > 0);
        Assert.Equal("MailRead002", menu.Page);
        Assert.Equal(new CampaignMailPreviewView002(ItemId.OrangeMail, 0, 0, true), menu.Snapshot.MailPreview002);
        Assert.False(menu.Handle(menu.Snapshot.Revision, Start));
        Assert.False(menu.Handle(menu.Snapshot.Revision, Down));
        Press(exit);
        for (int tick = 0; tick < 100 && menu.Snapshot.MailPreview002 is not null; tick++) menu.TickSourceUi005();
        Assert.Null(menu.Snapshot.MailPreview002);
        Assert.Equal("Bag", menu.Page);
        Assert.Equal(slot, menu.Snapshot.Selection);
        Assert.Equal(ItemId.OrangeMail, menu.Snapshot.Items[menu.Snapshot.Selection].Id);
        Assert.Equal(2, state.Inventory.Count(ItemId.OrangeMail));
        Assert.Equal(1, state.Inventory.Count(ItemId.Potion));
        Assert.Equal(before, state.RandomState);
        Assert.Equal(0, state.Party.Count);
    }
}
